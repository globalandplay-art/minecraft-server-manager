package msl.core;

import org.junit.jupiter.api.Test;
import org.junit.jupiter.api.io.TempDir;
import java.io.IOException;
import java.nio.charset.StandardCharsets;
import java.nio.file.*;
import java.security.MessageDigest;
import java.util.*;
import java.util.zip.*;
import static org.junit.jupiter.api.Assertions.*;

class ModpackTest {
    @TempDir Path temp;

    @Test void p1_mrpackFailuresAndCancelNeverPublishHalfBakedInstanceAndAllowRetry() throws Exception {
        byte[] modBytes = "dummy-mod-bytes".getBytes(StandardCharsets.UTF_8);
        String sha1 = HexFormat.of().formatHex(MessageDigest.getInstance("SHA-1").digest(modBytes));
        Path goodMod = Files.write(temp.resolve("mod.jar"), modBytes);
        Path serverJar = Files.writeString(temp.resolve("vanilla.jar"), "vanilla-jar");
        String javaExe = Path.of(System.getProperty("java.home"), "bin",
                System.getProperty("os.name").toLowerCase(Locale.ROOT).startsWith("windows") ? "java.exe" : "java")
                .toString();
        ServerProvider mockVanilla = new ServerProvider() {
            @Override public List<String> versions() { return List.of("1.21.1"); }
            @Override public Release download(String version) { return new Release(version, 21, serverJar); }
        };

        // 1. Fail on mod download
        var data1 = new Data(temp.resolve("mrpack-fail-download"));
        Path cleanPack = createSyntheticMrpack(temp.resolve("clean.mrpack"), sha1, modBytes.length, false);
        assertThrows(IOException.class, () -> Modpack.importMrpack(
                data1, cleanPack, "PackRetry", 25565, 1024, javaExe, true,
                new Installation(data1).withProvider("vanilla", mockVanilla),
                (artifact, hosts) -> { throw new IOException("Simulated mod download 404"); },
                null));
        assertTrue(data1.list().isEmpty(), "Failed mod download must leave zero published instances");
        assertEquals(0, Files.list(data1.root.resolve("instances")).count());
        // Retry with same name & port succeeds
        Data.Instance retried1 = Modpack.importMrpack(
                data1, cleanPack, "PackRetry", 25565, 1024, javaExe, true,
                new Installation(data1).withProvider("vanilla", mockVanilla),
                (artifact, hosts) -> goodMod, null);
        assertEquals("PackRetry", retried1.name());
        assertEquals(25565, retried1.port());

        // 2. Cancel during mod download
        var data2 = new Data(temp.resolve("mrpack-cancel"));
        assertThrows(InterruptedException.class, () -> Modpack.importMrpack(
                data2, cleanPack, "PackRetry", 25565, 1024, javaExe, true,
                new Installation(data2).withProvider("vanilla", mockVanilla),
                (artifact, hosts) -> { throw new InterruptedException("Cancelled"); },
                null));
        assertTrue(data2.list().isEmpty(), "Cancelled import must leave zero published instances");
        assertEquals(0, Files.list(data2.root.resolve("instances")).count());
        Data.Instance retried2 = Modpack.importMrpack(
                data2, cleanPack, "PackRetry", 25565, 1024, javaExe, true,
                new Installation(data2).withProvider("vanilla", mockVanilla),
                (artifact, hosts) -> goodMod, null);
        assertEquals("PackRetry", retried2.name());

        // 3. Fail while applying overrides (path traversal inside overrides/)
        var data3 = new Data(temp.resolve("mrpack-fail-overrides"));
        Path badOverridePack = createSyntheticMrpack(temp.resolve("bad-override.mrpack"), sha1, modBytes.length, true);
        assertThrows(IOException.class, () -> Modpack.importMrpack(
                data3, badOverridePack, "PackRetry", 25565, 1024, javaExe, true,
                new Installation(data3).withProvider("vanilla", mockVanilla),
                (artifact, hosts) -> goodMod, null));
        assertTrue(data3.list().isEmpty(), "Override failure must leave zero published instances");
        assertEquals(0, Files.list(data3.root.resolve("instances")).count());
        Data.Instance retried3 = Modpack.importMrpack(
                data3, cleanPack, "PackRetry", 25565, 1024, javaExe, true,
                new Installation(data3).withProvider("vanilla", mockVanilla),
                (artifact, hosts) -> goodMod, null);
        assertEquals("PackRetry", retried3.name());
    }

