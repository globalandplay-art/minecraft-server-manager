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

        // Exact boundary: 3 entries (world/ directory + a.txt + b.txt), 10 bytes
        Files.writeString(world.resolve("a.txt"), "12345");
        Files.writeString(world.resolve("b.txt"), "67890");
        var exactLimits = new Backups.Limits(3, 10);
        var okBackup = Backups.create(data, id, "exact", null, exactLimits);
        Backups.restore(data, id, okBackup.file(), null, exactLimits, Backups.DEFAULT_MOVER);

        // Exceed entry count (4 > 3)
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

    @Test void issue1_restoreCrossWorldSnapshotProtectsReplacedWorldAndDims() throws Exception {
        var data = new Data(temp.resolve("issue1-cross-world"));
        UUID id = UUID.randomUUID();
        Path dir = data.instance(id);
        Path server = Files.createDirectories(dir.resolve("server"));
        Data.write(dir.resolve("instance.json"),
                new Data.Instance(id, "CrossWorld", "vanilla", "1.21.1", 21, "java", 25565, 2048));
        Data.write(dir.resolve("ops.json"), new InstanceConfig.Ops(false, 3, 10));

        // 1. Initial world=A, backup T
        Files.writeString(server.resolve("server.properties"), "level-name=world\nserver-ip=127.0.0.1\nserver-port=25565\n");
        Path world = Files.createDirectories(server.resolve("world"));
        Files.writeString(world.resolve("marker.txt"), "A");
        var backupT = Backups.create(data, id, "Backup T", null);
        assertEquals("world", backupT.worldName());

        // 2. Mutate world -> B, create newworld -> C, switch server.properties to level-name=newworld
        Files.writeString(world.resolve("marker.txt"), "B");
        Path newworld = Files.createDirectories(server.resolve("newworld"));
        Files.writeString(newworld.resolve("marker.txt"), "C");
        Files.writeString(server.resolve("server.properties"), "level-name=newworld\nserver-ip=127.0.0.1\nserver-port=25565\n");

        // 3. Restore T -> world becomes A, newworld stays C, level-name stays newworld, AND snapshot holds B!
        Backups.restore(data, id, backupT.file(), null);
        assertEquals("A", Files.readString(world.resolve("marker.txt")));
        assertEquals("C", Files.readString(newworld.resolve("marker.txt")));
        assertEquals("newworld", readServerProp(server.resolve("server.properties"), "level-name"));

        var entries = Backups.list(data, id);
        var snapshot = entries.stream()
                .filter(e -> e.note().contains("恢复前自动快照"))
                .findFirst()
                .orElseThrow();
        assertEquals("world", snapshot.worldName(), "Protection snapshot must record replaced worldName=world");
        assertTrue(snapshot.worldDirs().contains("world"));
        assertFalse(snapshot.worldDirs().contains("newworld"));

        Path snapshotZip = dir.resolve("backups").resolve(snapshot.file());
        String snapContent = readZipEntry(snapshotZip, "world/marker.txt");
        assertEquals(sha256("B"), sha256(snapContent), "Protection snapshot must contain B, not C");

        // Restore protection snapshot to prove B can be recovered cleanly
        Backups.restore(data, id, snapshot.file(), null);
        assertEquals("B", Files.readString(world.resolve("marker.txt")));
        assertEquals("C", Files.readString(newworld.resolve("marker.txt")));
        assertEquals("newworld", readServerProp(server.resolve("server.properties"), "level-name"));

        // 4. Multi-dimension cross-world restore (world + world_nether + world_the_end while active is newworld)
        Path nether = Files.createDirectories(server.resolve("world_nether"));
        Path end = Files.createDirectories(server.resolve("world_the_end"));
        Files.writeString(world.resolve("marker.txt"), "A-overworld");
        Files.writeString(nether.resolve("dim.txt"), "A-nether");
        Files.writeString(end.resolve("dim.txt"), "A-end");
        Files.writeString(server.resolve("server.properties"), "level-name=world\nserver-ip=127.0.0.1\nserver-port=25565\n");
        var backupDimsT = Backups.create(data, id, "Backup 3Dims", null);

        Files.writeString(world.resolve("marker.txt"), "B-overworld");
        Files.writeString(nether.resolve("dim.txt"), "B-nether");
        Files.writeString(end.resolve("dim.txt"), "B-end");
        Files.writeString(server.resolve("server.properties"), "level-name=newworld\nserver-ip=127.0.0.1\nserver-port=25565\n");

        var before3DimFiles = Backups.list(data, id).stream().map(Backups.BackupEntry::file).collect(java.util.stream.Collectors.toSet());
        Backups.restore(data, id, backupDimsT.file(), null);
        assertEquals("A-overworld", Files.readString(world.resolve("marker.txt")));
        assertEquals("A-nether", Files.readString(nether.resolve("dim.txt")));
        assertEquals("A-end", Files.readString(end.resolve("dim.txt")));
        assertEquals("C", Files.readString(newworld.resolve("marker.txt")));

        var snap3 = Backups.list(data, id).stream()
                .filter(e -> !before3DimFiles.contains(e.file()) && e.note().contains("恢复前自动快照"))
                .findFirst()
                .orElseThrow();
        Path snap3Zip = dir.resolve("backups").resolve(snap3.file());
        assertEquals("B-overworld", readZipEntry(snap3Zip, "world/marker.txt"));
        assertEquals("B-nether", readZipEntry(snap3Zip, "world_nether/dim.txt"));
        assertEquals("B-end", readZipEntry(snap3Zip, "world_the_end/dim.txt"));

        // 5. Snapshot write/verify failure must abort BEFORE modifying ANY directory on disk
        Files.writeString(world.resolve("marker.txt"), "B-keep");
        Files.writeString(nether.resolve("dim.txt"), "B-nether-keep");
        Files.writeString(end.resolve("dim.txt"), "B-end-keep");
        var treeBeforeFail = snapshotDirTree(server, Set.of("world", "world_nether", "world_the_end", "newworld"));
        var backupsBeforeFail = Backups.list(data, id).stream().map(Backups.BackupEntry::file).toList();

        assertThrows(IOException.class, () -> Backups.restore(
                data, id, backupDimsT.file(), null, Backups.Limits.DEFAULT, Backups.DEFAULT_MOVER,
                (snapZip, expectedDirs) -> { throw new IOException("Simulated pre-restore snapshot write error"); }));

        assertEquals(treeBeforeFail, snapshotDirTree(server, Set.of("world", "world_nether", "world_the_end", "newworld")),
                "Failed protection snapshot must leave every directory hash untouched");
        assertEquals(backupsBeforeFail, Backups.list(data, id).stream().map(Backups.BackupEntry::file).toList(),
                "Failed protection snapshot must not publish partial backup metadata");
    }

    @Test void issue2_emptyAndSessionLockOnlyDimensionsBackupAndRestore() throws Exception {
        var data = new Data(temp.resolve("issue2-empty-dims"));
        UUID id = UUID.randomUUID();
        Path dir = data.instance(id);
        Path server = Files.createDirectories(dir.resolve("server"));
        Data.write(dir.resolve("instance.json"),
                new Data.Instance(id, "EmptyDims", "vanilla", "1.21.1", 21, "java", 25565, 2048));
        Files.writeString(server.resolve("server.properties"), "level-name=world\nserver-ip=127.0.0.1\nserver-port=25565\n");

        Path world = Files.createDirectories(server.resolve("world"));
        Path region = Files.createDirectories(world.resolve("region"));
        Files.writeString(region.resolve("r.0.0.mca"), "region-v1");
        Files.writeString(world.resolve("session.lock"), "lock");

        // world_nether contains ONLY session.lock; world_the_end is completely empty
        Path nether = Files.createDirectories(server.resolve("world_nether"));
        Files.writeString(nether.resolve("session.lock"), "nether-lock");
        Path end = Files.createDirectories(server.resolve("world_the_end"));

        var backup = Backups.create(data, id, "With empty dims", null);
        assertEquals(List.of("world", "world_nether", "world_the_end"), backup.worldDirs());

        // Verify archive excludes session.lock while retaining dimension directories
        Path zipPath = dir.resolve("backups").resolve(backup.file());
        try (var zf = new ZipFile(zipPath.toFile())) {
            assertNull(zf.getEntry("world/session.lock"), "Archive must exclude world/session.lock");
            assertNull(zf.getEntry("world_nether/session.lock"), "Archive must exclude world_nether/session.lock");
        }

        // Mutate world and delete empty dimensions, then restore immediately
        Files.writeString(region.resolve("r.0.0.mca"), "region-v2-dirty");
        Data.discardStage(nether);
        Data.discardStage(end);

        String expectedRegionHash = sha256("region-v1");
        Backups.restore(data, id, backup.file(), null);

        assertEquals(expectedRegionHash, sha256(Files.readString(server.resolve("world/region/r.0.0.mca"))));
        assertTrue(Files.isDirectory(server.resolve("world_nether")), "world_nether (session.lock-only) must be restored");
        assertTrue(Files.isDirectory(server.resolve("world_the_end")), "world_the_end (completely empty) must be restored");
        assertFalse(Files.exists(server.resolve("world/session.lock")));
        assertFalse(Files.exists(server.resolve("world_nether/session.lock")));

        // Corrupt/incomplete archive missing a listed dimension must still fail and preserve current world
        Files.writeString(region.resolve("r.0.0.mca"), "current-world-keep");
        Path brokenZip = dir.resolve("backups").resolve("missing-dim.zip");
        writeZip(brokenZip, Map.of("world/region/r.0.0.mca", "tampered"));
        Data.write(dir.resolve("backups").resolve("missing-dim.zip.json"),
                new Backups.BackupEntry("missing-dim.zip", backup.createdAt(), "world",
                        Files.size(brokenZip), "broken", List.of("world", "world_nether")));
        assertThrows(IOException.class, () -> Backups.restore(data, id, "missing-dim.zip", null));
        assertEquals("current-world-keep", Files.readString(server.resolve("world/region/r.0.0.mca")));
        assertTrue(Files.isDirectory(server.resolve("world_nether")));
    }

    @Test void repro1_zipOnlyNonDefaultSurvivalWorldListMustMatchActualRestoreTarget() throws Exception {
        var data = new Data(temp.resolve("repro1-survival-zip-only"));
        UUID id = UUID.randomUUID();
        Path dir = data.instance(id);
        Path server = Files.createDirectories(dir.resolve("server"));
        Data.write(dir.resolve("instance.json"),
                new Data.Instance(id, "SurvivalSrv", "vanilla", "1.21.1", 21, "java", 25565, 2048));
        Files.writeString(server.resolve("server.properties"), "level-name=survival\nserver-ip=127.0.0.1\nserver-port=25565\n");

        Path survival = Files.createDirectories(server.resolve("survival"));
        Files.writeString(survival.resolve("marker.txt"), "A");
        Path siblingUnrelated = Files.createDirectories(server.resolve("creative_other"));
        Files.writeString(siblingUnrelated.resolve("marker.txt"), "UNTOUCHED-SIBLING");
        String siblingHashBefore = sha256("UNTOUCHED-SIBLING");
        var backupT = Backups.create(data, id, "Survival T", null);

        Files.writeString(survival.resolve("marker.txt"), "B");
        String hashB = sha256("B");
        // 1) ZIP-only (remove .json metadata) -> list & previewRestore must derive survival cleanly
        Files.deleteIfExists(dir.resolve("backups").resolve(backupT.file() + ".json"));

        var listed = Backups.list(data, id);
        assertEquals(1, listed.size());
        assertEquals("survival", listed.getFirst().worldName());
        assertEquals(List.of("survival"), listed.getFirst().worldDirs());

        var zipOnlyPreview = Backups.previewRestore(data, id, backupT.file());
        assertTrue(zipOnlyPreview.resolvable());
        assertEquals("survival", zipOnlyPreview.configuredWorld());
        assertEquals("survival", zipOnlyPreview.targetWorld());
        assertEquals(List.of("survival"), zipOnlyPreview.affectedDirs());
        assertFalse(Files.exists(server.resolve("world")));

        // Before confirm (cancelled path), marker stays B and sibling stays untouched
        assertEquals(hashB, sha256(Files.readString(survival.resolve("marker.txt"))));
        assertEquals(siblingHashBefore, sha256(Files.readString(siblingUnrelated.resolve("marker.txt"))));

        // Confirmed restore brings survival back to A, leaves sibling untouched
        Backups.restore(data, id, backupT.file(), zipOnlyPreview.fingerprint(), null,
                Backups.Limits.DEFAULT, Backups.DEFAULT_MOVER, Backups.DEFAULT_VERIFIER);
        assertEquals("A", Files.readString(survival.resolve("marker.txt")));
        assertEquals(sha256("A"), sha256(Files.readString(survival.resolve("marker.txt"))));
        assertEquals(siblingHashBefore, sha256(Files.readString(siblingUnrelated.resolve("marker.txt"))));
        assertFalse(Files.exists(server.resolve("world")));

        // 2) Corrupt metadata (.json invalid JSON) -> preview blocks with clear reason & restore fails safely
        Path corruptMetaBackup = dir.resolve("backups").resolve(backupT.file() + ".json");
        Files.writeString(survival.resolve("marker.txt"), "KEEP-SAFE");
        Files.writeString(corruptMetaBackup, "{broken-json");
        var corruptPreview = Backups.previewRestore(data, id, backupT.file());
        assertFalse(corruptPreview.resolvable());
        assertTrue(corruptPreview.reason().contains("元数据"));
        assertThrows(IOException.class, () -> Backups.restore(data, id, backupT.file(), null));
        assertEquals("KEEP-SAFE", Files.readString(survival.resolve("marker.txt")));
        Files.deleteIfExists(corruptMetaBackup);

        // 3) Default world (with nether) & Cross-world (backup world=default_w, configured=survival) preview
        Files.writeString(server.resolve("server.properties"), "level-name=world\nserver-ip=127.0.0.1\nserver-port=25565\n");
        Path defWorld = Files.createDirectories(server.resolve("world"));
        Path defNether = Files.createDirectories(server.resolve("world_nether"));
        Files.writeString(defWorld.resolve("marker.txt"), "DEF-1");
        Files.writeString(defNether.resolve("dim.txt"), "DEF-NETHER");
        var defBackup = Backups.create(data, id, "Default 2Dim", null);
        var defPreview = Backups.previewRestore(data, id, defBackup.file());
        assertTrue(defPreview.resolvable());
        assertEquals("world", defPreview.configuredWorld());
        assertEquals("world", defPreview.targetWorld());
        assertEquals(List.of("world", "world_nether"), defPreview.affectedDirs());

        // Switch configured level-name back to survival -> preview distinguishes configured=survival vs target=world
        Files.writeString(server.resolve("server.properties"), "level-name=survival\nserver-ip=127.0.0.1\nserver-port=25565\n");
        var mismatchPreview = Backups.previewRestore(data, id, defBackup.file());
        assertTrue(mismatchPreview.resolvable());
        assertEquals("survival", mismatchPreview.configuredWorld());
        assertEquals("world", mismatchPreview.targetWorld());
        assertEquals(List.of("world", "world_nether"), mismatchPreview.affectedDirs());

        // 4) Changed target/config after preview invalidates old fingerprint
        Files.writeString(server.resolve("server.properties"), "level-name=other_world\nserver-ip=127.0.0.1\nserver-port=25565\n");
        IOException fpEx = assertThrows(IOException.class, () -> Backups.restore(
                data, id, defBackup.file(), mismatchPreview.fingerprint(), null,
                Backups.Limits.DEFAULT, Backups.DEFAULT_MOVER, Backups.DEFAULT_VERIFIER));
        assertTrue(fpEx.getMessage().contains("重新确认"));
        assertEquals(siblingHashBefore, sha256(Files.readString(siblingUnrelated.resolve("marker.txt"))));
    }

    @Test void repro2_deleteAfterUnprotectedCheckMustNotDeleteConcurrentlyRegisteredRestore() throws Exception {
        var data = new Data(temp.resolve("repro2-delete-acquire-race"));
        UUID id = UUID.randomUUID();
        Path dir = data.instance(id);
        Path server = Files.createDirectories(dir.resolve("server"));
        Data.write(dir.resolve("instance.json"),
                new Data.Instance(id, "RaceSrv", "vanilla", "1.21.1", 21, "java", 25565, 2048));
        Files.writeString(server.resolve("server.properties"), "level-name=world\nserver-ip=127.0.0.1\nserver-port=25565\n");
        Path world = Files.createDirectories(server.resolve("world"));
        Files.writeString(world.resolve("marker.txt"), "safe");
        var backup = Backups.create(data, id, "target", null);
        var backupOther = Backups.create(data, id, "unrelated", null);

        // Interleaving A: Delete claims exclusion first, pauses before unlink -> concurrent Restore waits & fails cleanly
        var deleteChecked = new CountDownLatch(1);
        var allowDeleteResume = new CountDownLatch(1);
        var rEntered = new CountDownLatch(1);
        Backups.onDeleteAfterUnprotectedCheckHook = () -> {
            deleteChecked.countDown();
            try { assertTrue(allowDeleteResume.await(5, TimeUnit.SECONDS)); }
            catch (InterruptedException ignored) { Thread.currentThread().interrupt(); }
        };
        Backups.onAcquireBeforeLockHook = rEntered::countDown;
        try {
            var pool = Executors.newFixedThreadPool(2);
            try {
                Future<String> deleteFuture = pool.submit(() -> Backups.delete(data, id, backup.file()));
                assertTrue(deleteChecked.await(5, TimeUnit.SECONDS));

                var refHolder = new java.util.concurrent.atomic.AtomicReference<AutoCloseable>();
                var acquireErr = new java.util.concurrent.atomic.AtomicReference<Throwable>();
                Thread rThread = new Thread(() -> {
                    try {
                        refHolder.set(Backups.acquireRestoreProtection(data, id, backup.file()));
                    } catch (Throwable t) {
                        acquireErr.set(t);
                    }
                }, "restore-acquirer");
                rThread.start();
                assertTrue(rEntered.await(5, TimeUnit.SECONDS));

                long deadline = System.nanoTime() + TimeUnit.MILLISECONDS.toNanos(400);
                while (rThread.isAlive() && rThread.getState() != Thread.State.BLOCKED && System.nanoTime() < deadline) {
                    Thread.onSpinWait();
                }

                allowDeleteResume.countDown();
                rThread.join(5000);
                Path zipPath = dir.resolve("backups").resolve(backup.file());
                deleteFuture.get(5, TimeUnit.SECONDS);

                assertNull(refHolder.get(), "Restore must fail when delete claimed archive first");
                assertNotNull(acquireErr.get());
                assertFalse(Files.exists(zipPath));
            } finally {
                pool.shutdownNow();
            }
        } finally {
            Backups.onDeleteAfterUnprotectedCheckHook = null;
            Backups.onAcquireBeforeLockHook = null;
        }

        // Recreate target for Interleaving B, C, and multi-holder + unrelated parallel delete checks
        var target2 = Backups.create(data, id, "target2", null);

        // Interleaving B: Restore registers protection first (pauses after register) -> Delete must reject with 使用中
        Path archives = dir.resolve("backups");
        // Equal hashes even with Windows case folding.
        Path firstZip = Files.copy(archives.resolve(target2.file()), archives.resolve("C0.zip"));
        Path otherZip = Files.copy(archives.resolve(backupOther.file()), archives.resolve("BO.zip"));
        assertEquals(firstZip.hashCode(), otherZip.hashCode());
        var events = new java.util.concurrent.ConcurrentLinkedQueue<String>();
        var worker = new java.util.concurrent.atomic.AtomicReference<Thread>();
        var rRegistered = new CountDownLatch(1);
        var allowAcquireFinish = new CountDownLatch(1);
        Backups.onAcquireAfterRegisterHook = () -> {
            worker.set(Thread.currentThread());
            events.add("restore locked and registered");
            rRegistered.countDown();
            try { assertTrue(allowAcquireFinish.await(5, TimeUnit.SECONDS)); events.add("restore leaving monitor"); }
            catch (InterruptedException ignored) { Thread.currentThread().interrupt(); }
        };
        try {
            var pool = Executors.newFixedThreadPool(2);
            try {
                Future<AutoCloseable> guardFuture = pool.submit(() -> Backups.acquireRestoreProtection(data, id, "C0.zip"));


                var delErr = new java.util.concurrent.atomic.AtomicReference<Throwable>();
                Thread dThread = new Thread(() -> {
                    events.add("delete waiting");
                    try {
                        Backups.delete(data, id, "C0.zip");
                    } catch (Throwable t) {
                        delErr.set(t);
                        events.add("delete rejected");
                    }
                }, "delete-contender");
                try {
                    assertTrue(rRegistered.await(5, TimeUnit.SECONDS));
                    dThread.start();
                    long deadline = System.nanoTime() + TimeUnit.SECONDS.toNanos(2);
                    while (dThread.isAlive() && dThread.getState() != Thread.State.BLOCKED && System.nanoTime() < deadline) {
                        Thread.sleep(1);
                    }
                    // Parallel unrelated delete must still succeed immediately while target2 is protected!
                    assertEquals(Thread.State.BLOCKED, dThread.getState());
                    events.add("collision delete started");
                    pool.submit(() -> { Backups.delete(data, id, "BO.zip"); return null; }).get(2, TimeUnit.SECONDS);
                    events.add("collision delete finished");
                    assertFalse(Files.exists(otherZip));

                    allowAcquireFinish.countDown();
                    dThread.join(5000);
                    try (var guard = guardFuture.get(5, TimeUnit.SECONDS)) {
                        assertNotNull(delErr.get());
                        assertTrue(delErr.get().getMessage().contains("使用中"));
                        assertTrue(Files.exists(dir.resolve("backups").resolve("C0.zip")));
                    }
                } catch (Throwable failure) {
                    System.err.printf("events=%s registered=%d release=%d future=%s first=%s other=%s%n",
                        events, rRegistered.getCount(), allowAcquireFinish.getCount(), guardFuture.state(),
                        Files.exists(firstZip), Files.exists(otherZip));
                    for (Thread thread : new Thread[]{worker.get(), dThread}) if (thread != null)
                        System.err.println(thread + " " + thread.getState() + java.util.Arrays.toString(thread.getStackTrace()));
                    if (delErr.get() != null) delErr.get().printStackTrace();
                    allowAcquireFinish.countDown();
                    try (var guard = guardFuture.get(5, TimeUnit.SECONDS)) { }
                    catch (Exception e) { e.printStackTrace(); failure.addSuppressed(e); }
                    throw failure;
                } finally { allowAcquireFinish.countDown(); }
            } finally {
                pool.shutdownNow();
            }
        } finally {
            Backups.onAcquireAfterRegisterHook = null;
        }

        // Interleaving C: Last old ref release concurrently races new acquire -> new acquire keeps slot protected; 2 holders refcount
        var guard1 = Backups.acquireRestoreProtection(data, id, target2.file());
        var oldReleasedRef = new CountDownLatch(1);
        var allowReleaseFinish = new CountDownLatch(1);
        Backups.onReleaseAfterDecrementHook = () -> {
            oldReleasedRef.countDown();
            try { assertTrue(allowReleaseFinish.await(5, TimeUnit.SECONDS)); }
            catch (InterruptedException ignored) { Thread.currentThread().interrupt(); }
        };
        try {
            var pool = Executors.newFixedThreadPool(2);
            try {
                Future<?> releaseFuture = pool.submit(() -> {
                    guard1.close();
                    return null;
                });
                assertTrue(oldReleasedRef.await(5, TimeUnit.SECONDS));

                // Concurrently acquire new guard while guard1's release hasn't finished unpinning
                var guard2 = Backups.acquireRestoreProtection(data, id, target2.file());
                var guard3 = Backups.acquireRestoreProtection(data, id, target2.file());
                allowReleaseFinish.countDown();
                releaseFuture.get(5, TimeUnit.SECONDS);

                // Even after guard1 finished releasing, guard2+guard3 keep target2 protected
                assertTrue(Backups.isRestoreProtected(dir.resolve("backups").resolve(target2.file())));
                IOException ex1 = assertThrows(IOException.class, () -> Backups.delete(data, id, target2.file()));
                assertTrue(ex1.getMessage().contains("使用中"));

                // Cancel one holder -> still protected by remaining holder
                guard2.close();
                IOException ex2 = assertThrows(IOException.class, () -> Backups.delete(data, id, target2.file()));
                assertTrue(ex2.getMessage().contains("使用中"));

                // Last holder released -> now deletable
                guard3.close();
                Backups.delete(data, id, target2.file());
            } finally {
                pool.shutdownNow();
            }
        } finally {
            Backups.onReleaseAfterDecrementHook = null;
        }
    }

    @Test void p0_rejectsTamperedMetadataNonWorldOverwriteAndEvilWorldNames() throws Exception {
        var data = new Data(temp.resolve("data-p0-sec-meta"));
        UUID id = UUID.randomUUID();
        Path dir = data.instance(id);
        Path server = Files.createDirectories(dir.resolve("server"));
        Path world = Files.createDirectories(server.resolve("world"));
        Path plugins = Files.createDirectories(server.resolve("plugins"));
        Path mods = Files.createDirectories(server.resolve("mods"));
        Files.writeString(world.resolve("level.dat"), "safe-world");
        Files.writeString(plugins.resolve("Keep.jar"), "real-plugin");
        Files.writeString(mods.resolve("KeepMod.jar"), "real-mod");
        Files.writeString(server.resolve("server.properties"), "level-name=world\nserver-ip=127.0.0.1\nserver-port=25565\n");
        Data.write(dir.resolve("instance.json"), new Data.Instance(id, "SecMeta", "paper", "1.21.1", 21, "java", 25565, 2048));
        Path backupsDir = Files.createDirectories(dir.resolve("backups"));

        // 1. Tampered metadata + zip trying to overwrite plugins/ directly
        Path evilPlugins = backupsDir.resolve("evil-plugins.zip");
        writeZip(evilPlugins, Map.of("plugins/Evil.jar", "pwned"));
        Data.write(backupsDir.resolve("evil-plugins.zip.json"),
                new Backups.BackupEntry("evil-plugins.zip", "2026-12-12T00:00:00Z", "plugins", Files.size(evilPlugins), "", List.of("plugins")));
        assertThrows(IOException.class, () -> Backups.restore(data, id, "evil-plugins.zip", null));
        assertEquals("real-plugin", Files.readString(plugins.resolve("Keep.jar")));
        assertFalse(Files.exists(plugins.resolve("Evil.jar")));

        // 2. Tampered metadata smuggling plugins/ alongside world/
        Path smuggled = backupsDir.resolve("smuggled.zip");
        writeZip(smuggled, Map.of("world/level.dat", "new-world", "plugins/Evil.jar", "pwned"));
        Data.write(backupsDir.resolve("smuggled.zip.json"),
                new Backups.BackupEntry("smuggled.zip", "2026-12-12T00:00:00Z", "world", Files.size(smuggled), "", List.of("world", "plugins")));
        assertThrows(IOException.class, () -> Backups.restore(data, id, "smuggled.zip", null));
        assertEquals("safe-world", Files.readString(world.resolve("level.dat")));
        assertFalse(Files.exists(plugins.resolve("Evil.jar")));

        // 3. Tampered worldName with traversal or mismatch
        Path evilWorldName = backupsDir.resolve("evil-worldname.zip");
        writeZip(evilWorldName, Map.of("world/level.dat", "x"));
        Data.write(backupsDir.resolve("evil-worldname.zip.json"),
                new Backups.BackupEntry("evil-worldname.zip", "2026-12-12T00:00:00Z", "../../escape", Files.size(evilWorldName), "", List.of("world")));
        assertThrows(IOException.class, () -> Backups.restore(data, id, "evil-worldname.zip", null));

        // 4. Corrupt metadata JSON
        Path corruptMetaZip = backupsDir.resolve("corrupt-meta.zip");
        writeZip(corruptMetaZip, Map.of("world/level.dat", "x"));
        Files.writeString(backupsDir.resolve("corrupt-meta.zip.json"), "{broken-json");
        assertThrows(IOException.class, () -> Backups.restore(data, id, "corrupt-meta.zip", null));

        assertEquals("safe-world", Files.readString(world.resolve("level.dat")));
        assertEquals("real-plugin", Files.readString(plugins.resolve("Keep.jar")));
        assertEquals("real-mod", Files.readString(mods.resolve("KeepMod.jar")));
    }

    @Test void p0_rejectsTraversalAbsolutePathsWindowsDevicesCaseConflictsAndZipBomb() throws Exception {
        var data = new Data(temp.resolve("data-p0-sec-paths"));
        UUID id = UUID.randomUUID();
        Path dir = data.instance(id);
        Path server = Files.createDirectories(dir.resolve("server"));
        Path world = Files.createDirectories(server.resolve("world"));
        Files.writeString(world.resolve("level.dat"), "intact");
        Files.writeString(server.resolve("server.properties"), "level-name=world\nserver-ip=127.0.0.1\nserver-port=25565\n");
        Data.write(dir.resolve("instance.json"), new Data.Instance(id, "SecPaths", "vanilla", "1.21.1", 21, "java", 25565, 2048));
        Path backupsDir = Files.createDirectories(dir.resolve("backups"));

        // Traversal, absolute, UNC, Windows reserved device names
        List<String> badEntries = List.of(
                "world/../evil.txt",
                "../world/level.dat",
                "/etc/passwd",
                "C:/Windows/win.ini",
                "\\\\server\\share\\file.txt",
                "world/CON.txt",
                "world/NUL",
                "world/COM1.dat",
                "world/bad*name.txt",
                "world/trailing. "
        );
        int idx = 0;
        for (String bad : badEntries) {
            String fname = "bad-" + (++idx) + ".zip";
            writeZip(backupsDir.resolve(fname), Map.of(bad, "evil"));
            assertThrows(IOException.class, () -> Backups.restore(data, id, fname, null), "Should reject: " + bad);
        }

        // Case-insensitive path collision
        Path caseConflict = backupsDir.resolve("case-conflict.zip");
        try (var zos = new ZipOutputStream(Files.newOutputStream(caseConflict))) {
            zos.putNextEntry(new ZipEntry("world/Level.dat"));
            zos.write("A".getBytes());
            zos.closeEntry();
            zos.putNextEntry(new ZipEntry("world/level.dat"));
            zos.write("B".getBytes());
            zos.closeEntry();
        }
        assertThrows(IOException.class, () -> Backups.restore(data, id, "case-conflict.zip", null));

        // File vs directory collision
        Path dirFileConflict = backupsDir.resolve("dir-file-conflict.zip");
        try (var zos = new ZipOutputStream(Files.newOutputStream(dirFileConflict))) {
            zos.putNextEntry(new ZipEntry("world/region"));
            zos.write("file".getBytes());
            zos.closeEntry();
            zos.putNextEntry(new ZipEntry("world/region/r.0.0.mca"));
            zos.write("nested".getBytes());
            zos.closeEntry();
        }
        assertThrows(IOException.class, () -> Backups.restore(data, id, "dir-file-conflict.zip", null));

        // Abnormal compression ratio (ZIP bomb: 2 MiB zeros compresses to ~2 KB => ratio > 500x)
        Path bomb = backupsDir.resolve("zip-bomb.zip");
        try (var zos = new ZipOutputStream(Files.newOutputStream(bomb))) {
            zos.setLevel(Deflater.BEST_COMPRESSION);
            zos.putNextEntry(new ZipEntry("world/zeros.dat"));
            byte[] zeros = new byte[2 * 1024 * 1024];
            zos.write(zeros);
            zos.closeEntry();
        }
        assertThrows(IOException.class, () -> Backups.restore(data, id, "zip-bomb.zip", null,
                new Backups.Limits(100, 16L * 1024 * 1024, 50.0), Backups.DEFAULT_MOVER));

        assertEquals("intact", Files.readString(world.resolve("level.dat")));
    }

    @Test void p0_rejectsSymlinkOrJunctionTargetAndPreservesOutsideFiles() throws Exception {
        var data = new Data(temp.resolve("data-p0-sec-link"));
        UUID id = UUID.randomUUID();
        Path dir = data.instance(id);
        Path server = Files.createDirectories(dir.resolve("server"));
        Path outside = Files.createDirectories(temp.resolve("outside-secret"));
        Files.writeString(outside.resolve("secret.txt"), "do-not-touch");
        Files.writeString(server.resolve("server.properties"), "level-name=world\nserver-ip=127.0.0.1\nserver-port=25565\n");
        Data.write(dir.resolve("instance.json"), new Data.Instance(id, "SecLink", "vanilla", "1.21.1", 21, "java", 25565, 2048));

        Path worldPath = server.resolve("world");
        boolean linkCreated = false;
        if (System.getProperty("os.name").toLowerCase(Locale.ROOT).contains("win")) {
            try {
                Process p = new ProcessBuilder("cmd.exe", "/c", "mklink", "/J", worldPath.toString(), outside.toString())
                        .redirectErrorStream(true).start();
                linkCreated = (p.waitFor() == 0) && Files.exists(worldPath, LinkOption.NOFOLLOW_LINKS);
            } catch (IOException ignored) {
            }
            if (!linkCreated) {
                try {
                    Files.createSymbolicLink(worldPath, outside);
                    linkCreated = Files.exists(worldPath, LinkOption.NOFOLLOW_LINKS);
                } catch (IOException | UnsupportedOperationException | SecurityException ignored) {
                }
            }
        } else {
            Files.createSymbolicLink(worldPath, outside);
            linkCreated = true;
        }
        org.junit.jupiter.api.Assumptions.assumeTrue(linkCreated, "OS/sandbox blocks junction & symlink creation");
        assertTrue(Data.isLinkOrReparsePoint(worldPath));

        Path validZip = dir.resolve("backups").resolve("valid.zip");
        writeZip(validZip, Map.of("world/level.dat", "restored"));
        assertThrows(IOException.class, () -> Backups.restore(data, id, "valid.zip", null));
        assertEquals("do-not-touch", Files.readString(outside.resolve("secret.txt")));

        // Verify Data.discardStage removes the link itself without touching outside target
        Data.discardStage(worldPath);
        assertFalse(Files.exists(worldPath, LinkOption.NOFOLLOW_LINKS));
        assertEquals("do-not-touch", Files.readString(outside.resolve("secret.txt")));
    }

    @Test void p0_cancelledRestoreLeavesWorldIntactAndCleansStage() throws Exception {
        var data = new Data(temp.resolve("data-p0-cancel"));
        UUID id = UUID.randomUUID();
        Path dir = data.instance(id);
        Path server = Files.createDirectories(dir.resolve("server"));
        Path world = Files.createDirectories(server.resolve("world"));
        Files.writeString(world.resolve("level.dat"), "before-cancel");
        Files.writeString(server.resolve("server.properties"), "level-name=world\nserver-ip=127.0.0.1\nserver-port=25565\n");
        Data.write(dir.resolve("instance.json"), new Data.Instance(id, "CancelTest", "vanilla", "1.21.1", 21, "java", 25565, 2048));

        var snap = Backups.create(data, id, "snap", null);
        Files.writeString(world.resolve("level.dat"), "current-live");

        Thread.currentThread().interrupt();
        try {
            assertThrows(IOException.class, () -> Backups.restore(data, id, snap.file(), null));
        } finally {
            Thread.interrupted(); // clear interrupt flag
        }
        assertEquals("current-live", Files.readString(world.resolve("level.dat")));
        assertFalse(Backups.hasPendingRestore(dir));
        try (var s = Files.list(dir)) {
            assertTrue(s.noneMatch(p -> p.getFileName().toString().startsWith(".restore-stage-")));
        }
    }

    private static String readServerProp(Path file, String key) throws IOException {
        var props = new Properties();
        try (var in = Files.newInputStream(file)) { props.load(in); }
        return props.getProperty(key, "");
    }

    private static String sha256(String text) throws Exception {
        var md = MessageDigest.getInstance("SHA-256");
        return HexFormat.of().formatHex(md.digest(text.getBytes(java.nio.charset.StandardCharsets.UTF_8)));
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

    @Test void hardened_positiveWorldAuthRejectsForgedDirsAndBadJournalWhileAllowingTrustedHistory() throws Exception {
        var data = new Data(temp.resolve("hardened-auth"));
        UUID id = UUID.randomUUID();
        Path dir = data.instance(id);
        Path server = Files.createDirectories(dir.resolve("server"));
        Data.write(dir.resolve("instance.json"),
                new Data.Instance(id, "AuthSrv", "vanilla", "1.21.1", 21, "java", 25565, 2048));
        Files.writeString(server.resolve("server.properties"), "level-name=world\nserver-ip=127.0.0.1\nserver-port=25565\n");

        Path world = Files.createDirectories(server.resolve("world"));
        Files.writeString(world.resolve("level.dat"), "main-world");
        Path customUnregistered = Files.createDirectories(server.resolve("custom_unregistered"));
        Files.writeString(customUnregistered.resolve("secret.txt"), "keep-me");
        Path plugins = Files.createDirectories(server.resolve("plugins"));
        Files.writeString(plugins.resolve("AuthPlugin.jar"), "keep-plugin");

        // 1. Forged backup declaring unregistered directory must be rejected even if .zip + .json self-consistent
        Path backupsDir = dir.resolve("backups");
        Data.privateDirectory(backupsDir);
        Path forgedZip = backupsDir.resolve("forged-custom.zip");
        writeZip(forgedZip, Map.of("custom_unregistered/secret.txt", "overwritten"));
        Data.write(backupsDir.resolve("forged-custom.zip.json"),
                new Backups.BackupEntry("forged-custom.zip", java.time.Instant.now().toString(),
                        "custom_unregistered", Files.size(forgedZip), "forged", List.of("custom_unregistered")));

        var forgedPreview = Backups.previewRestore(data, id, "forged-custom.zip");
        assertFalse(forgedPreview.resolvable());
        assertThrows(IOException.class, () -> Backups.restore(data, id, "forged-custom.zip", null));
        assertEquals("keep-me", Files.readString(customUnregistered.resolve("secret.txt")));
        assertEquals("keep-plugin", Files.readString(plugins.resolve("AuthPlugin.jar")));

        // 2. Malicious restore-journal.json pointing to unregistered/reserved dir must be rejected on reconcile
        Path badHold = Files.createDirectories(dir.resolve(".restore-hold-bad"));
        Files.createDirectories(badHold.resolve("plugins"));
        Files.writeString(badHold.resolve("plugins/Evil.jar"), "evil");
        Data.write(dir.resolve("restore-journal.json"), Map.of(
                "state", "SWAPPING",
                "backupFile", "forged-custom.zip",
                "stageDir", ".restore-stage-bad",
                "holdDir", badHold.getFileName().toString(),
                "managedDirs", List.of("plugins"),
                "restoreDirs", List.of("plugins"),
                "originalExistingDirs", List.of("plugins"),
                "createdAt", java.time.Instant.now().toString()
        ));
        assertThrows(IOException.class, () -> Backups.reconcilePendingRestore(data, id));
        assertEquals("keep-plugin", Files.readString(plugins.resolve("AuthPlugin.jar")));
        Files.deleteIfExists(dir.resolve("restore-journal.json"));
        Data.discardStage(badHold);

        // 3. Explicitly registered / configured historical world CAN be restored safely even after switching level-name
        Files.writeString(server.resolve("server.properties"), "level-name=hist_world\nserver-ip=127.0.0.1\nserver-port=25565\n");
        Path histDir = Files.createDirectories(server.resolve("hist_world"));
        Files.writeString(histDir.resolve("level.dat"), "hist-v1");
        var histBackup = Backups.create(data, id, "Hist v1", null);
        Files.writeString(histDir.resolve("level.dat"), "hist-v2");
        Files.writeString(server.resolve("server.properties"), "level-name=world\nserver-ip=127.0.0.1\nserver-port=25565\n");

        var histPreview = Backups.previewRestore(data, id, histBackup.file());
        assertTrue(histPreview.resolvable());
        assertEquals("hist_world", histPreview.targetWorld());
        Backups.restore(data, id, histBackup.file(), null);
        assertEquals("hist-v1", Files.readString(histDir.resolve("level.dat")));
        assertEquals("keep-me", Files.readString(customUnregistered.resolve("secret.txt")));
    }

    @Test void hardened_consistentCompressionDirEntryLimitsAndContentFingerprintToctou() throws Exception {
        var data = new Data(temp.resolve("hardened-zip-fp"));
        UUID id = UUID.randomUUID();
        Path dir = data.instance(id);
        Path server = Files.createDirectories(dir.resolve("server"));
        Data.write(dir.resolve("instance.json"),
                new Data.Instance(id, "ZipHardened", "vanilla", "1.21.1", 21, "java", 25565, 2048));
        Files.writeString(server.resolve("server.properties"), "level-name=world\nserver-ip=127.0.0.1\nserver-port=25565\n");

        // 1. High-compression 2 MiB world data must round-trip cleanly (create -> preview -> restore)
        Path world = Files.createDirectories(server.resolve("world"));
        byte[] highlyCompressible = new byte[2 * 1024 * 1024];
        Files.write(world.resolve("region_zeros.dat"), highlyCompressible);
        var highBackup = Backups.create(data, id, "HighRatio", null);
        assertTrue(Files.size(dir.resolve("backups").resolve(highBackup.file())) < 8192);
        Files.writeString(world.resolve("region_zeros.dat"), "dirty");
        Backups.restore(data, id, highBackup.file(), null);
        assertEquals(2 * 1024 * 1024, Files.size(world.resolve("region_zeros.dat")));

        // 2. Entry limit MUST include directory entries (3 dirs under limit=2 must reject & clean stage)
        Path dirOnlyZip = dir.resolve("backups").resolve("three-dirs.zip");
        try (var zos = new ZipOutputStream(Files.newOutputStream(dirOnlyZip))) {
            zos.putNextEntry(new ZipEntry("world/a/"));
            zos.closeEntry();
            zos.putNextEntry(new ZipEntry("world/b/"));
            zos.closeEntry();
            zos.putNextEntry(new ZipEntry("world/c/"));
            zos.closeEntry();
        }
        assertThrows(IOException.class, () -> Backups.restore(
                data, id, "three-dirs.zip", null, new Backups.Limits(2, 1024 * 1024), Backups.DEFAULT_MOVER));
        try (var rootList = Files.list(dir)) {
            assertFalse(rootList.anyMatch(p -> p.getFileName().toString().startsWith(".restore-stage-")));
        }

        // 3. Same size & same mtime with different ZIP content MUST produce distinct fingerprints & fail TOCTOU check
        Path fpZip = dir.resolve("backups").resolve("same-stat.zip");
        writeZip(fpZip, Map.of("world/level.dat", "AAA"));
        Data.write(dir.resolve("backups").resolve("same-stat.zip.json"),
                new Backups.BackupEntry("same-stat.zip", java.time.Instant.now().toString(),
                        "world", Files.size(fpZip), "fp", List.of("world")));
        var mtime = Files.getLastModifiedTime(fpZip);
        long sizeBefore = Files.size(fpZip);
        var fp1 = Backups.previewRestore(data, id, "same-stat.zip").fingerprint();

        writeZip(fpZip, Map.of("world/level.dat", "BBB"));
        Files.setLastModifiedTime(fpZip, mtime);
        assertEquals(sizeBefore, Files.size(fpZip));
        var fp2 = Backups.previewRestore(data, id, "same-stat.zip").fingerprint();
        assertNotEquals(fp1, fp2);

        // Passing stale fp1 after content replacement must reject restore
        IOException toctouEx = assertThrows(IOException.class, () -> Backups.restore(
                data, id, "same-stat.zip", fp1, null, Backups.Limits.DEFAULT, Backups.DEFAULT_MOVER, Backups.DEFAULT_VERIFIER));
        assertTrue(toctouEx.getMessage().contains("发生变化"));
    }

    @Test void liveHotBackupCallsPrepareAndAlwaysFinishesSaveOn() throws Exception {
        var data = new Data(temp.resolve("live-hot-backup"));
        UUID id = UUID.randomUUID();
        Path dir = data.instance(id);
        Path server = Files.createDirectories(dir.resolve("server"));
        Data.write(dir.resolve("instance.json"),
                new Data.Instance(id, "HotSrv", "paper", "1.21.4", 21, "java", 25565, 2048));
        Files.writeString(server.resolve("server.properties"), "level-name=world\nserver-ip=127.0.0.1\nserver-port=25565\n");
        Path world = Files.createDirectories(server.resolve("world"));
        Files.writeString(world.resolve("level.dat"), "live-world-v1");
        Files.writeString(world.resolve("session.lock"), "active-lock");

        // Simulate running server via active.json
        Files.writeString(dir.resolve("active.json"), "{\"pid\":99999}");

        var events = new ArrayList<String>();
        Backups.LiveBackupHook hook = new Backups.LiveBackupHook() {
            @Override
            public void prepare(Path instanceDir, UUID instId) {
                events.add("prepare");
            }

            @Override
            public void finish(Path instanceDir, UUID instId) {
                events.add("finish");
            }
        };

        var entry = Backups.create(data, id, "热备份测试", null, Backups.Limits.DEFAULT, hook);
        assertEquals(List.of("prepare", "finish"), events);
        assertEquals("热备份测试", entry.note());
        assertEquals(1, Backups.list(data, id).size());

        // Restore must still be strictly blocked while active.json exists
        assertThrows(IOException.class, () -> Backups.restore(data, id, entry.file(), null));

        // Even if snapshot fails (e.g. byte limit exceeded), finish (save-on) must still run
        events.clear();
        assertThrows(IOException.class, () -> Backups.create(
                data, id, "fail", null, new Backups.Limits(100, 1), hook));
        assertEquals(List.of("prepare", "finish"), events);
    }

    @Test void scheduledBackupPolicyAndAutoTrigger() throws Exception {
        var data = new Data(temp.resolve("sched-backup"));
        UUID id = UUID.randomUUID();
        Path dir = data.instance(id);
        Path server = Files.createDirectories(dir.resolve("server"));
        Data.write(dir.resolve("instance.json"),
                new Data.Instance(id, "SchedSrv", "vanilla", "1.21.4", 21, "java", 25565, 2048));
        Files.writeString(server.resolve("server.properties"), "level-name=world\nserver-ip=127.0.0.1\nserver-port=25565\n");
        Path world = Files.createDirectories(server.resolve("world"));
        Files.writeString(world.resolve("level.dat"), "sched-v1");

        var daemon = new Daemon(data);
        @SuppressWarnings("unchecked")
        var saved = (Map<String, Object>) daemon.handle(List.of("backup-policy-save", id.toString(), "2", "true", "15"));
        assertEquals(2, saved.get("backupRetention"));
        assertEquals(true, saved.get("autoBackupEnabled"));
        assertEquals(15, saved.get("autoBackupIntervalMinutes"));

        // Before 15 minutes have elapsed, scheduler does not trigger
        long now = System.currentTimeMillis();
        daemon.runScheduledBackups(now + 5 * 60_000L);
        assertEquals(0, Backups.list(data, id).size());

        // After >= 15 minutes, scheduler submits automatic backup
        daemon.runScheduledBackups(now + 16 * 60_000L);
        long deadline = System.currentTimeMillis() + 5_000L;
        while (Backups.list(data, id).isEmpty() && System.currentTimeMillis() < deadline) {
            Thread.sleep(50);
        }
        var backups = Backups.list(data, id);
        assertEquals(1, backups.size());
        assertEquals("定时自动备份", backups.getFirst().note());
    }

    @Test void hardened_insecurePosixBackupDirectoryStillRejected() throws Exception {
        var data = new Data(temp.resolve("posix-perm-check"));
        UUID id = UUID.randomUUID();
        Path dir = data.instance(id);
        Path server = Files.createDirectories(dir.resolve("server"));
        Data.write(dir.resolve("instance.json"),
                new Data.Instance(id, "PermSrv", "vanilla", "1.21.1", 21, "java", 25565, 2048));
        Files.writeString(server.resolve("server.properties"), "level-name=world\nserver-ip=127.0.0.1\nserver-port=25565\n");
        Path world = Files.createDirectories(server.resolve("world"));
        Files.writeString(world.resolve("level.dat"), "perm-v1");

        Path backupsDir = dir.resolve("backups");
        Files.createDirectories(backupsDir);
        var posix = Files.getFileAttributeView(backupsDir, java.nio.file.attribute.PosixFileAttributeView.class);
        if (posix != null) {
            posix.setPermissions(java.nio.file.attribute.PosixFilePermissions.fromString("rwxr-xr-x"));
            IOException ex = assertThrows(IOException.class, () -> Backups.create(data, id, "should-fail", null));
            assertTrue(ex.getMessage().contains("0700"));
        } else {
            // Windows ACL path: privateDirectory enforces owner/SYSTEM/Administrators only
            Data.privateDirectory(backupsDir);
            var entry = Backups.create(data, id, "win-acl-ok", null);
            assertEquals("win-acl-ok", entry.note());
        }
    }
}
