package msl.app;

import msl.core.Data;
import java.io.*;
import java.nio.channels.FileChannel;
import java.nio.file.*;
import java.time.*;
import java.time.format.DateTimeFormatter;
import java.util.*;
import java.util.concurrent.ConcurrentHashMap;
import java.util.concurrent.atomic.AtomicInteger;
import java.util.zip.*;

final class Backups {
    private static final DateTimeFormatter STAMP = DateTimeFormatter.ofPattern("yyyyMMdd-HHmmss").withZone(ZoneId.systemDefault());
    private static final long MAX_RESTORE_BYTES = 8L * 1024 * 1024 * 1024;
    private static final int MAX_ENTRIES = 100_000;
    private static final String JOURNAL_FILE = "restore-journal.json";
    private static final Set<String> RESERVED_NON_WORLD_DIRS = Set.of(
            "plugins", "mods", "config", "logs", "libraries", "versions", "crash-reports", "cache", "local", "defaultconfigs");

    record Limits(int maxEntries, long maxBytes) {
        static final Limits DEFAULT = new Limits(MAX_ENTRIES, MAX_RESTORE_BYTES);
    }

    @FunctionalInterface
    interface DirectoryMover {
        void move(Path source, Path target) throws IOException;
    }

    static final DirectoryMover DEFAULT_MOVER = (src, dst) ->
            Files.move(src, dst, StandardCopyOption.ATOMIC_MOVE);

    record BackupEntry(
            String file,
            String createdAt,
            String worldName,
            long sizeBytes,
            String note,
            List<String> worldDirs
    ) {
        BackupEntry {
            worldDirs = worldDirs == null ? List.of() : List.copyOf(worldDirs);
        }
    }

    private record RestoreJournal(
            String state,
            String backupFile,
            String stageDir,
            String holdDir,
            List<String> managedDirs,
            List<String> restoreDirs,
            List<String> originalExistingDirs,
            String createdAt
    ) {}

    private record RestoreScope(
            String baseWorld,
            List<String> restoreDirs,
            List<String> managedDirs
    ) {}

    private static final ConcurrentHashMap<Path, AtomicInteger> RESTORE_IN_FLIGHT = new ConcurrentHashMap<>();

    private Backups() {}

    static AutoCloseable acquireRestoreProtection(Data data, UUID id, String filename) throws IOException {
        data.require(id);
        validateBackupName(filename);
        Path target = data.instance(id).resolve("backups").resolve(filename).toAbsolutePath().normalize();
        if (!Files.isRegularFile(target, LinkOption.NOFOLLOW_LINKS)) {
            throw new IOException("找不到指定的备份文件：" + filename);
        }
        RESTORE_IN_FLIGHT.computeIfAbsent(target, k -> new AtomicInteger(0)).incrementAndGet();
        return () -> RESTORE_IN_FLIGHT.computeIfPresent(target, (k, count) ->
                count.decrementAndGet() <= 0 ? null : count);
    }

    static boolean isRestoreProtected(Path backupFile) {
        return RESTORE_IN_FLIGHT.containsKey(backupFile.toAbsolutePath().normalize());
    }

    static boolean hasPendingRestore(Path instanceDir) {
        return Files.exists(instanceDir.resolve(JOURNAL_FILE), LinkOption.NOFOLLOW_LINKS);
    }

    static void assertNoPendingRestore(Path instanceDir) throws IOException {
        if (hasPendingRestore(instanceDir)) {
            throw new IOException("实例存在未完成的世界恢复事务，请先恢复或回退完成再启动服务器");
        }
    }

    static void reconcileAllPendingRestores(Data data) {
        try {
            for (var inst : data.list()) {
                try {
                    reconcilePendingRestore(data, inst.id());
                } catch (IOException | RuntimeException ignored) {
                    // Preserve restore journal if locked or unreadable so start remains blocked.
                }
            }
        } catch (IOException ignored) {
        }
    }

    static void reconcilePendingRestore(Data data, UUID id) throws IOException {
        data.require(id);
        Path dir = data.instance(id);
        if (!hasPendingRestore(dir)) return;
        try (var channel = FileChannel.open(dir.resolve("supervisor.lock"), StandardOpenOption.CREATE,
                StandardOpenOption.WRITE, LinkOption.NOFOLLOW_LINKS); var lock = channel.tryLock()) {
            if (lock == null || Files.exists(dir.resolve("active.json"), LinkOption.NOFOLLOW_LINKS)) {
                throw new IOException("实例正在运行，无法清理未完成的恢复事务");
            }
            reconcilePendingRestoreLocked(data, id, dir);
        }
    }