    private static Path createSyntheticMrpack(Path zipPath, String modSha1, long modSize, boolean badOverride)
            throws IOException {
        try (var out = new ZipOutputStream(Files.newOutputStream(zipPath))) {
            String indexJson = """
                    {
                      "formatVersion": 1,
                      "game": "minecraft",
                      "versionId": "1.0.0",
                      "name": "SyntheticPack",
                      "dependencies": { "minecraft": "1.21.1" },
                      "files": [
                        {
                          "path": "mods/example.jar",
                          "hashes": { "sha1": "%s" },
                          "downloads": [ "https://cdn.modrinth.com/data/demo/versions/1/example.jar" ],
                          "fileSize": %d,
                          "env": { "server": "required" }
                        }
                      ]
                    }
                    """.formatted(modSha1, modSize);
            out.putNextEntry(new ZipEntry("modrinth.index.json"));
            out.write(indexJson.getBytes(StandardCharsets.UTF_8));
            out.closeEntry();

            out.putNextEntry(new ZipEntry(badOverride ? "overrides/../escape.txt" : "overrides/config/pack.txt"));
            out.write("override=true".getBytes(StandardCharsets.UTF_8));
            out.closeEntry();
        }
        return zipPath;
    }

    @Test void inspectsMrpackAndExtractsOverridesSafely() throws Exception {
        Path pack = temp.resolve("pack.mrpack");
        String indexJson = """
                {
                  "formatVersion": 1,
                  "game": "minecraft",
                  "versionId": "1.0.0",
                  "name": "Cozy Fabric",
                  "summary": "Test pack",
                  "dependencies": {
                    "minecraft": "1.21.1",
                    "fabric-loader": "0.16.10"
                  },
                  "files": [
                    {"path": "mods/lithium.jar", "hashes": {"sha1": "0000000000000000000000000000000000000000"}, "fileSize": 100, "env": {"client": "required", "server": "required"}, "downloads": ["https://cdn.modrinth.com/a.jar"]},
                    {"path": "mods/iris.jar", "hashes": {"sha1": "0000000000000000000000000000000000000000"}, "fileSize": 100, "env": {"client": "required", "server": "unsupported"}, "downloads": ["https://cdn.modrinth.com/b.jar"]}
                  ]
                }
                """;
        try (var zos = new ZipOutputStream(Files.newOutputStream(pack))) {
            zos.putNextEntry(new ZipEntry("modrinth.index.json"));
            zos.write(indexJson.getBytes(StandardCharsets.UTF_8));
            zos.closeEntry();
            zos.putNextEntry(new ZipEntry("overrides/config/test.toml"));
            zos.write("enabled = true\n".getBytes(StandardCharsets.UTF_8));
            zos.closeEntry();
            zos.putNextEntry(new ZipEntry("overrides/eula.txt"));
            zos.write("eula=true\n".getBytes(StandardCharsets.UTF_8));
            zos.closeEntry();
        }
        var summary = Modpack.inspect(pack);
        assertEquals("Cozy Fabric", summary.name());
        assertEquals("fabric", summary.provider());
        assertEquals("1.21.1@0.16.10", summary.providerVersion());
        assertEquals(1, summary.serverFiles());
        assertEquals(1, summary.clientOnlySkipped());

        Path server = Files.createDirectory(temp.resolve("server"));
        Files.writeString(server.resolve("eula.txt"), "eula=false\n");
        Modpack.extractOverrides(pack, server, "overrides/");
        assertEquals("enabled = true\n", Files.readString(server.resolve("config/test.toml")));
        assertEquals("eula=false\n", Files.readString(server.resolve("eula.txt")));
        assertThrows(IOException.class, () -> Modpack.safeResolve(server, "../escape.txt"));
    }
}
