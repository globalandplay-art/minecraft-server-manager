package msl.core;

import java.io.*;
import java.net.URI;
import java.nio.file.*;
import java.nio.file.attribute.PosixFilePermissions;
import java.util.*;
import java.util.concurrent.TimeUnit;
import org.apache.commons.compress.archivers.*;
import org.apache.commons.compress.archivers.tar.*;
import org.apache.commons.compress.archivers.zip.*;
import org.apache.commons.compress.compressors.gzip.GzipCompressorInputStream;

public final class JavaRuntime {
    private static final Set<String> API = Set.of("api.adoptium.net");
    private static final Set<String> BINARIES = Set.of("github.com", "release-assets.githubusercontent.com",
            "objects.githubusercontent.com");
    private final Path runtimes;
    private final Downloads downloads;

    public record RuntimeInfo(int major, String platform, String arch, String executable) {}

    public JavaRuntime(Path runtimes, Downloads downloads) throws IOException {
        this.runtimes = runtimes;
        this.downloads = downloads;
        Data.privateDirectory(runtimes);
    }

    public List<RuntimeInfo> listInstalled() throws IOException {
        var result = new ArrayList<RuntimeInfo>();
        boolean windows = System.getProperty("os.name").toLowerCase(Locale.ROOT).startsWith("windows");
        try (var dirs = Files.list(runtimes)) {
            for (Path dir : dirs.sorted().toList()) {
                if (!Files.isDirectory(dir, LinkOption.NOFOLLOW_LINKS)) continue;
                String name = dir.getFileName().toString();
                String[] parts = name.split("-", 3);
                if (parts.length != 3) continue;
                int major;
                try { major = Integer.parseInt(parts[0]); } catch (NumberFormatException ignored) { continue; }
                Path java = dir.resolve(windows ? "bin/java.exe" : "bin/java");
                if (Files.isRegularFile(java, LinkOption.NOFOLLOW_LINKS)) {
                    result.add(new RuntimeInfo(major, parts[1], parts[2], java.toString()));
                }
            }
        }
        return List.copyOf(result);
    }

    public Path resolve(int major, String configured) throws IOException, InterruptedException {
        return resolve(major, configured, null);
    }

    public Path resolve(int major, String configured, Downloads.ProgressListener progress)
            throws IOException, InterruptedException {
        int targetMajor = major == 16 ? 17 : major;
        if (configured != null && !configured.isBlank()) {
            Path path = Path.of(configured).toRealPath();
            verify(path, targetMajor);
            return path;
        }
        String os = System.getProperty("os.name").toLowerCase(Locale.ROOT);
        boolean windows = os.startsWith("windows");
        if (!windows && !os.startsWith("linux")) throw new IOException("Automatic Java installation supports Windows and Linux");
        String platform = windows ? "windows" : "linux";
        String arch = switch (System.getProperty("os.arch")) {
            case "amd64", "x86_64" -> "x64";
            case "aarch64", "arm64" -> "aarch64";
            default -> throw new IOException("Unsupported Java runtime architecture");
        };
        Path home = runtimes.resolve(targetMajor + "-" + platform + "-" + arch);
        Path java = home.resolve(windows ? "bin/java.exe" : "bin/java");
        if (Files.exists(home, LinkOption.NOFOLLOW_LINKS)) {
            verify(java, targetMajor);
            if (progress != null) progress.onProgress(1, 1, "已就绪本地 Temurin Java " + targetMajor);
            return java;
        }
        URI uri = URI.create("https://api.adoptium.net/v3/assets/latest/" + targetMajor
                + "/hotspot?architecture=" + arch + "&image_type=jre&os=" + platform + "&vendor=eclipse");
        var releases = downloads.json(uri, API);
        if (!releases.isArray() || releases.isEmpty()) throw new IOException("No official Temurin runtime for Java " + targetMajor);
        var pkg = releases.get(0).required("binary").required("package");
        var artifact = new Downloads.Artifact(URI.create(pkg.required("link").asText()),
                pkg.required("size").longValue(), pkg.required("checksum").asText());
        Path archive = downloads.fetch(artifact, BINARIES, progress);
        Path stage = Files.createTempDirectory(runtimes, ".java-");
        try {
            if (progress != null) progress.onProgress(1, 1, "正在解压 Temurin Java " + targetMajor + "…");
            extract(archive, stage, windows);
            verify(stage.resolve(home.relativize(java)), targetMajor);
            Files.move(stage, home, StandardCopyOption.ATOMIC_MOVE);
        } finally {
            if (Files.exists(stage)) Data.discardStage(stage);
        }
        return java;
    }

