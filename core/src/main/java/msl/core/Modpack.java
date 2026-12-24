package msl.core;

import com.fasterxml.jackson.databind.JsonNode;
import java.io.*;
import java.net.URI;
import java.nio.file.*;
import java.util.*;
import java.util.concurrent.*;
import java.util.concurrent.atomic.AtomicInteger;
import org.apache.commons.compress.archivers.zip.*;

public final class Modpack {
    private static final int MAX_ENTRIES = 10_000;
    private static final long MAX_EXTRACT_BYTES = 1024L * 1024 * 1024;
    private static final Set<String> APPROVED_HOSTS = Set.of(
            "cdn.modrinth.com", "github.com", "release-assets.githubusercontent.com", "objects.githubusercontent.com");
    private static final Set<String> PROTECTED_ROOT_FILES = Set.of(
            "eula.txt", "server.properties", "server.jar",
            "fabric-server-launch.jar", "fabric-server-launch.properties",
            "win_args.txt", "unix_args.txt");
    private static final Set<String> PROTECTED_TOP_DIRS = Set.of("libraries", "versions");

    private Modpack() {}

    public record Summary(String name, String versionId, String summary, String minecraftVersion,
                          String provider, String providerVersion, int serverFiles, int clientOnlySkipped) {}

    public static Summary inspect(Path mrpack) throws IOException {
        JsonNode index = readIndex(mrpack);
        return summarize(index);
    }

    @FunctionalInterface
    interface ArtifactFetcher {
        Path fetch(Downloads.Artifact artifact, Set<String> hosts) throws IOException, InterruptedException;
    }

    public static Data.Instance importMrpack(Data data, Path mrpack, String name, int port, int memoryMiB,
                                             String java, boolean acceptEula, Installation.Progress progress)
            throws IOException, InterruptedException {
        return importMrpack(data, mrpack, name, port, memoryMiB, java, acceptEula,
                new Installation(data), null, progress);
    }

