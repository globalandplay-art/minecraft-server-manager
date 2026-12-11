package msl.app;

import msl.core.Data;
import org.junit.jupiter.api.Test;
import org.junit.jupiter.api.io.TempDir;
import java.io.*;
import java.nio.file.*;
import java.security.MessageDigest;
import java.util.*;
import java.util.concurrent.*;
import java.util.zip.*;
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

    @Test void p0_restoreWithRetentionOneAndFullQueueAndCorruptZip() throws Exception {
        var data = new Data(temp.resolve("data-p0-1"));
        UUID id = UUID.randomUUID();
        Path dir = data.instance(id);
        Path server = Files.createDirectories(dir.resolve("server"));
        Path world = Files.createDirectories(server.resolve("world"));
        Files.writeString(server.resolve("server.properties"), "level-name=world\nserver-ip=127.0.0.1\nserver-port=25565\n");
        Data.write(dir.resolve("instance.json"), new Data.Instance(id, "Ret1", "vanilla", "1.21.1", 21, "java", 25565, 2048));
        Data.write(dir.resolve("ops.json"), new InstanceConfig.Ops(false, 3, 1));

        Files.writeString(world.resolve("level.dat"), "state-A");
        var backupA = Backups.create(data, id, "backup-A", null);

        Files.writeString(world.resolve("level.dat"), "state-B");
        Backups.restore(data, id, backupA.file(), null);
        assertEquals("state-A", Files.readString(world.resolve("level.dat")));

        // Verify a valid pre-restore snapshot containing state-B exists after restore
        var listAfter = Backups.list(data, id);
        assertFalse(listAfter.isEmpty());
        Path snapZip = dir.resolve("backups").resolve(listAfter.getFirst().file());
        assertEquals("state-B", readZipEntry(snapZip, "world/level.dat"));

        // Full retention (=2) restoring oldest backup
        Data.write(dir.resolve("ops.json"), new InstanceConfig.Ops(false, 3, 2));
        Files.writeString(world.resolve("level.dat"), "state-Oldest");
        var oldest = Backups.create(data, id, "oldest", null);
        Thread.sleep(20);
        Files.writeString(world.resolve("level.dat"), "state-Newer");
        Backups.create(data, id, "newer", null);
        Files.writeString(world.resolve("level.dat"), "state-Current-Before-Restore");
        Backups.restore(data, id, oldest.file(), null);
        assertEquals("state-Oldest", Files.readString(world.resolve("level.dat")));
        assertEquals("state-Current-Before-Restore",
                readZipEntry(dir.resolve("backups").resolve(Backups.list(data, id).getFirst().file()), "world/level.dat"));

        // Corrupt target ZIP must fail without losing current world or creating snapshot
        Path corrupt = dir.resolve("backups").resolve("corrupt.zip");
        Files.writeString(corrupt, "not-a-valid-zip");
        int countBeforeCorrupt = Backups.list(data, id).size();
        Files.writeString(world.resolve("level.dat"), "state-Safe-B");
        assertThrows(IOException.class, () -> Backups.restore(data, id, "corrupt.zip", null));
        assertEquals("state-Safe-B", Files.readString(world.resolve("level.dat")));
        assertEquals(countBeforeCorrupt, Backups.list(data, id).size());
    }

    @Test void p0_restoreScopeReconcilesDimensionsLegacyAndNonDefaultWorldName() throws Exception {
        var data = new Data(temp.resolve("data-p0-2"));
        UUID id = UUID.randomUUID();
        Path dir = data.instance(id);
        Path server = Files.createDirectories(dir.resolve("server"));
        Files.writeString(server.resolve("server.properties"), "level-name=my_smp\nserver-ip=127.0.0.1\nserver-port=25565\n");
        Data.write(dir.resolve("instance.json"), new Data.Instance(id, "ScopeTest", "paper", "1.21.1", 21, "java", 25565, 2048));

        Path plugins = Files.createDirectories(server.resolve("plugins"));
        Files.writeString(plugins.resolve("KeepPlugin.jar"), "plugin-binary-v1");
        Path customDir = Files.createDirectories(server.resolve("custom-keep"));
        Files.writeString(customDir.resolve("note.txt"), "do-not-delete");

        Path overworld = Files.createDirectories(server.resolve("my_smp"));
        Files.writeString(overworld.resolve("level.dat"), "A-overworld");
        var snapA = Backups.create(data, id, "only-overworld", null);
        assertEquals(List.of("my_smp"), snapA.worldDirs());

        // Later create nether & end with B contents and mutate overworld
        Path nether = Files.createDirectories(server.resolve("my_smp_nether"));
        Path end = Files.createDirectories(server.resolve("my_smp_the_end"));
        Files.writeString(overworld.resolve("level.dat"), "B-overworld");
        Files.writeString(nether.resolve("nether.dat"), "B-nether");
        Files.writeString(end.resolve("end.dat"), "B-end");
        Map<String, String> snapBHashes = snapshotDirTree(server, Set.of("my_smp", "my_smp_nether", "my_smp_the_end"));

        // Restore A -> must remove stale nether/end, restore overworld to A, keep plugins/custom-keep intact
        Backups.restore(data, id, snapA.file(), null);
        assertEquals("A-overworld", Files.readString(overworld.resolve("level.dat")));
        assertFalse(Files.exists(nether));
        assertFalse(Files.exists(end));
        assertEquals("plugin-binary-v1", Files.readString(plugins.resolve("KeepPlugin.jar")));
        assertEquals("do-not-delete", Files.readString(customDir.resolve("note.txt")));

        // Restore pre-restore snapshot of B -> brings back all 3 dimensions matching exact B hashes
        var preSnap = Backups.list(data, id).getFirst();
        assertEquals(List.of("my_smp", "my_smp_nether", "my_smp_the_end"), preSnap.worldDirs());
        Backups.restore(data, id, preSnap.file(), null);
        assertEquals(snapBHashes, snapshotDirTree(server, Set.of("my_smp", "my_smp_nether", "my_smp_the_end")));
        assertEquals("plugin-binary-v1", Files.readString(plugins.resolve("KeepPlugin.jar")));

        // Legacy backup without .json metadata: valid single-world archive works
        Path legacyValid = dir.resolve("backups").resolve("legacy-valid.zip");
        writeZip(legacyValid, Map.of("my_smp/level.dat", "legacy-main"));
        Backups.restore(data, id, "legacy-valid.zip", null);
        assertEquals("legacy-main", Files.readString(overworld.resolve("level.dat")));
        assertFalse(Files.exists(nether));

        // Ambiguous legacy backup (mixed unrelated roots / plugins) must be rejected cleanly
        Path legacyAmbiguous = dir.resolve("backups").resolve("legacy-ambiguous.zip");
        writeZip(legacyAmbiguous, Map.of("alpha/a.dat", "1", "beta/b.dat", "2"));
        assertThrows(IOException.class, () -> Backups.restore(data, id, "legacy-ambiguous.zip", null));
        assertEquals("legacy-main", Files.readString(overworld.resolve("level.dat")));
    }

    @Test void p0_transactionalMultiDirRestoreHandlesFailureAndCrashRecovery() throws Exception {
        var data = new Data(temp.resolve("data-p0-3"));
        UUID id = UUID.randomUUID();
        Path dir = data.instance(id);
        Path server = Files.createDirectories(dir.resolve("server"));
        Files.writeString(server.resolve("server.properties"), "level-name=world\nserver-ip=127.0.0.1\nserver-port=25565\n");
        Data.write(dir.resolve("instance.json"), new Data.Instance(id, "CrashSafe", "vanilla", "1.21.1", 21, "java", 25565, 2048));

        Path overworld = Files.createDirectories(server.resolve("world"));
        Path nether = Files.createDirectories(server.resolve("world_nether"));
        Files.writeString(overworld.resolve("level.dat"), "snapA-main");
        Files.writeString(nether.resolve("nether.dat"), "snapA-nether");
        var snapA = Backups.create(data, id, "A-both", null);

        Files.writeString(overworld.resolve("level.dat"), "stateB-main");
        Files.writeString(nether.resolve("nether.dat"), "stateB-nether");
        Map<String, String> stateBHashes = snapshotDirTree(server, Set.of("world", "world_nether"));

        // 1. Inject move failure when placing 2nd dimension from stage -> server
        var moveCount = new java.util.concurrent.atomic.AtomicInteger();
        Backups.DirectoryMover failSecondInstall = (src, dst) -> {
            if (src.getParent().getFileName().toString().startsWith(".restore-stage-") && moveCount.incrementAndGet() == 2) {
                throw new IOException("Simulated disk write failure on 2nd dimension");
            }
            Files.move(src, dst, StandardCopyOption.ATOMIC_MOVE);
        };
        assertThrows(IOException.class, () -> Backups.restore(data, id, snapA.file(), null, Backups.Limits.DEFAULT, failSecondInstall));
        assertEquals(stateBHashes, snapshotDirTree(server, Set.of("world", "world_nether")));

        // 2. Simulate process exit mid-swap after moving 1st dimension into server
        var crashCount = new java.util.concurrent.atomic.AtomicInteger();
        Backups.DirectoryMover crashAfterFirstInstall = (src, dst) -> {
            Files.move(src, dst, StandardCopyOption.ATOMIC_MOVE);
            if (src.getParent().getFileName().toString().startsWith(".restore-stage-") && crashCount.incrementAndGet() == 1) {
                throw new SimulatedProcessCrashError();
            }
        };
        assertThrows(SimulatedProcessCrashError.class, () -> Backups.restore(data, id, snapA.file(), null, Backups.Limits.DEFAULT, crashAfterFirstInstall));

        // While journal exists unreconciled, starting server must be blocked
        assertTrue(Backups.hasPendingRestore(dir));
        assertThrows(IOException.class, () -> Backups.assertNoPendingRestore(dir));

        // Simulate daemon restart reconciliation -> rolls back atomically to complete stateB
        Backups.reconcileAllPendingRestores(data);
        assertFalse(Backups.hasPendingRestore(dir));
        assertEquals(stateBHashes, snapshotDirTree(server, Set.of("world", "world_nether")));
    }

    @Test void p0_unifiedLimitsAndRestoreDeleteContentionProtection() throws Exception {
        var data = new Data(temp.resolve("data-p0-4"));
        UUID id = UUID.randomUUID();
        Path dir = data.instance(id);
        Path server = Files.createDirectories(dir.resolve("server"));
        Path world = Files.createDirectories(server.resolve("world"));
        Files.writeString(server.resolve("server.properties"), "level-name=world\nserver-ip=127.0.0.1\nserver-port=25565\n");
        Data.write(dir.resolve("instance.json"), new Data.Instance(id, "Limits", "vanilla", "1.21.1", 21, "java", 25565, 2048));

        // Exact boundary: 2 entries, 10 bytes
        Files.writeString(world.resolve("a.txt"), "12345");
        Files.writeString(world.resolve("b.txt"), "67890");
        var exactLimits = new Backups.Limits(2, 10);
        var okBackup = Backups.create(data, id, "exact", null, exactLimits);
        Backups.restore(data, id, okBackup.file(), null, exactLimits, Backups.DEFAULT_MOVER);

        // Exceed entry count (3 > 2)
        Files.writeString(world.resolve("c.txt"), "x");
        assertThrows(IOException.class, () -> Backups.create(data, id, "too-many", null, exactLimits));

        // Exceed byte size (11 > 10)
        Files.deleteIfExists(world.resolve("c.txt"));
        Files.writeString(world.resolve("b.txt"), "678901");
        assertThrows(IOException.class, () -> Backups.create(data, id, "too-big", null, exactLimits));

        // Over-limit restore rejected even for an externally supplied archive
        Path overLimitZip = dir.resolve("backups").resolve("over-limit.zip");
        writeZip(overLimitZip, Map.of("world/1.txt", "123456", "world/2.txt", "789012"));
        assertThrows(IOException.class, () -> Backups.restore(data, id, "over-limit.zip", null, exactLimits, Backups.DEFAULT_MOVER));

        // Delete vs queued/in-flight restore contention
        Files.writeString(world.resolve("b.txt"), "67890");
        var otherBackup = Backups.create(data, id, "other", null, new Backups.Limits(10, 1024));
        try (var guard = Backups.acquireRestoreProtection(data, id, okBackup.file())) {
            IOException ex = assertThrows(IOException.class, () -> Backups.delete(data, id, okBackup.file()));
            assertTrue(ex.getMessage().contains("使用中"));
            // Unrelated backups can still be deleted normally
            Backups.delete(data, id, otherBackup.file());
        }
        // Once restore guard releases, target can be deleted cleanly
        Backups.delete(data, id, okBackup.file());
    }

    @Test void p1_configSaveRollsBackAllFilesOnPartialFailure() throws Exception {
        var data = new Data(temp.resolve("cfg-rollback"));
        UUID id = UUID.randomUUID();
        Path dir = data.instance(id);
        Path server = Files.createDirectories(dir.resolve("server"));
        String origProps = "server-ip=127.0.0.1\nserver-port=25565\nmotd=Original\n";
        Files.writeString(server.resolve("server.properties"), origProps);
        Data.write(dir.resolve("instance.json"),
                new Data.Instance(id, "OrigName", "vanilla", "1.21.1", 21, "java", 25565, 2048));
        // Trap ops.json as a non-empty directory so the 3rd file write fails mid-save
        Files.writeString(Files.createDirectory(dir.resolve("ops.json")).resolve("lock"), "trap");

        String payload = """
                {
                  "name": "PartialNewName",
                  "port": 25588,
                  "memoryMiB": 4096,
                  "properties": {
                    "motd": "CorruptedPartialMotd"
                  },
                  "ops": {
                    "autoRestart": true,
                    "maxAutoRestarts": 2,
                    "backupRetention": 5
                  }
                }
                """;
        assertThrows(IOException.class, () -> InstanceConfig.save(data, id, payload));

        // Verify all committed config files rolled back cleanly rather than leaving 25588/PartialNewName
        assertEquals(origProps, Files.readString(server.resolve("server.properties")));
        Data.Instance current = data.require(id);
        assertEquals("OrigName", current.name());
        assertEquals(25565, current.port());
        assertEquals(2048, current.memoryMiB());
    }

    private static final class SimulatedProcessCrashError extends Error {}

    private static String readZipEntry(Path zip, String entryName) throws IOException {
        try (var zf = new ZipFile(zip.toFile())) {
            ZipEntry e = zf.getEntry(entryName);
            assertNotNull(e, "Missing zip entry: " + entryName);
            try (var in = zf.getInputStream(e)) {
                return new String(in.readAllBytes());
            }
        }
    }

    private static void writeZip(Path zip, Map<String, String> entries) throws IOException {
        Files.createDirectories(zip.getParent());
        try (var zos = new ZipOutputStream(Files.newOutputStream(zip))) {
            for (var kv : entries.entrySet()) {
                zos.putNextEntry(new ZipEntry(kv.getKey()));
                zos.write(kv.getValue().getBytes());
                zos.closeEntry();
            }
        }
    }

    private static Map<String, String> snapshotDirTree(Path server, Set<String> roots) throws Exception {
        var result = new TreeMap<String, String>();
        var md = MessageDigest.getInstance("SHA-256");
        for (String rootName : roots) {
            Path root = server.resolve(rootName);
            if (!Files.exists(root)) continue;
            try (var walk = Files.walk(root)) {
                for (Path p : walk.sorted().toList()) {
                    String rel = server.relativize(p).toString().replace('\\', '/');
                    if (Files.isDirectory(p)) {
                        result.put(rel + "/", "DIR");
                    } else {
                        result.put(rel, HexFormat.of().formatHex(md.digest(Files.readAllBytes(p))));
                    }
                }
            }
        }
        return result;
    }
}