    private static void reconcilePendingRestoreLocked(Data data, UUID id, Path dir) throws IOException {
        Path journalFile = dir.resolve(JOURNAL_FILE);
        if (!Files.exists(journalFile, LinkOption.NOFOLLOW_LINKS)) return;
        RestoreJournal journal = Data.read(journalFile, RestoreJournal.class);
        Path server = dir.resolve("server");
        Path stage = journal.stageDir() == null ? null : dir.resolve(journal.stageDir());
        Path hold = journal.holdDir() == null ? null : dir.resolve(journal.holdDir());

        if ("COMMITTED".equals(journal.state())) {
            Files.deleteIfExists(journalFile);
            if (hold != null) discardDirQuietly(hold);
            if (stage != null) discardDirQuietly(stage);
            pruneOld(data, id);
            return;
        }

        // Default ("SWAPPING"): roll back atomically to original complete dimensions from holdDir.
        if (hold != null && Files.isDirectory(hold, LinkOption.NOFOLLOW_LINKS)) {
            rollbackFromHold(server, hold, journal.managedDirs(), journal.originalExistingDirs(), DEFAULT_MOVER);
        }
        Files.deleteIfExists(journalFile);
        if (hold != null) discardDirQuietly(hold);
        if (stage != null) discardDirQuietly(stage);
    }

    static List<BackupEntry> list(Data data, UUID id) throws IOException {
        data.require(id);
        Path dir = data.instance(id).resolve("backups");
        if (!Files.isDirectory(dir, LinkOption.NOFOLLOW_LINKS)) return List.of();
        var entries = new ArrayList<BackupEntry>();
        try (var stream = Files.list(dir)) {
            for (Path file : stream.toList()) {
                String name = file.getFileName().toString();
                if (!name.endsWith(".zip") || !Files.isRegularFile(file, LinkOption.NOFOLLOW_LINKS)) continue;
                Path metaFile = dir.resolve(name + ".json");
                if (Files.isRegularFile(metaFile, LinkOption.NOFOLLOW_LINKS)) {
                    try {
                        entries.add(Data.read(metaFile, BackupEntry.class));
                        continue;
                    } catch (IOException ignored) {
                        // Fall back to filesystem attributes.
                    }
                }
                entries.add(new BackupEntry(name,
                        Files.getLastModifiedTime(file, LinkOption.NOFOLLOW_LINKS).toInstant().toString(),
                        "world", Files.size(file), "", List.of()));
            }
        }
        entries.sort(Comparator.comparing(BackupEntry::createdAt).reversed());
        return List.copyOf(entries);
    }

    static BackupEntry create(Data data, UUID id, String note, TaskManager.Reporter reporter) throws IOException {
        return create(data, id, note, reporter, Limits.DEFAULT);
    }

    static BackupEntry create(Data data, UUID id, String note, TaskManager.Reporter reporter, Limits limits) throws IOException {
        data.require(id);
        Path dir = data.instance(id);
        try (var channel = FileChannel.open(dir.resolve("supervisor.lock"), StandardOpenOption.CREATE,
                StandardOpenOption.WRITE, LinkOption.NOFOLLOW_LINKS); var lock = channel.tryLock()) {
            if (lock == null || Files.exists(dir.resolve("active.json"), LinkOption.NOFOLLOW_LINKS)) {
                throw new IOException("请先停止服务器后再创建世界备份，以确保存档一致性");
            }
            assertNoPendingRestore(dir);
            return createLocked(data, id, note, reporter, limits, true);
        }
    }