    static Data.Instance importMrpack(Data data, Path mrpack, String name, int port, int memoryMiB,
                                      String java, boolean acceptEula,
                                      Installation installation, ArtifactFetcher fetcher,
                                      Installation.Progress progress)
            throws IOException, InterruptedException {
        if (progress != null) progress.update(0.05, "正在解析 .mrpack 整合包元数据…");
        JsonNode index = readIndex(mrpack);
        Summary summary = summarize(index);
        String finalName = (name == null || name.isBlank()) ? summary.name() : name.trim();
        Data.validateInstanceParams(finalName, port, memoryMiB);
        UUID id = UUID.randomUUID();
        Path stage = installation.prepareInstallStage(id, summary.provider(), finalName, summary.providerVersion(),
                port, memoryMiB, java, acceptEula, (frac, stageText) -> {
                    if (progress != null) progress.update(0.05 + frac * 0.45, stageText);
                });
        try {
            Path server = stage.resolve("server");
            ArtifactFetcher activeFetcher = fetcher != null ? fetcher : new Downloads(data.root.resolve("cache"))::fetch;
            var files = index.path("files");
            var pending = new ArrayList<JsonNode>();
            for (var file : files) {
                if ("unsupported".equals(file.path("env").path("server").asText("required"))) continue;
                String rel = file.required("path").asText();
                Path target = safeResolve(server, rel);
                if (isProtectedRoot(server, target)) throw new IOException("Modpack attempted to overwrite protected file: " + rel);
                pending.add(file);
            }

            int total = pending.size();
            if (total > 0) {
                int workers = Math.min(6, Math.max(1, total));
                ExecutorService pool = Executors.newFixedThreadPool(workers, r -> {
                    Thread t = new Thread(r, "msl-mrpack-dl");
                    t.setDaemon(true);
                    return t;
                });
                var done = new AtomicInteger(0);
                try {
                    List<Future<Void>> futures = new ArrayList<>(total);
                    for (var file : pending) {
                        futures.add(pool.submit(() -> {
                            String rel = file.required("path").asText();
                            Path target = safeResolve(server, rel);
                            long size = file.required("fileSize").longValue();
                            var hashes = file.required("hashes");
                            String hash = hashes.hasNonNull("sha512") ? hashes.required("sha512").asText()
                                    : hashes.required("sha1").asText();
                            Path downloaded = null;
                            IOException last = null;
                            for (var urlNode : file.required("downloads")) {
                                if (Thread.currentThread().isInterrupted()) {
                                    throw new InterruptedException("Cancelled");
                                }
                                try {
                                    var artifact = new Downloads.Artifact(URI.create(urlNode.asText()), size, hash);
                                    downloaded = activeFetcher.fetch(artifact, APPROVED_HOSTS);
                                    break;
                                } catch (IOException e) {
                                    last = e;
                                }
                            }
                            if (downloaded == null) {
                                throw new IOException("Failed to download modpack file " + rel + (last != null ? ": " + last.getMessage() : ""));
                            }
                            Files.createDirectories(target.getParent());
                            Files.copy(downloaded, target, StandardCopyOption.REPLACE_EXISTING);
                            int finished = done.incrementAndGet();
                            if (progress != null) {
                                progress.update(0.50 + 0.35 * ((double) finished / total),
                                        "多线程下载整合包文件 (" + finished + "/" + total + ")…");
                            }
                            return null;
                        }));
                    }
                    for (var future : futures) {
                        try {
                            future.get();
                        } catch (ExecutionException e) {
                            if (e.getCause() instanceof IOException io) throw io;
                            if (e.getCause() instanceof InterruptedException ie) throw ie;
                            throw new IOException("Parallel modpack download failed", e.getCause());
                        }
                    }
                } catch (IOException | InterruptedException | RuntimeException | Error e) {
                    pool.shutdownNow();
                    boolean wasInterrupted = Thread.interrupted();
                    try {
                        pool.awaitTermination(5, TimeUnit.SECONDS);
                    } catch (InterruptedException ie) {
                        wasInterrupted = true;
                    }
                    if (wasInterrupted) Thread.currentThread().interrupt();
                    throw e;
                } finally {
                    pool.shutdown();
                }
            }
            if (progress != null) progress.update(0.88, "正在应用整合包 overrides 与 server-overrides…");
            extractOverrides(mrpack, server, "overrides/");
            extractOverrides(mrpack, server, "server-overrides/");
            Data.Instance instance = installation.publishStagedInstance(stage, id, port);
            if (progress != null) progress.update(1.0, "整合包导入完成");
            return instance;
        } finally {
            if (Files.exists(stage)) Data.discardStage(stage);
        }
    }

    static JsonNode readIndex(Path mrpack) throws IOException {
        if (!Files.isRegularFile(mrpack, LinkOption.NOFOLLOW_LINKS)) throw new IOException("Missing .mrpack file");
        try (var zip = ZipFile.builder().setPath(mrpack).get()) {
            ZipArchiveEntry entry = zip.getEntry("modrinth.index.json");
            if (entry == null || entry.isDirectory() || entry.isUnixSymlink()) {
                throw new IOException("Archive is missing modrinth.index.json");
            }
            try (var in = zip.getInputStream(entry)) {
                byte[] bytes = in.readNBytes(16 * 1024 * 1024 + 1);
                if (bytes.length > 16 * 1024 * 1024) throw new IOException("modrinth.index.json exceeds limit");
                var root = Data.JSON.readTree(bytes);
                if (root.path("formatVersion").asInt() != 1 || !"minecraft".equals(root.path("game").asText())) {
                    throw new IOException("Unsupported .mrpack formatVersion or game");
                }
                return root;
            }
        }
    }

