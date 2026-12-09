package msl.core;

import java.io.IOException;
import java.net.URI;
import java.nio.file.*;
import java.util.*;
import java.util.concurrent.TimeUnit;

final class Modded implements ServerProvider {
    private final Downloads downloads;
    private final Vanilla vanilla;
    private final String version;
    private final Downloads.Artifact installer;

    Modded(Downloads downloads, Vanilla vanilla, boolean neo) {
        this.downloads = downloads;
        this.vanilla = vanilla;
        version = neo ? "21.1.172" : "1.21.1-52.1.0";
        String url = neo ? "https://maven.neoforged.net/releases/net/neoforged/neoforge/" + version + "/neoforge-"
                : "https://maven.minecraftforge.net/net/minecraftforge/forge/" + version + "/forge-";
        installer = new Downloads.Artifact(URI.create(url + version + "-installer.jar"),
                neo ? 6922832 : 6377616, neo ? "73e00b7131d35fd3e3352884a64527b156cdaad1"
                        : "fa4f90047c23e6df4d2b4e649aec7fd5d1e20acd");
    }

    @Override public List<String> versions() { return List.of(version); }

    @Override public Release download(String selection) throws IOException, InterruptedException {
        if (!version.equals(selection)) throw new IOException("Only the pinned installer build is supported: " + version);
        int java = Vanilla.javaMajor(vanilla.versionMetadata("1.21.1"));
        return new Release(version, java, downloads.fetch(installer, Set.of(installer.uri().getHost())));
    }

    @Override public void prepare(Release release, Path server, Path executable) throws IOException, InterruptedException {
        Path log = server.resolve("loader-install.log");
        Process process = new ProcessBuilder(executable.toString(), "-jar", release.jar().toString(), "--installServer")
                .directory(server.toFile()).redirectErrorStream(true).redirectOutput(log.toFile()).start();
        try {
            if (!process.waitFor(10, TimeUnit.MINUTES)) throw new IOException("Loader installer timed out");
            if (process.exitValue() != 0) {
                try (var in = Files.newInputStream(log)) {
                    long skip = Math.max(0, Files.size(log) - 4000);
                    in.skipNBytes(skip);
                    throw new IOException("Loader installer failed: " + new String(in.readNBytes(4000), java.nio.charset.StandardCharsets.UTF_8));
                }
            }
            launchFile(server, release.version());
        } finally {
            if (process.isAlive()) {
                process.destroyForcibly();
                process.waitFor(10, TimeUnit.SECONDS);
            }
        }
    }

    static Path launchFile(Path server, String version) throws IOException {
        boolean neo = version.equals("21.1.172");
        if (!neo && !version.equals("1.21.1-52.1.0")) throw new IOException("Unexpected loader build");
        String file = System.getProperty("os.name").startsWith("Windows") ? "win_args.txt" : "unix_args.txt";
        Path args = server.resolve(neo ? "libraries/net/neoforged/neoforge" : "libraries/net/minecraftforge/forge")
                .resolve(version).resolve(file);
        if (!Files.isRegularFile(args, LinkOption.NOFOLLOW_LINKS) || !args.toRealPath().startsWith(server.toRealPath()))
            throw new IOException("Installer did not supply the platform argument file");
        return args;
    }
}