    private static BackupEntry createLocked(Data data, UUID id, String note, TaskManager.Reporter reporter,
                                            Limits limits, boolean runPrune) throws IOException {
        Path dir = data.instance(id);
        Path server = dir.resolve("server");
        String worldName = readWorldName(server);
        var worldDirs = new ArrayList<Path>();
        var worldDirNames = new ArrayList<String>();
        for (String candidate : List.of(worldName, worldName + "_nether", worldName + "_the_end")) {
            Path p = server.resolve(candidate);
            if (Files.isDirectory(p, LinkOption.NOFOLLOW_LINKS)) {
                worldDirs.add(p);
                worldDirNames.add(candidate);
            }
        }
        if (worldDirs.isEmpty()) throw new IOException("尚未生成世界存档目录：" + worldName);
        Path backupsDir = dir.resolve("backups");
        Data.privateDirectory(backupsDir);
        String cleanNote = note == null ? "" : note.trim();
        if (cleanNote.length() > 120) cleanNote = cleanNote.substring(0, 120);
        String stamp = STAMP.format(Instant.now());
        String filename = "backup-" + stamp + "-" + UUID.randomUUID().toString().substring(0, 6) + ".zip";
        Path target = backupsDir.resolve(filename);
        Path tmp = Files.createTempFile(backupsDir, ".backup-", ".tmp");
        try {
            if (reporter != null) reporter.update(0.1, "正在扫描世界存档文件…");
            var files = new ArrayList<Path>();
            long plannedBytes = 0L;
            for (Path worldDir : worldDirs) {
                try (var walk = Files.walk(worldDir)) {
                    for (Path p : (Iterable<Path>) walk::iterator) {
                        if (Files.isRegularFile(p, LinkOption.NOFOLLOW_LINKS)
                                && !p.getFileName().toString().equals("session.lock")) {
                            files.add(p);
                            if (files.size() > limits.maxEntries()) {
                                throw new IOException("世界文件条目数超出备份安全限制 (" + limits.maxEntries() + ")");
                            }
                            plannedBytes += Files.size(p);
                            if (plannedBytes > limits.maxBytes()) {
                                throw new IOException("世界存档总体积超出备份安全限制 (" + limits.maxBytes() + " 字节)");
                            }
                        }
                    }
                }
            }
            long writtenBytes = 0L;
            try (var zos = new ZipOutputStream(Files.newOutputStream(tmp))) {
                byte[] buffer = new byte[64 * 1024];
                int done = 0;
                for (Path file : files) {
                    String entryName = server.relativize(file).toString().replace('\\', '/');
                    zos.putNextEntry(new ZipEntry(entryName));
                    try (var in = Files.newInputStream(file, LinkOption.NOFOLLOW_LINKS)) {
                        for (int n; (n = in.read(buffer)) != -1;) {
                            writtenBytes += n;
                            if (writtenBytes > limits.maxBytes()) {
                                throw new IOException("世界存档总体积超出备份安全限制 (" + limits.maxBytes() + " 字节)");
                            }
                            zos.write(buffer, 0, n);
                        }
                    }
                    zos.closeEntry();
                    done++;
                    if (reporter != null && (done == files.size() || done % 25 == 0)) {
                        reporter.update(0.15 + 0.80 * ((double) done / Math.max(1, files.size())),
                                "正在打包存档 (" + done + "/" + files.size() + ")…");
                    }
                }
            }
            Files.move(tmp, target, StandardCopyOption.ATOMIC_MOVE, StandardCopyOption.REPLACE_EXISTING);
            var entry = new BackupEntry(filename, Instant.now().toString(), worldName, Files.size(target), cleanNote, worldDirNames);
            Data.write(backupsDir.resolve(filename + ".json"), entry);
            if (runPrune) {
                pruneOld(data, id);
            }
            if (reporter != null) reporter.update(1.0, "备份完成");
            return entry;
        } finally {
            Files.deleteIfExists(tmp);
        }
    }

    static String restore(Data data, UUID id, String filename, TaskManager.Reporter reporter) throws IOException {
        return restore(data, id, filename, reporter, Limits.DEFAULT, DEFAULT_MOVER);
    }

    static String restoreWithProtectionHeld(Data data, UUID id, String filename, TaskManager.Reporter reporter) throws IOException {
        return restoreLockedInternal(data, id, filename, reporter, Limits.DEFAULT, DEFAULT_MOVER);
    }

    static String restore(Data data, UUID id, String filename, TaskManager.Reporter reporter,
                          Limits limits, DirectoryMover mover) throws IOException {
        try (var guard = acquireRestoreProtection(data, id, filename)) {
            return restoreLockedInternal(data, id, filename, reporter, limits, mover);
        } catch (IOException | RuntimeException | Error e) {
            throw e;
        } catch (Exception e) {
            throw new IOException(e.getMessage(), e);
        }
    }

