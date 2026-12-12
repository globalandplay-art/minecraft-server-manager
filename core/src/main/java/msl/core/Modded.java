package msl.core;

import java.io.IOException;
import java.net.URI;
import java.nio.file.*;
import java.util.*;
import java.util.concurrent.TimeUnit;

public final class Modded implements ServerProvider {
    private static final URI NEOFORGE_API = URI.create("https://maven.neoforged.net/api/maven/versions/releases/net/neoforged/neoforge");
    private static final URI FORGE_PROMOS = URI.create("https://files.minecraftforge.net/net/minecraftforge/forge/promotions_slim.json");
    private static final Set<String> NEOFORGE_HOSTS = Set.of("maven.neoforged.net");
    private static final Set<String> FORGE_HOSTS = Set.of("files.minecraftforge.net", "maven.minecraftforge.net");

    private final Downloads downloads;
    private final Vanilla vanilla;
    private final boolean neo;

    Modded(Downloads downloads, Vanilla vanilla, boolean neo) {
        this.downloads = downloads;
        this.vanilla = vanilla;
        this.neo = neo;
    }

    @Override public List<String> versions() throws IOException, InterruptedException {
        if (neo) {
            var json = downloads.json(NEOFORGE_API, NEOFORGE_HOSTS).required("versions");
            var list = new ArrayList<String>();
            for (var item : json) {
                String v = item.asText();
                if (v.matches("\\d+\\.\\d+\\.\\d+")) list.add(v);
            }
            Collections.reverse(list);
            return List.copyOf(list);
        }
        var promos = downloads.json(FORGE_PROMOS, FORGE_HOSTS).required("promos");
        var byMc = new LinkedHashMap<String, String>();
        var fields = new ArrayList<Map.Entry<String, com.fasterxml.jackson.databind.JsonNode>>();
        promos.properties().forEach(fields::add);
        // Prefer recommended first, then latest, ordered newest MC version first
        for (var entry : fields) {
            String key = entry.getKey();
            if (key.endsWith("-recommended")) {
                String mc = key.substring(0, key.length() - "-recommended".length());
                if (mc.matches("1\\.\\d+(?:\\.\\d+)?")) byMc.put(mc, mc + "-" + entry.getValue().asText());
            }
        }
        for (var entry : fields) {
            String key = entry.getKey();
            if (key.endsWith("-latest")) {
                String mc = key.substring(0, key.length() - "-latest".length());
                if (mc.matches("1\\.\\d+(?:\\.\\d+)?")) byMc.putIfAbsent(mc, mc + "-" + entry.getValue().asText());
            }
        }
        var result = new ArrayList<>(byMc.values());
        result.sort((a, b) -> compareMcVersion(b.split("-")[0], a.split("-")[0]));
        return List.copyOf(result);
    }

    @Override public Release download(String selection) throws IOException, InterruptedException {
        if (selection == null || !selection.matches("[0-9]+\\.[0-9]+(?:\\.[0-9]+)?(?:-[0-9]+(?:\\.[0-9]+)+)?")) {
            throw new IOException("Invalid " + (neo ? "NeoForge" : "Forge") + " version: " + selection);
        }
        String minecraft = neo ? neoForgeMinecraftVersion(selection) : forgeMinecraftVersion(selection);
        int java = Vanilla.javaMajor(vanilla.versionMetadata(minecraft));
        Downloads.Artifact artifact = resolveInstallerArtifact(selection);
        Path jar = downloads.fetch(artifact, neo ? NEOFORGE_HOSTS : FORGE_HOSTS);
        return new Release(selection, java, jar);
    }

    private Downloads.Artifact resolveInstallerArtifact(String selection) throws IOException, InterruptedException {
        if (neo && "21.1.172".equals(selection)) {
            return new Downloads.Artifact(
                    URI.create("https://maven.neoforged.net/releases/net/neoforged/neoforge/21.1.172/neoforge-21.1.172-installer.jar"),
                    6922832, "73e00b7131d35fd3e3352884a64527b156cdaad1");
        }
        if (!neo && "1.21.1-52.1.0".equals(selection)) {
            return new Downloads.Artifact(
                    URI.create("https://maven.minecraftforge.net/net/minecraftforge/forge/1.21.1-52.1.0/forge-1.21.1-52.1.0-installer.jar"),
                    6377616, "fa4f90047c23e6df4d2b4e649aec7fd5d1e20acd");
        }
        String base = neo
                ? "https://maven.neoforged.net/releases/net/neoforged/neoforge/" + selection + "/neoforge-" + selection + "-installer.jar"
                : "https://maven.minecraftforge.net/net/minecraftforge/forge/" + selection + "/forge-" + selection + "-installer.jar";
        Set<String> hosts = neo ? NEOFORGE_HOSTS : FORGE_HOSTS;
        String sha1 = downloads.text(URI.create(base + ".sha1"), hosts, 256).trim();
        if (sha1.contains(" ")) sha1 = sha1.split("\\s+")[0];
        if (!sha1.matches("[a-fA-F0-9]{40}")) {
            throw new IOException("Official Maven SHA-1 checksum is missing or invalid for " + selection);
        }
        return new Downloads.Artifact(URI.create(base), -1, sha1);
    }