    static Summary summarize(JsonNode index) throws IOException {
        String name = index.path("name").asText("Imported Modpack");
        String versionId = index.path("versionId").asText("");
        String summary = index.path("summary").asText("");
        var deps = index.required("dependencies");
        String mc = deps.path("minecraft").asText("");
        if (mc.isBlank()) throw new IOException("Modpack dependencies missing minecraft version");
        String provider;
        String providerVersion;
        if (deps.hasNonNull("fabric-loader")) {
            provider = "fabric";
            providerVersion = mc + "@" + deps.get("fabric-loader").asText();
        } else if (deps.hasNonNull("neoforge")) {
            provider = "neoforge";
            providerVersion = deps.get("neoforge").asText();
        } else if (deps.hasNonNull("forge")) {
            provider = "forge";
            providerVersion = mc + "-" + deps.get("forge").asText();
        } else {
            provider = "vanilla";
            providerVersion = mc;
        }
        int serverFiles = 0;
        int clientOnly = 0;
        for (var file : index.path("files")) {
            if ("unsupported".equals(file.path("env").path("server").asText("required"))) clientOnly++;
            else serverFiles++;
        }
        return new Summary(name, versionId, summary, mc, provider, providerVersion, serverFiles, clientOnly);
    }

    static void extractOverrides(Path mrpack, Path server, String prefix) throws IOException {
        int count = 0;
        long bytes = 0;
        try (var zip = ZipFile.builder().setPath(mrpack).get()) {
            var entries = zip.getEntries();
            while (entries.hasMoreElements()) {
                ZipArchiveEntry entry = entries.nextElement();
                String name = entry.getName();
                if (!name.startsWith(prefix) || name.equals(prefix)) continue;
                if (++count > MAX_ENTRIES) throw new IOException("Too many entries in modpack overrides");
                if (entry.isUnixSymlink()) throw new IOException("Symbolic links are not permitted in modpack");
                String rel = name.substring(prefix.length());
                Path target = safeResolve(server, rel);
                if (entry.isDirectory()) {
                    Files.createDirectories(target);
                    continue;
                }
                if (isProtectedRoot(server, target)) continue;
                Files.createDirectories(target.getParent());
                try (var in = zip.getInputStream(entry); var out = Files.newOutputStream(target)) {
                    byte[] buf = new byte[32768];
                    for (int n; (n = in.read(buf)) != -1;) {
                        bytes += n;
                        if (bytes > MAX_EXTRACT_BYTES) throw new IOException("Modpack extracted size exceeds 1 GiB limit");
                        out.write(buf, 0, n);
                    }
                }
            }
        }
    }

    private static final Set<String> WINDOWS_RESERVED_DEVICES = Set.of(
            "CON", "PRN", "AUX", "NUL",
            "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
            "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9");

    static Path safeResolve(Path root, String relative) throws IOException {
        if (relative == null || relative.isBlank() || relative.startsWith("/") || relative.startsWith("\\")
                || relative.contains("\\") || relative.contains(":") || relative.indexOf('\0') >= 0) {
            throw new IOException("Unsafe path in modpack: " + relative);
        }
        Path current = root.toAbsolutePath().normalize();
        Path base = current;
        for (String part : relative.split("/")) {
            if (part.isEmpty()) continue;
            if (part.equals(".") || part.equals("..") || part.endsWith(".") || part.endsWith(" ")) {
                throw new IOException("Unsafe path segment in modpack: " + relative);
            }
            for (int i = 0; i < part.length(); i++) {
                char c = part.charAt(i);
                if (c < 0x20 || c == 0x7F || "<>\"|?*:\\/".indexOf(c) >= 0) {
                    throw new IOException("Illegal filename character in modpack: " + relative);
                }
            }
            String upper = part.toUpperCase(Locale.ROOT);
            int dot = upper.indexOf('.');
            String stem = dot >= 0 ? upper.substring(0, dot) : upper;
            if (WINDOWS_RESERVED_DEVICES.contains(stem)) {
                throw new IOException("Windows reserved device name in modpack: " + relative);
            }
            current = current.resolve(part);
        }
        if (!current.normalize().startsWith(base) || current.equals(base)) {
            throw new IOException("Path escapes server root: " + relative);
        }
        return current;
    }

    private static boolean isProtectedRoot(Path server, Path target) {
        Path rel = server.toAbsolutePath().normalize().relativize(target.toAbsolutePath().normalize());
        if (rel.getNameCount() == 0) return false;
        String first = rel.getName(0).toString().toLowerCase(Locale.ROOT);
        if (rel.getNameCount() == 1) {
            return PROTECTED_ROOT_FILES.contains(first);
        }
        return PROTECTED_TOP_DIRS.contains(first);
    }
}
