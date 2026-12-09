package msl.app;

import msl.core.Data;
import org.junit.jupiter.api.Test;
import org.junit.jupiter.api.io.TempDir;
import java.nio.file.*;
import java.util.*;
import static org.junit.jupiter.api.Assertions.*;

class BackupsAndConfigTest {
    @TempDir Path temp;

    @Test void createsAndRestoresBackupWithPreRestoreSnapshot() throws Exception {
        var data = new Data(temp.resolve("data"));
        UUID id = UUID.randomUUID();
        Path dir = data.instance(id);
        Path server = Files.createDirectories(dir.resolve("server"));
        Path world = Files.createDirectories(server.resolve("world"));
        Files.writeString(world.resolve("level.dat"), "v1-world-data");
        Files.writeString(server.resolve("server.properties"), "level-name=world\nserver-ip=127.0.0.1\nserver-port=25565\n");
        Data.write(dir.resolve("instance.json"), new Data.Instance(id, "MyWorld", "vanilla", "1.21.1", 21, "java", 25565, 2048));

        var first = Backups.create(data, id, "Initial save", null);
        assertTrue(first.sizeBytes() > 0);
        assertEquals(1, Backups.list(data, id).size());

        // Mutate world then restore first backup
        Files.writeString(world.resolve("level.dat"), "v2-corrupted");
        Backups.restore(data, id, first.file(), null);
        assertEquals("v1-world-data", Files.readString(world.resolve("level.dat")));
        // Pre-restore snapshot should now also exist
        assertEquals(2, Backups.list(data, id).size());
    }

    @Test void readsAndSavesCuratedConfigAndOps() throws Exception {
        var data = new Data(temp.resolve("data"));
        UUID id = UUID.randomUUID();
        Path dir = data.instance(id);
        Path server = Files.createDirectories(dir.resolve("server"));
        Files.writeString(server.resolve("server.properties"), """
                server-ip=127.0.0.1
                server-port=25565
                online-mode=true
                enable-rcon=false
                enable-query=false
                enable-status=true
                """);
        Data.write(dir.resolve("instance.json"), new Data.Instance(id, "SMP", "paper", "1.21.1@1", 21, "java", 25565, 2048));

        String payload = """
                {
                  "name": "SMP Season 2",
                  "port": 25570,
                  "memoryMiB": 4096,
                  "properties": {
                    "motd": "Welcome!",
                    "max-players": "30",
                    "gamemode": "survival",
                    "difficulty": "hard",
                    "pvp": "false",
                    "white-list": "true",
                    "server-ip": "all"
                  },
                  "ops": {
                    "autoRestart": true,
                    "maxAutoRestarts": 4,
                    "backupRetention": 15
                  }
                }
                """;
        var saved = InstanceConfig.save(data, id, payload);
        var inst = (Data.Instance) saved.get("instance");
        assertEquals("SMP Season 2", inst.name());
        assertEquals(25570, inst.port());
        assertEquals(4096, inst.memoryMiB());
        @SuppressWarnings("unchecked")
        var props = (Map<String, String>) saved.get("properties");
        assertEquals("Welcome!", props.get("motd"));
        assertEquals("all", props.get("server-ip"));
        assertEquals("true", props.get("white-list"));
        var ops = (InstanceConfig.Ops) saved.get("ops");
        assertTrue(ops.autoRestart());
        assertEquals(4, ops.maxAutoRestarts());
        assertEquals(15, ops.backupRetention());
    }
}