    @Override public void prepare(Release release, Path server, Path executable) throws IOException, InterruptedException {
        if (Thread.currentThread().isInterrupted()) {
            throw new InterruptedException("Loader installation cancelled before start");
        }
        Path log = server.resolve("loader-install.log");
        Process process = new ProcessBuilder(executable.toString(), "-jar", release.jar().toString(), "--installServer")
                .directory(server.toFile()).redirectErrorStream(true).redirectOutput(log.toFile()).start();
        try {
            if (!process.waitFor(10, TimeUnit.MINUTES)) {
                throw new IOException("Loader installer timed out after 10 minutes (see loader-install.log)");
            }
            if (process.exitValue() != 0) {
                try (var in = Files.newInputStream(log)) {
                    long skip = Math.max(0, Files.size(log) - 4000);
                    in.skipNBytes(skip);
                    throw new IOException("Loader installer failed (exit " + process.exitValue() + "): "
                            + new String(in.readNBytes(4000), java.nio.charset.StandardCharsets.UTF_8));
                }
            }
            launchFile(server, release.version(), neo);
        } finally {
            if (process.isAlive()) {
                try {
                    process.descendants().forEach(ProcessHandle::destroyForcibly);
                } catch (UnsupportedOperationException ignored) {}
                process.destroyForcibly();
                boolean interrupted = Thread.interrupted();
                try {
                    process.waitFor(10, TimeUnit.SECONDS);
                } finally {
                    if (interrupted) Thread.currentThread().interrupt();
                }
            }
        }
    }

    public static String neoForgeMinecraftVersion(String version) throws IOException {
        String[] parts = version.split("\\.");
        if (parts.length < 2) throw new IOException("Invalid NeoForge version: " + version);
        int major, minor;
        try {
            major = Integer.parseInt(parts[0]);
            minor = Integer.parseInt(parts[1]);
        } catch (NumberFormatException e) {
            throw new IOException("Invalid NeoForge version: " + version, e);
        }
        return minor == 0 ? "1." + major : "1." + major + "." + minor;
    }

    public static String forgeMinecraftVersion(String version) throws IOException {
        int dash = version.indexOf('-');
        if (dash <= 0) throw new IOException("Expected Forge version format <mcVersion>-<forgeVersion>: " + version);
        return version.substring(0, dash);
    }

    static Path launchFile(Path server, String version) throws IOException {
        return launchFile(server, version, !version.contains("-"));
    }

    static Path launchFile(Path server, String version, boolean neo) throws IOException {
        if (version == null || !version.matches("[0-9A-Za-z._-]+")) throw new IOException("Unexpected loader build");
        String file = System.getProperty("os.name").startsWith("Windows") ? "win_args.txt" : "unix_args.txt";
        Path args = server.resolve(neo ? "libraries/net/neoforged/neoforge" : "libraries/net/minecraftforge/forge")
                .resolve(version).resolve(file);
        if (Files.isRegularFile(args, LinkOption.NOFOLLOW_LINKS) && args.toRealPath().startsWith(server.toRealPath())) {
            return args;
        }
        if (!neo) {
            Path legacyJar = server.resolve("forge-" + version + ".jar");
            if (Files.isRegularFile(legacyJar, LinkOption.NOFOLLOW_LINKS)
                    && legacyJar.toRealPath().startsWith(server.toRealPath())) {
                return legacyJar;
            }
            Path universalJar = server.resolve("forge-" + version + "-universal.jar");
            if (Files.isRegularFile(universalJar, LinkOption.NOFOLLOW_LINKS)
                    && universalJar.toRealPath().startsWith(server.toRealPath())) {
                return universalJar;
            }
        }
        throw new IOException("Installer did not supply the platform argument file or server JAR");
    }

    private static int compareMcVersion(String left, String right) {
        String[] a = left.split("\\."), b = right.split("\\.");
        for (int i = 0; i < Math.max(a.length, b.length); i++) {
            int x = i < a.length ? Integer.parseInt(a[i]) : 0;
            int y = i < b.length ? Integer.parseInt(b[i]) : 0;
            if (x != y) return Integer.compare(x, y);
        }
        return 0;
    }
}