    private static String restoreLockedInternal(Data data, UUID id, String filename, TaskManager.Reporter reporter,
                                                Limits limits, DirectoryMover mover) throws IOException {
        data.require(id);
        validateBackupName(filename);
        Path dir = data.instance(id);
        try (var channel = FileChannel.open(dir.resolve("supervisor.lock"), StandardOpenOption.CREATE,
                StandardOpenOption.WRITE, LinkOption.NOFOLLOW_LINKS); var lock = channel.tryLock()) {
            if (lock == null || Files.exists(dir.resolve("active.json"), LinkOption.NOFOLLOW_LINKS)) {
                throw new IOException("请先停止服务器后再恢复备份");
            }
            reconcilePendingRestoreLocked(data, id, dir);

            Path backupsDir = dir.resolve("backups");
            Path backupFile = backupsDir.resolve(filename);
            if (!Files.isRegularFile(backupFile, LinkOption.NOFOLLOW_LINKS)) {
                throw new IOException("找不到指定的备份文件：" + filename);
            }

            if (reporter != null) reporter.update(0.15, "正在校验并解压目标备份…");
            Path stage = Files.createTempDirectory(dir, ".restore-stage-");
            boolean keepStageForCrashRecovery = false;
            try {
                Set<String> topDirs = extractSafely(backupFile, stage, limits);
                if (topDirs.isEmpty()) throw new IOException("备份包无效或不含有效世界目录");

                Path server = dir.resolve("server");
                BackupEntry meta = readMetadataOrNull(backupsDir.resolve(filename + ".json"));
                RestoreScope scope = resolveRestoreScope(server, meta, topDirs);

                List<String> existingManaged = new ArrayList<>();
                for (String managed : scope.managedDirs()) {
                    if (Files.exists(server.resolve(managed), LinkOption.NOFOLLOW_LINKS)) {
                        existingManaged.add(managed);
                    }
                }

                // Create pre-restore snapshot AFTER target backup is validated & extracted, and defer pruning until commit.
                if (!existingManaged.isEmpty()) {
                    if (reporter != null) reporter.update(0.55, "正在为当前世界创建恢复前保护快照…");
                    createLocked(data, id, "恢复前自动快照", null, limits, false);
                }

                if (reporter != null) reporter.update(0.80, "正在事务性替换世界目录…");
                Path hold = Files.createTempDirectory(dir, ".restore-hold-");
                Path journalFile = dir.resolve(JOURNAL_FILE);
                var journal = new RestoreJournal(
                        "SWAPPING",
                        filename,
                        stage.getFileName().toString(),
                        hold.getFileName().toString(),
                        scope.managedDirs(),
                        scope.restoreDirs(),
                        existingManaged,
                        Instant.now().toString()
                );
                Data.write(journalFile, journal);

                boolean committed = false;
                try {
                    for (String d : existingManaged) {
                        Path src = server.resolve(d);
                        if (Files.exists(src, LinkOption.NOFOLLOW_LINKS)) {
                            mover.move(src, hold.resolve(d));
                        }
                    }
                    for (String d : scope.restoreDirs()) {
                        mover.move(stage.resolve(d), server.resolve(d));
                    }
                    Data.write(journalFile, new RestoreJournal(
                            "COMMITTED",
                            filename,
                            stage.getFileName().toString(),
                            hold.getFileName().toString(),
                            scope.managedDirs(),
                            scope.restoreDirs(),
                            existingManaged,
                            journal.createdAt()
                    ));
                    committed = true;
                } catch (IOException | RuntimeException e) {
                    rollbackFromHold(server, hold, scope.managedDirs(), existingManaged, DEFAULT_MOVER);
                    Files.deleteIfExists(journalFile);
                    discardDirQuietly(hold);
                    throw e;
                } catch (Error crash) {
                    // Simulate abrupt termination: keep journal, hold, and stage on disk for startup reconciliation.
                    keepStageForCrashRecovery = true;
                    throw crash;
                }

                if (committed) {
                    Files.deleteIfExists(journalFile);
                    discardDirQuietly(hold);
                    discardDirQuietly(stage);
                    pruneOld(data, id);
                }
                if (reporter != null) reporter.update(1.0, "世界存档已恢复");
                return "已从 " + filename + " 恢复存档（旧世界已自动备份快照）";
            } finally {
                if (!keepStageForCrashRecovery && Files.exists(stage, LinkOption.NOFOLLOW_LINKS)) {
                    discardDirQuietly(stage);
                }
            }
        }
    }

