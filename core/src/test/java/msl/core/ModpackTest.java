package msl.core;

import org.junit.jupiter.api.Test;
import org.junit.jupiter.api.io.TempDir;
import java.io.IOException;
import java.nio.charset.StandardCharsets;
import java.nio.file.*;
import java.util.zip.*;
import static org.junit.jupiter.api.Assertions.*;

class ModpackTest {
    @TempDir Path temp;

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
