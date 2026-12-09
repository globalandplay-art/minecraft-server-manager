package msl.core;

import java.io.*;
import java.net.URI;
import java.nio.file.*;
import java.util.*;
import java.util.concurrent.TimeUnit;

final class Fabric implements ServerProvider {
    private static final String META = "https://meta.fabricmc.net/v2/versions";
    private static final Set<String> META_HOSTS = Set.of("meta.fabricmc.net");
    private static final Set<String> MAVEN = Set.of("maven.fabricmc.net");
    private static final Downloads.Artifact INSTALLER = new Downloads.Artifact(
            URI.create("https://maven.fabricmc.net/net/fabricmc/fabric-installer/1.1.2/fabric-installer-1.1.2.jar"),
            212123, "61e035bf7bf70153e127440ce34de47c9036f0a2d0c65d1529454bd35ceefe4f");
    private final Downloads downloads;
    private final Vanilla vanilla;

    Fabric(Downloads downloads, Vanilla vanilla) {
        this.downloads = downloads;
        this.vanilla = vanilla;
    }

    @Override public List<String> versions() throws IOException, InterruptedException {
        var result = new ArrayList<String>();
        for (var item : downloads.json(URI.create(META + "/game"), META_HOSTS)) {
            if (item.path("stable").asBoolean()) result.add(item.required("version").asText());
        }
        return result;
    }

    @Override public Release download(String spec) throws IOException, InterruptedException {
        if (!spec.matches("[A-Za-z0-9._+-]+(?:@[A-Za-z0-9._+-]+)?")) throw new IOException("Invalid Fabric version");
        String[] selection = spec.split("@");
        String minecraft = selection[0];
        for (var item : downloads.json(URI.create(META + "/loader/" + minecraft), META_HOSTS)) {
            var loader = item.required("loader");
            String version = loader.required("version").asText();
            if (!(selection.length == 1 ? loader.path("stable").asBoolean() : selection[1].equals(version))) continue;
            var base = vanilla.download(minecraft);
            int required = Math.max(base.javaMajor(), item.path("launcherMeta").path("min_java_version").asInt());
            return new Release(minecraft, required, base.jar(), version);
        }
        throw new IOException("No matching Fabric loader");
    }

    @Override public void prepare(Release release, Path server, Path executable) throws IOException, InterruptedException {
        Path installer = downloads.fetch(INSTALLER, MAVEN);
        Files.copy(release.jar(), server.resolve("server.jar"));
        Path log = server.resolve("fabric-install.log");
        Process process = new ProcessBuilder(executable.toString(), "-jar", installer.toString(), "server",
                "-dir", server.toString(), "-mcversion", release.version(), "-loader", release.loader())
                .directory(server.toFile()).redirectErrorStream(true).redirectOutput(log.toFile()).start();
        try {
            if (!process.waitFor(240, TimeUnit.SECONDS)) throw new IOException("Fabric installer timed out");
            if (process.exitValue() != 0 || !Files.isRegularFile(server.resolve("fabric-server-launch.jar"))) {
                try (var input = Files.newInputStream(log)) {
                    throw new IOException("Fabric installer did not produce a launcher: "
                            + new String(input.readNBytes(4096), java.nio.charset.StandardCharsets.UTF_8));
                }
            }
        } finally {
            if (process.isAlive()) {
                process.destroyForcibly();
                process.waitFor(10, TimeUnit.SECONDS);
            }
        }
    }
}