    static void verify(Path executable, int major) throws IOException, InterruptedException {
        if (!Files.isRegularFile(executable) || !Files.isExecutable(executable))
            throw new IOException("Java executable is missing: " + executable);
        Process process = new ProcessBuilder(executable.toString(), "-version").redirectErrorStream(true).start();
        try {
            if (!process.waitFor(10, TimeUnit.SECONDS)) throw new IOException("Java version check timed out");
            try (var output = process.getInputStream()) {
                String version = new String(output.readNBytes(4096), java.nio.charset.StandardCharsets.UTF_8);
                var matcher = java.util.regex.Pattern.compile("(?m)^(?:openjdk|java) version \"(?:1\\.)?(\\d+)[.\"+-]").matcher(version);
                if (process.exitValue() != 0 || !matcher.find() || Integer.parseInt(matcher.group(1)) != major)
                    throw new IOException("Java " + major + " required: " + executable);
            }
        } finally {
            if (process.isAlive()) process.destroyForcibly();
        }
    }

    static void extract(Path archive, Path stage, boolean zip) throws IOException {
        try (var input = Files.newInputStream(archive);
             ArchiveInputStream<? extends ArchiveEntry> entries = zip ? new ZipArchiveInputStream(input)
                     : new TarArchiveInputStream(GzipCompressorInputStream.builder().setInputStream(input).get())) {
            String top = null;
            int count = 0;
            long bytes = 0;
            Map<Path, Path> legalLinks = new LinkedHashMap<>();
            for (ArchiveEntry entry; (entry = entries.getNextEntry()) != null;) {
                if (++count > 30000 || !entries.canReadEntryData(entry)) throw new IOException("Unsupported Java archive");
                String name = entry.getName();
                if (name.startsWith("./")) name = name.substring(2);
                if (name.isEmpty() || name.startsWith("/") || name.contains("\\") || name.contains(":"))
                    throw new IOException("Invalid archive path");
                String[] parts = name.split("/");
                for (String part : parts) if (part.isEmpty() || part.equals(".") || part.equals("..") || part.endsWith(".") || part.endsWith(" "))
                    throw new IOException("Invalid archive path");
                if (top == null) top = parts[0];
                if (!top.equals(parts[0])) throw new IOException("Archive must contain one top-level directory");
                boolean regular = switch (entry) {
                    case TarArchiveEntry tar -> tar.isFile() && !tar.isLink() && !tar.isSymbolicLink() && !tar.isSparse();
                    case ZipArchiveEntry item -> !item.isUnixSymlink();
                    default -> false;
                };
                if (parts.length == 1) {
                    if (!entry.isDirectory()) throw new IOException("Invalid archive root");
                    continue;
                }
                Path path = stage;
                for (int i = 1; i < parts.length; i++) path = path.resolve(parts[i]);
                if (!path.normalize().startsWith(stage)) throw new IOException("Archive entry escapes staging");
                if (entry.isDirectory()) {
                    Files.createDirectories(path);
                    continue;
                }
                if (entry instanceof TarArchiveEntry tar && tar.isSymbolicLink()) {
                    Path legal = stage.resolve("legal");
                    String raw = tar.getLinkName();
                    Path link = Path.of(raw);
                    Path target = path.getParent().resolve(link).normalize();
                    if (link.isAbsolute() || raw.contains("\\") || !path.startsWith(legal) ||
                            !target.startsWith(legal) || legalLinks.putIfAbsent(path, target) != null) {
                        throw new IOException("Unsupported runtime symbolic link");
                    }
                    continue;
                }
                if (!regular) throw new IOException("Unsupported archive entry type");
                Files.createDirectories(path.getParent());
                try (var out = Files.newOutputStream(path, StandardOpenOption.CREATE_NEW)) {
                    byte[] buffer = new byte[32768];
                    for (int n; (n = entries.read(buffer)) != -1;) {
                        bytes += n;
                        if (bytes > 1024L * 1024 * 1024) throw new IOException("Expanded runtime exceeds limit");
                        out.write(buffer, 0, n);
                    }
                }
                if (entry instanceof TarArchiveEntry tar && (tar.getMode() & 0111) != 0)
                    Files.setPosixFilePermissions(path, PosixFilePermissions.fromString("rwx------"));
            }
            for (var link : legalLinks.entrySet()) {
                Path target = link.getValue();
                if (legalLinks.containsKey(target) || !Files.isRegularFile(target, LinkOption.NOFOLLOW_LINKS))
                    throw new IOException("Invalid runtime license link target");
                bytes += Files.size(target);
                if (bytes > 1024L * 1024 * 1024) throw new IOException("Expanded runtime exceeds limit");
                Files.createDirectories(link.getKey().getParent());
                Files.copy(target, link.getKey());
            }
        }
    }
}