    static String delete(Data data, UUID id, String filename) throws IOException {
        data.require(id);
        validateBackupName(filename);
        Path dir = data.instance(id);
        Path backupsDir = dir.resolve("backups");
        Path target = backupsDir.resolve(filename);
        if (isRestoreProtected(target)) {
            throw new IOException("备份 " + filename + " 正在排队或恢复使用中，无法删除");
        }
        Path journalFile = dir.resolve(JOURNAL_FILE);
        if (Files.isRegularFile(journalFile, LinkOption.NOFOLLOW_LINKS)) {
            try {
                RestoreJournal journal = Data.read(journalFile, RestoreJournal.class);
                if (filename.equals(journal.backupFile())) {
                    throw new IOException("备份 " + filename + " 正在恢复事务使用中，无法删除");
                }
            } catch (IOException e) {
                if (e.getMessage() != null && e.getMessage().contains("使用中")) throw e;
            }
        }
        Files.deleteIfExists(target);
        Files.deleteIfExists(backupsDir.resolve(filename + ".json"));
        return "已删除备份 " + filename;
    }

    private static BackupEntry readMetadataOrNull(Path metaFile) {
        if (!Files.isRegularFile(metaFile, LinkOption.NOFOLLOW_LINKS)) return null;
        try {
            return Data.read(metaFile, BackupEntry.class);
        } catch (IOException ignored) {
            return null;
        }
    }

    private static RestoreScope resolveRestoreScope(Path server, BackupEntry meta, Set<String> topDirs) throws IOException {
        String configuredWorld = readWorldName(server);
        if (meta != null && meta.worldDirs() != null && !meta.worldDirs().isEmpty()) {
            var recorded = new LinkedHashSet<>(meta.worldDirs());
            if (!topDirs.equals(recorded)) {
                throw new IOException("备份归档目录与清单记录不一致，已拒绝恢复");
            }
            String base = (meta.worldName() != null && !meta.worldName().isBlank())
                    ? meta.worldName()
                    : inferSingleBaseWorld(recorded);
            if (base == null) {
                throw new IOException("无法识别备份清单中的主世界名称");
            }
            var managed = new LinkedHashSet<>(List.of(base, base + "_nether", base + "_the_end"));
            managed.addAll(recorded);
            return new RestoreScope(base, List.copyOf(topDirs), List.copyOf(managed));
        }

        // Legacy backup without explicit worldDirs metadata: derive strictly from archive entries & level-name.
        for (String d : topDirs) {
            if (RESERVED_NON_WORLD_DIRS.contains(d.toLowerCase(Locale.ROOT))) {
                throw new IOException("旧版备份包含非世界目录「" + d + "」，恢复范围不明确，已中止操作");
            }
        }
        String base = inferSingleBaseWorld(topDirs);
        if (base == null) {
            throw new IOException("旧版备份包含多个不相关的根目录 " + topDirs + "，世界维度范围不明确，已中止恢复");
        }
        if (meta != null && meta.worldName() != null && !meta.worldName().isBlank() && !meta.worldName().equals(base)) {
            throw new IOException("旧版备份目录 [" + base + "] 与元信息世界名 [" + meta.worldName() + "] 不一致");
        }
        if (meta == null && !base.equals(configuredWorld)) {
            throw new IOException("旧版无清单备份目录 [" + base + "] 与当前配置世界名 [" + configuredWorld + "] 不一致，范围不明确，已中止恢复");
        }
        var managed = List.of(base, base + "_nether", base + "_the_end");
        return new RestoreScope(base, List.copyOf(topDirs), managed);
    }

    private static String inferSingleBaseWorld(Set<String> dirs) {
        var bases = new LinkedHashSet<String>();
        for (String d : dirs) {
            if (d.endsWith("_nether") && d.length() > "_nether".length()) {
                bases.add(d.substring(0, d.length() - "_nether".length()));
            } else if (d.endsWith("_the_end") && d.length() > "_the_end".length()) {
                bases.add(d.substring(0, d.length() - "_the_end".length()));
            } else {
                bases.add(d);
            }
        }
        return bases.size() == 1 ? bases.iterator().next() : null;
    }

    private static void rollbackFromHold(Path server, Path hold, List<String> managedDirs,
                                         List<String> originalExistingDirs, DirectoryMover mover) throws IOException {
        var origSet = new HashSet<>(originalExistingDirs == null ? List.of() : originalExistingDirs);
        var scope = new LinkedHashSet<>(managedDirs == null ? List.of() : managedDirs);
        scope.addAll(origSet);
        for (String d : scope) {
            Path held = hold.resolve(d);
            Path dest = server.resolve(d);
            if (Files.exists(held, LinkOption.NOFOLLOW_LINKS)) {
                if (Files.exists(dest, LinkOption.NOFOLLOW_LINKS)) {
                    Data.discardStage(dest);
                }
                mover.move(held, dest);
            } else if (!origSet.contains(d) && Files.exists(dest, LinkOption.NOFOLLOW_LINKS)) {
                Data.discardStage(dest);
            }
        }
    }

    private static Set<String> extractSafely(Path zipPath, Path stage, Limits limits) throws IOException {
        // Validate ZIP central directory first so truncated/corrupt archives fail immediately.
        try (var zf = new ZipFile(zipPath.toFile())) {
            if (zf.size() == 0) throw new IOException("备份归档为空或不含世界目录");
        }
        var topDirs = new LinkedHashSet<String>();
        int count = 0;
        long bytes = 0;
        try (var zis = new ZipInputStream(Files.newInputStream(zipPath, LinkOption.NOFOLLOW_LINKS))) {
            byte[] buf = new byte[64 * 1024];
            for (ZipEntry entry; (entry = zis.getNextEntry()) != null;) {
                if (!entry.isDirectory() && ++count > limits.maxEntries()) {
                    throw new IOException("备份条目数超出安全限制 (" + limits.maxEntries() + ")");
                }
                String name = entry.getName();
                if (name.isEmpty() || name.startsWith("/") || name.contains("\\") || name.contains(":"))
                    throw new IOException("备份包含非法路径：" + name);
                String[] parts = name.split("/");
                for (String p : parts) {
                    if (p.equals(".") || p.equals("..") || p.endsWith(".") || p.endsWith(" "))
                        throw new IOException("备份包含非法路径段：" + name);
                }
                if (parts.length < 2) throw new IOException("备份根条目必须是世界子目录：" + name);
                topDirs.add(parts[0]);
                Path target = stage;
                for (String p : parts) target = target.resolve(p);
                if (!target.normalize().startsWith(stage)) throw new IOException("备份路径越界");
                if (entry.isDirectory()) {
                    Files.createDirectories(target);
                } else {
                    Files.createDirectories(target.getParent());
                    try (var out = Files.newOutputStream(target, StandardOpenOption.CREATE_NEW)) {
                        for (int n; (n = zis.read(buf)) != -1;) {
                            bytes += n;
                            if (bytes > limits.maxBytes()) {
                                throw new IOException("备份解压体积超出限制 (" + limits.maxBytes() + " 字节)");
                            }
                            out.write(buf, 0, n);
                        }
                    }
                }
            }
        }
        return topDirs;
    }

    private static void pruneOld(Data data, UUID id) throws IOException {
        int retention = InstanceConfig.readOps(data.instance(id)).backupRetention();
        if (retention <= 0) return;
        var all = list(data, id);
        if (all.size() <= retention) return;
        Path backupsDir = data.instance(id).resolve("backups");
        int kept = 0;
        for (BackupEntry entry : all) {
            Path file = backupsDir.resolve(entry.file());
            if (isRestoreProtected(file)) {
                continue;
            }
            if (kept < retention) {
                kept++;
                continue;
            }
            Files.deleteIfExists(file);
            Files.deleteIfExists(backupsDir.resolve(entry.file() + ".json"));
        }
    }

    private static void discardDirQuietly(Path dir) {
        try {
            if (Files.exists(dir, LinkOption.NOFOLLOW_LINKS)) {
                Data.discardStage(dir);
            }
        } catch (IOException ignored) {
        }
    }

    private static String readWorldName(Path server) throws IOException {
        Path propsFile = server.resolve("server.properties");
        var props = new Properties();
        if (Files.isRegularFile(propsFile, LinkOption.NOFOLLOW_LINKS)) {
            try (var in = Files.newInputStream(propsFile, LinkOption.NOFOLLOW_LINKS)) { props.load(in); }
        }
        String level = props.getProperty("level-name", "world").trim();
        if (level.isEmpty() || level.equals(".") || level.equals("..") || level.contains("/")
                || level.contains("\\") || level.contains(":")) {
            throw new IOException("Invalid level-name in server.properties");
        }
        return level;
    }

    private static void validateBackupName(String filename) throws IOException {
        if (filename == null || !filename.matches("[A-Za-z0-9._-]+\\.zip") || filename.startsWith(".")) {
            throw new IOException("非法备份文件名");
        }
    }
}
