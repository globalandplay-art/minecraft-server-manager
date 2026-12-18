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
    private static final double DEFAULT_MAX_COMPRESSION_RATIO = 2048.0;
    private static final long COMPRESSION_RATIO_MIN_BYTES = 1024L * 1024L;
    private static final int MAX_ARCHIVE_DEPTH = 32;
    private static final int MAX_ARCHIVE_PATH_LEN = 260;
    private static final long MIN_FREE_SPACE_BUFFER_BYTES = 64L * 1024L;
    private static final String JOURNAL_FILE = "restore-journal.json";
    private static final String TRUSTED_WORLDS_FILE = "trusted-worlds.json";
    private static final Set<String> RESERVED_NON_WORLD_DIRS = Set.of(
            "plugins", "mods", "config", "logs", "libraries", "versions", "crash-reports",
            "cache", "local", "defaultconfigs", "backups", "credentials", "runtime", "bundler",
            "bin", "jre", "jdk", "datapacks", "server");
    private static final Set<String> WINDOWS_RESERVED_DEVICES = Set.of(
            "CON", "PRN", "AUX", "NUL",
            "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
            "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9");

    record Limits(int maxEntries, long maxBytes, double maxCompressionRatio) {
        static final Limits DEFAULT = new Limits(MAX_ENTRIES, MAX_RESTORE_BYTES, DEFAULT_MAX_COMPRESSION_RATIO);

        Limits(int maxEntries, long maxBytes) {
            this(maxEntries, maxBytes, DEFAULT_MAX_COMPRESSION_RATIO);
        }
    }

    @FunctionalInterface
    interface DirectoryMover {
        void move(Path source, Path target) throws IOException;
    }

    @FunctionalInterface
    interface SnapshotVerifier {
        void verify(Path snapshotZip, List<String> expectedDirs) throws IOException;
    }

    static final DirectoryMover DEFAULT_MOVER = (src, dst) -> {
        try {
            Files.move(src, dst, StandardCopyOption.ATOMIC_MOVE);
        } catch (AtomicMoveNotSupportedException e) {
            Files.move(src, dst);
        }
    };

    static final SnapshotVerifier DEFAULT_VERIFIER = (zip, expectedDirs) -> {};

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

    record RestorePlan(
            String baseWorld,
            List<String> dirsToReplace,
            List<String> dirsToMoveAway,
            List<String> dirsToCreate,
            List<String> existingManaged
    ) {}

    record RestorePreview(
            String file,
            String configuredWorld,
            String targetWorld,
            List<String> affectedDirs,
            List<String> dirsToReplace,
            List<String> dirsToMoveAway,
            List<String> dirsToCreate,
            boolean resolvable,
            String reason,
            String fingerprint
    ) {}

    private record TrustedWorlds(Set<String> worlds) {
        TrustedWorlds {
            var clean = new LinkedHashSet<String>();
            if (worlds != null) {
                for (String w : worlds) {
                    if (w != null && !w.isBlank()) clean.add(w);
                }
            }
            worlds = Set.copyOf(clean);
        }
    }

    private record MetaReadResult(BackupEntry entry, boolean exists, boolean corrupt, String error) {}

    private record ResolvedRestore(
            RestoreScope scope,
            RestorePlan plan,
            String configuredWorld,
            List<String> affectedDirs,
            String fingerprint
    ) {}

    private static final class ArchiveSlot {
        int activeRestores;
        boolean deletePending;
        int pins;
    }

    private static final ConcurrentHashMap<Path, ArchiveSlot> ARCHIVE_SLOTS = new ConcurrentHashMap<>();
    static volatile Runnable onDeleteAfterUnprotectedCheckHook;
    static volatile Runnable onAcquireBeforeLockHook;
    static volatile Runnable onAcquireAfterRegisterHook;
    static volatile Runnable onReleaseAfterDecrementHook;

    private Backups() {}

    private static ArchiveSlot pinSlot(Path target) {
        return ARCHIVE_SLOTS.compute(target, (k, existing) -> {
            ArchiveSlot s = existing != null ? existing : new ArchiveSlot();
            // Pins are map-owned. Waiting for the slot here blocks colliding keys.
            s.pins++;
            return s;
        });
    }

    private static void unpinSlot(Path target, ArchiveSlot slot) {
        ARCHIVE_SLOTS.computeIfPresent(target, (k, s) -> {
            if (s != slot || s.pins <= 0) throw new IllegalStateException("Archive pin mismatch");
            // All mutations finish before their respective per-key unpins.
            return (--s.pins == 0 && s.activeRestores == 0 && !s.deletePending) ? null : s;
        });
    }

    static AutoCloseable acquireRestoreProtection(Data data, UUID id, String filename) throws IOException {
        data.require(id);
        validateBackupName(filename);
        Path target = data.instance(id).resolve("backups").resolve(filename).toAbsolutePath().normalize();
        if (onAcquireBeforeLockHook != null) onAcquireBeforeLockHook.run();
        ArchiveSlot slot = pinSlot(target);
        try {
            synchronized (slot) {
                if (slot.deletePending || !Files.isRegularFile(target, LinkOption.NOFOLLOW_LINKS)) {
                    throw new IOException("找不到指定的备份文件：" + filename);
                }
                slot.activeRestores++;
                if (onAcquireAfterRegisterHook != null) onAcquireAfterRegisterHook.run();
            }
        } finally {
            unpinSlot(target, slot);
        }
        var released = new java.util.concurrent.atomic.AtomicBoolean(false);
        return () -> {
            if (released.compareAndSet(false, true)) {
                ArchiveSlot releasePin = pinSlot(target);
                try {
                    synchronized (slot) {
                        slot.activeRestores = Math.max(0, slot.activeRestores - 1);
                    }
                    if (onReleaseAfterDecrementHook != null) {
                        onReleaseAfterDecrementHook.run();
                    }
                } finally {
                    unpinSlot(target, releasePin);
                }
            }
        };
    }

    static boolean isRestoreProtected(Path backupFile) {
        Path target = backupFile.toAbsolutePath().normalize();
        ArchiveSlot slot = ARCHIVE_SLOTS.get(target);
        if (slot == null) return false;
        synchronized (slot) {
            return slot.activeRestores > 0;
        }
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
                StandardOpenOption.WRITE, LinkOption.NOFOLLOW_LINKS)) {
            java.nio.channels.FileLock lock;
            try {
                lock = channel.tryLock();
            } catch (java.nio.channels.OverlappingFileLockException e) {
                throw new IOException("实例正在运行或执行其他维护任务，无法清理未完成的恢复事务", e);
            }
            try (lock) {
                if (lock == null || Files.exists(dir.resolve("active.json"), LinkOption.NOFOLLOW_LINKS)) {
                    throw new IOException("实例正在运行，无法清理未完成的恢复事务");
                }
                reconcilePendingRestoreLocked(data, id, dir);
            }
        }
    }

    private static void reconcilePendingRestoreLocked(Data data, UUID id, Path dir) throws IOException {
        Path journalFile = dir.resolve(JOURNAL_FILE);
        if (!Files.exists(journalFile, LinkOption.NOFOLLOW_LINKS)) return;
        Data.assertNotLinkOrReparsePoint(journalFile, JOURNAL_FILE);
        RestoreJournal journal = Data.read(journalFile, RestoreJournal.class);
        Path server = dir.resolve("server");
        Data.assertNotLinkOrReparsePoint(server, "server");
        Path stage = resolveJournalTempDir(dir, journal.stageDir(), ".restore-stage-");
        Path hold = resolveJournalTempDir(dir, journal.holdDir(), ".restore-hold-");

        if ("COMMITTED".equals(journal.state())) {
            Files.deleteIfExists(journalFile);
            if (hold != null) discardDirQuietly(hold);
            if (stage != null) discardDirQuietly(stage);
            pruneOld(data, id);
            return;
        }

        // Default ("SWAPPING"): validate complete journal & roll back atomically to original dimensions from holdDir.
        validateRestoreJournal(dir, server, journal);
        if (hold != null && Files.isDirectory(hold, LinkOption.NOFOLLOW_LINKS)) {
            rollbackFromHold(server, hold, journal.managedDirs(), journal.originalExistingDirs(), DEFAULT_MOVER);
        }
        Files.deleteIfExists(journalFile);
        if (hold != null) discardDirQuietly(hold);
        if (stage != null) discardDirQuietly(stage);
    }

    private static void validateRestoreJournal(Path instanceDir, Path server, RestoreJournal journal) throws IOException {
        if (journal == null || journal.state() == null || !Set.of("SWAPPING", "COMMITTED").contains(journal.state())) {
            throw new IOException("恢复事务日志状态无效，已拒绝回滚");
        }
        validateBackupName(journal.backupFile());
        if (journal.managedDirs() == null || journal.managedDirs().isEmpty()) {
            throw new IOException("恢复事务日志缺少受管目录清单，已拒绝回滚");
        }
        var managedUnique = new LinkedHashSet<String>();
        var managedFolded = new HashSet<String>();
        for (String d : journal.managedDirs()) {
            validateWorldDirName(d, "恢复事务日志");
            if (!managedFolded.add(d.toLowerCase(Locale.ROOT))) {
                throw new IOException("恢复事务日志存在重复或大小写冲突目录：" + d);
            }
            managedUnique.add(d);
        }
        String base = inferSingleBaseWorld(managedUnique);
        if (base == null) {
            throw new IOException("恢复事务日志包含多个不相关的世界目录，已拒绝回滚");
        }
        validateWorldDirName(base, "恢复事务日志世界名称");
        var allowed = Set.of(base, base + "_nether", base + "_the_end");
        for (String d : managedUnique) {
            if (!allowed.contains(d)) {
                throw new IOException("恢复事务日志目录超出世界维度范围：" + d);
            }
        }
        if (journal.restoreDirs() != null) {
            for (String d : journal.restoreDirs()) {
                validateWorldDirName(d, "恢复事务日志恢复目录");
                if (!allowed.contains(d)) {
                    throw new IOException("恢复事务日志恢复目录超出世界范围：" + d);
                }
            }
        }
        if (journal.originalExistingDirs() != null) {
            for (String d : journal.originalExistingDirs()) {
                validateWorldDirName(d, "恢复事务日志原目录");
                if (!allowed.contains(d)) {
                    throw new IOException("恢复事务日志原目录超出世界范围：" + d);
                }
            }
        }
        String configuredWorld = readWorldName(server);
        Set<String> authorized = loadAuthorizedWorlds(instanceDir, server, configuredWorld);
        if (!base.equals(configuredWorld) && !authorized.contains(base)) {
            throw new IOException("恢复事务日志中的世界「" + base + "」未通过可信授权，已拒绝回滚");
        }
    }

    static Set<String> readTrustedWorlds(Data data, UUID id) throws IOException {
        data.require(id);
        Path dir = data.instance(id);
        Path server = dir.resolve("server");
        String configuredWorld = currentWorldName(data, id);
        return loadAuthorizedWorlds(dir, server, configuredWorld);
    }

    static void registerTrustedWorld(Data data, UUID id, String worldName) throws IOException {
        data.require(id);
        Path dir = data.instance(id);
        registerTrustedWorld(dir, dir.resolve("server"), worldName);
    }

    static void registerTrustedWorld(Path instanceDir, Path server, String worldName) throws IOException {
        validateWorldDirName(worldName, "可信世界名称");
        Path trustedFile = instanceDir.resolve(TRUSTED_WORLDS_FILE);
        Data.assertNotLinkOrReparsePoint(trustedFile, TRUSTED_WORLDS_FILE);
        var set = new LinkedHashSet<>(loadOrMigrateTrustedWorlds(instanceDir, server));
        if (set.add(worldName)) {
            Data.write(trustedFile, new TrustedWorlds(set));
        }
    }

    private static Set<String> loadAuthorizedWorlds(Path instanceDir, Path server, String configuredWorld) throws IOException {
        var set = new LinkedHashSet<String>();
        set.add(configuredWorld);
        if (instanceDir != null) {
            set.addAll(loadOrMigrateTrustedWorlds(instanceDir, server));
        }
        return Set.copyOf(set);
    }

    private static Set<String> loadOrMigrateTrustedWorlds(Path instanceDir, Path server) throws IOException {
        Path trustedFile = instanceDir.resolve(TRUSTED_WORLDS_FILE);
        Data.assertNotLinkOrReparsePoint(trustedFile, TRUSTED_WORLDS_FILE);
        if (Files.exists(trustedFile, LinkOption.NOFOLLOW_LINKS)) {
            TrustedWorlds tw = Data.read(trustedFile, TrustedWorlds.class);
            var valid = new LinkedHashSet<String>();
            if (tw != null && tw.worlds() != null) {
                for (String w : tw.worlds()) {
                    validateWorldDirName(w, "可信世界登记表");
                    valid.add(w);
                }
            }
            return valid;
        }
        // Safe one-time migration for legacy instances: authorize configured level-name + verified existing MC world dirs on disk.
        var migrated = new LinkedHashSet<String>();
        String configured = readWorldName(server);
        migrated.add(configured);
        if (Files.isDirectory(server, LinkOption.NOFOLLOW_LINKS) && !Data.isLinkOrReparsePoint(server)) {
            try (var stream = Files.list(server)) {
                for (Path child : stream.toList()) {
                    if (Data.isLinkOrReparsePoint(child) || !Files.isDirectory(child, LinkOption.NOFOLLOW_LINKS)) continue;
                    String name = child.getFileName().toString();
                    String base = name;
                    if (name.endsWith("_nether") && name.length() > "_nether".length()) {
                        base = name.substring(0, name.length() - "_nether".length());
                    } else if (name.endsWith("_the_end") && name.length() > "_the_end".length()) {
                        base = name.substring(0, name.length() - "_the_end".length());
                    }
                    if (!looksLikeVerifiedMinecraftWorldDir(child)) continue;
                    try {
                        validateWorldDirName(base, "历史世界迁移");
                        migrated.add(base);
                    } catch (IOException ignored) {
                    }
                }
            }
        }
        Data.write(trustedFile, new TrustedWorlds(migrated));
        return migrated;
    }

    private static boolean looksLikeVerifiedMinecraftWorldDir(Path dir) {
        for (String marker : List.of("level.dat", "level.dat_old", "region", "DIM-1", "DIM1", "data", "entities", "poi", "playerdata")) {
            if (Files.exists(dir.resolve(marker), LinkOption.NOFOLLOW_LINKS)) {
                return true;
            }
        }
        return false;
    }

    private static Path resolveJournalTempDir(Path instanceDir, String name, String requiredPrefix) throws IOException {
        if (name == null || name.isBlank()) return null;
        if (!name.startsWith(requiredPrefix) || name.contains("/") || name.contains("\\") || name.contains("..")) {
            throw new IOException("恢复事务日志中的临时目录非法：" + name);
        }
        Path resolved = instanceDir.resolve(name).normalize();
        if (!resolved.startsWith(instanceDir.normalize())) {
            throw new IOException("恢复事务日志中的临时目录越界：" + name);
        }
        Data.assertNotLinkOrReparsePoint(resolved, name);
        return resolved;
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
                MetaReadResult metaRes = readMetadataChecked(metaFile);
                if (metaRes.entry() != null) {
                    entries.add(metaRes.entry());
                    continue;
                }
                if (metaRes.corrupt()) {
                    entries.add(new BackupEntry(name,
                            Files.getLastModifiedTime(file, LinkOption.NOFOLLOW_LINKS).toInstant().toString(),
                            "", Files.size(file), "", List.of()));
                    continue;
                }
                String derivedWorld = "";
                List<String> derivedDirs = List.of();
                try {
                    Set<String> topDirs = inspectArchiveTopDirs(file, Limits.DEFAULT);
                    derivedDirs = List.copyOf(topDirs);
                    boolean hasReserved = topDirs.stream()
                            .anyMatch(d -> RESERVED_NON_WORLD_DIRS.contains(d.toLowerCase(Locale.ROOT)));
                    if (!hasReserved) {
                        String singleBase = inferSingleBaseWorld(topDirs);
                        if (singleBase != null) derivedWorld = singleBase;
                    }
                } catch (IOException ignored) {
                    // Archive invalid/unreadable; previewRestore reports exact reason before restore.
                }
                entries.add(new BackupEntry(name,
                        Files.getLastModifiedTime(file, LinkOption.NOFOLLOW_LINKS).toInstant().toString(),
                        derivedWorld, Files.size(file), "", derivedDirs));
            }
        }
        entries.sort(Comparator.comparing(BackupEntry::createdAt).reversed());
        return List.copyOf(entries);
    }

    interface LiveBackupHook {
        void prepare(Path instanceDir, UUID id) throws IOException;
        void finish(Path instanceDir, UUID id);
    }

    private static final ConcurrentHashMap<UUID, Object> HOT_BACKUP_LOCKS = new ConcurrentHashMap<>();

    private static final LiveBackupHook DEFAULT_LIVE_HOOK = new LiveBackupHook() {
        @Override
        public void prepare(Path instanceDir, UUID id) throws IOException {
            Path controlFile = instanceDir.resolve("control.json");
            if (!Files.isRegularFile(controlFile, LinkOption.NOFOLLOW_LINKS)) {
                throw new IOException("请先停止服务器后再创建世界备份，以确保存档一致性");
            }
            LocalRpc.call(controlFile, Supervisor.identity(id), List.of("prepare-backup"), 15_000);
        }

        @Override
        public void finish(Path instanceDir, UUID id) {
            Path controlFile = instanceDir.resolve("control.json");
            if (!Files.isRegularFile(controlFile, LinkOption.NOFOLLOW_LINKS)) return;
            try {
                LocalRpc.call(controlFile, Supervisor.identity(id), List.of("finish-backup"), 5_000);
            } catch (Exception ignored) {
            }
        }
    };

    static BackupEntry create(Data data, UUID id, String note, TaskManager.Reporter reporter) throws IOException {
        return create(data, id, note, reporter, Limits.DEFAULT, DEFAULT_LIVE_HOOK);
    }

    static BackupEntry create(Data data, UUID id, String note, TaskManager.Reporter reporter, Limits limits) throws IOException {
        return create(data, id, note, reporter, limits, DEFAULT_LIVE_HOOK);
    }

    static BackupEntry create(Data data, UUID id, String note, TaskManager.Reporter reporter, Limits limits,
                              LiveBackupHook liveHook) throws IOException {
        data.require(id);
        Path dir = data.instance(id);
        try (var channel = FileChannel.open(dir.resolve("supervisor.lock"), StandardOpenOption.CREATE,
                StandardOpenOption.WRITE, LinkOption.NOFOLLOW_LINKS)) {
            java.nio.channels.FileLock lock;
            try {
                lock = channel.tryLock();
            } catch (java.nio.channels.OverlappingFileLockException e) {
                throw new IOException("实例正在执行备份、恢复、版本切换或资源安装，请稍后再试", e);
            }
            boolean liveMode = false;
            try (lock) {
                if (lock == null || Files.exists(dir.resolve("active.json"), LinkOption.NOFOLLOW_LINKS)) {
                    liveMode = true;
                } else {
                    assertNoPendingRestore(dir);
                    return createLocked(data, id, note, reporter, limits, true);
                }
            }
            if (liveMode) {
                Object hotLock = HOT_BACKUP_LOCKS.computeIfAbsent(id, k -> new Object());
                synchronized (hotLock) {
                    assertNoPendingRestore(dir);
                    if (reporter != null) reporter.update(0.04, "服务器运行中，正在暂停世界自动保存并刷盘…");
                    liveHook.prepare(dir, id);
                    try {
                        return createLocked(data, id, note, reporter, limits, true);
                    } finally {
                        liveHook.finish(dir, id);
                    }
                }
            }
            throw new IOException("无法获取实例备份锁");
        }
    }

    private static BackupEntry createLocked(Data data, UUID id, String note, TaskManager.Reporter reporter,
                                            Limits limits, boolean runPrune) throws IOException {
        Path dir = data.instance(id);
        Path server = dir.resolve("server");
        String worldName = readWorldName(server);
        registerTrustedWorld(dir, server, worldName);
        var worldDirNames = new ArrayList<String>();
        for (String candidate : List.of(worldName, worldName + "_nether", worldName + "_the_end")) {
            if (Files.isDirectory(server.resolve(candidate), LinkOption.NOFOLLOW_LINKS)) {
                worldDirNames.add(candidate);
            }
        }
        if (worldDirNames.isEmpty()) throw new IOException("尚未生成世界存档目录：" + worldName);
        return createSnapshotForDirsLocked(data, id, worldName, worldDirNames, note, reporter, limits, runPrune, DEFAULT_VERIFIER);
    }

    private static BackupEntry createSnapshotForDirsLocked(Data data, UUID id, String worldName,
                                                         List<String> worldDirNames, String note,
                                                         TaskManager.Reporter reporter, Limits limits,
                                                         boolean runPrune, SnapshotVerifier verifier) throws IOException {
        Path dir = data.instance(id);
        Path server = dir.resolve("server");
        var worldDirs = new ArrayList<Path>();
        var actualNames = new ArrayList<String>();
        for (String name : worldDirNames) {
            Path p = server.resolve(name);
            if (Files.isDirectory(p, LinkOption.NOFOLLOW_LINKS)) {
                worldDirs.add(p);
                actualNames.add(name);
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
        Path metaTarget = backupsDir.resolve(filename + ".json");
        Path tmp = Files.createTempFile(backupsDir, ".backup-", ".tmp");
        try {
            if (reporter != null) reporter.update(0.1, "正在扫描世界存档文件…");
            var dirEntries = new LinkedHashSet<String>();
            var files = new ArrayList<Path>();
            long plannedBytes = 0L;
            for (Path worldDir : worldDirs) {
                Data.assertNotLinkOrReparsePoint(worldDir, worldDir.getFileName().toString());
                dirEntries.add(server.relativize(worldDir).toString().replace('\\', '/') + "/");
                long[] plannedRef = { plannedBytes };
                Files.walkFileTree(worldDir, new SimpleFileVisitor<>() {
                    @Override
                    public FileVisitResult preVisitDirectory(Path d, java.nio.file.attribute.BasicFileAttributes attrs) throws IOException {
                        if (Thread.currentThread().isInterrupted()) throw new InterruptedIOException("备份任务已取消");
                        if (attrs.isSymbolicLink() || attrs.isOther()) {
                            throw new IOException("世界目录包含符号链接或目录联接点，已拒绝备份：" + server.relativize(d));
                        }
                        String relDir = server.relativize(d).toString().replace('\\', '/') + "/";
                        validateArchivePath(relDir, true);
                        dirEntries.add(relDir);
                        if (dirEntries.size() + files.size() > limits.maxEntries()) {
                            throw new IOException("世界条目数超出备份安全限制 (" + limits.maxEntries() + ")");
                        }
                        return FileVisitResult.CONTINUE;
                    }

                    @Override
                    public FileVisitResult visitFile(Path p, java.nio.file.attribute.BasicFileAttributes attrs) throws IOException {
                        if (Thread.currentThread().isInterrupted()) throw new InterruptedIOException("备份任务已取消");
                        if (attrs.isSymbolicLink() || attrs.isOther()) {
                            throw new IOException("世界目录包含符号链接或特殊文件，已拒绝备份：" + server.relativize(p));
                        }
                        if (attrs.isRegularFile() && !p.getFileName().toString().equals("session.lock")) {
                            String relFile = server.relativize(p).toString().replace('\\', '/');
                            validateArchivePath(relFile, false);
                            files.add(p);
                            if (dirEntries.size() + files.size() > limits.maxEntries()) {
                                throw new IOException("世界文件条目数超出备份安全限制 (" + limits.maxEntries() + ")");
                            }
                            plannedRef[0] += attrs.size();
                            if (plannedRef[0] > limits.maxBytes()) {
                                throw new IOException("世界存档总体积超出备份安全限制 (" + limits.maxBytes() + " 字节)");
                            }
                        }
                        return FileVisitResult.CONTINUE;
                    }
                });
                plannedBytes = plannedRef[0];
            }
            if (dirEntries.size() + files.size() > limits.maxEntries()) {
                throw new IOException("世界条目数超出备份安全限制 (" + limits.maxEntries() + ")");
            }
            ensureUsableDiskSpace(backupsDir, Math.min(plannedBytes, limits.maxBytes()));
            files.sort(Comparator.naturalOrder());
            long writtenBytes = 0L;
            try (var zos = new ZipOutputStream(Files.newOutputStream(tmp))) {
                for (String dirEntry : dirEntries) {
                    zos.putNextEntry(new ZipEntry(dirEntry));
                    zos.closeEntry();
                }
                byte[] buffer = new byte[64 * 1024];
                int done = 0;
                for (Path file : files) {
                    if (Thread.currentThread().isInterrupted()) throw new InterruptedIOException("备份任务已取消");
                    String entryName = server.relativize(file).toString().replace('\\', '/');
                    zos.putNextEntry(new ZipEntry(entryName));
                    try (var in = Files.newInputStream(file, LinkOption.NOFOLLOW_LINKS)) {
                        for (int n; (n = in.read(buffer)) != -1;) {
                            if (Thread.currentThread().isInterrupted()) throw new InterruptedIOException("备份任务已取消");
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
            verifier.verify(tmp, actualNames);
            verifyArchiveReadable(tmp, limits);
            Files.move(tmp, target, StandardCopyOption.ATOMIC_MOVE, StandardCopyOption.REPLACE_EXISTING);
            var entry = new BackupEntry(filename, Instant.now().toString(), worldName, Files.size(target), cleanNote, actualNames);
            Data.write(metaTarget, entry);
            if (runPrune) {
                pruneOld(data, id);
            }
            if (reporter != null) reporter.update(1.0, "备份完成");
            return entry;
        } catch (IOException | RuntimeException | Error e) {
            try { Files.deleteIfExists(target); } catch (IOException ignored) {}
            try { Files.deleteIfExists(metaTarget); } catch (IOException ignored) {}
            throw e;
        } finally {
            Files.deleteIfExists(tmp);
        }
    }

    static String currentWorldName(Data data, UUID id) {
        try {
            return readWorldName(data.instance(id).resolve("server"));
        } catch (IOException e) {
            return "world";
        }
    }

    private static RestorePlan buildRestorePlan(Path server, RestoreScope scope) {
        var restoreSet = new LinkedHashSet<>(scope.restoreDirs());
        var toReplace = new ArrayList<String>();
        var toMoveAway = new ArrayList<String>();
        var toCreate = new ArrayList<String>();
        var existingManaged = new ArrayList<String>();

        for (String managed : scope.managedDirs()) {
            boolean exists = Files.exists(server.resolve(managed), LinkOption.NOFOLLOW_LINKS);
            if (exists) {
                existingManaged.add(managed);
                if (restoreSet.contains(managed)) toReplace.add(managed);
                else toMoveAway.add(managed);
            } else if (restoreSet.contains(managed)) {
                toCreate.add(managed);
            }
        }
        return new RestorePlan(scope.baseWorld(), List.copyOf(toReplace), List.copyOf(toMoveAway),
                List.copyOf(toCreate), List.copyOf(existingManaged));
    }

    private static void ensureUsableDiskSpace(Path dir, long requiredBytes) throws IOException {
        if (requiredBytes <= 0) return;
        try {
            long usable = Files.getFileStore(dir).getUsableSpace();
            if (usable < requiredBytes + MIN_FREE_SPACE_BUFFER_BYTES) {
                throw new IOException("磁盘可用空间不足（需要至少 " + (requiredBytes + MIN_FREE_SPACE_BUFFER_BYTES) + " 字节，当前可用 " + usable + " 字节）");
            }
        } catch (IOException e) {
            if (e.getMessage() != null && e.getMessage().contains("磁盘可用空间不足")) throw e;
        }
    }

    private static void verifyArchiveReadable(Path zipPath, Limits limits) throws IOException {
        var compressedSizes = new HashMap<String, Long>();
        try (var zf = new ZipFile(zipPath.toFile())) {
            if (zf.size() == 0) throw new IOException("备份归档为空或不含世界目录");
            var entries = zf.entries();
            while (entries.hasMoreElements()) {
                ZipEntry e = entries.nextElement();
                if (!e.isDirectory() && e.getCompressedSize() > 0) {
                    compressedSizes.put(e.getName(), e.getCompressedSize());
                }
            }
        }
        var seenFilesFolded = new HashSet<String>();
        var seenDirsFolded = new HashSet<String>();
        int entryCount = 0;
        long totalSize = 0;
        byte[] buf = new byte[64 * 1024];
        try (var zis = new ZipInputStream(Files.newInputStream(zipPath, LinkOption.NOFOLLOW_LINKS))) {
            for (ZipEntry e; (e = zis.getNextEntry()) != null;) {
                if (Thread.currentThread().isInterrupted()) {
                    throw new InterruptedIOException("备份校验已取消");
                }
                if (++entryCount > limits.maxEntries()) {
                    throw new IOException("保护快照校验失败：条目数超出限制 (" + limits.maxEntries() + ")");
                }
                String name = e.getName();
                String[] parts = validateArchivePath(name, e.isDirectory());
                registerArchivePath(parts, e.isDirectory(), name, seenFilesFolded, seenDirsFolded);
                if (!e.isDirectory()) {
                    long entryBytes = 0;
                    long compSize = e.getCompressedSize() > 0
                            ? e.getCompressedSize()
                            : compressedSizes.getOrDefault(name, -1L);
                    for (int n; (n = zis.read(buf)) != -1;) {
                        if (Thread.currentThread().isInterrupted()) {
                            throw new InterruptedIOException("备份校验已取消");
                        }
                        totalSize += n;
                        entryBytes += n;
                        if (totalSize > limits.maxBytes()) {
                            throw new IOException("保护快照校验失败：体积超出限制 (" + limits.maxBytes() + " 字节)");
                        }
                        if (entryBytes >= COMPRESSION_RATIO_MIN_BYTES && compSize > 0
                                && ((double) entryBytes / (double) compSize) > limits.maxCompressionRatio()) {
                            throw new IOException("备份压缩比异常，已拒绝归档：" + name);
                        }
                    }
                }
            }
        }
    }

    static RestorePreview previewRestore(Data data, UUID id, String filename) throws IOException {
        data.require(id);
        validateBackupName(filename);
        Path dir = data.instance(id);
        Path server = dir.resolve("server");
        String configuredWorld = currentWorldName(data, id);
        try {
            ResolvedRestore resolved = resolveRestorePlanChecked(dir, server, filename, Limits.DEFAULT, true, null);
            return new RestorePreview(
                    filename,
                    resolved.configuredWorld(),
                    resolved.plan().baseWorld(),
                    resolved.affectedDirs(),
                    resolved.plan().dirsToReplace(),
                    resolved.plan().dirsToMoveAway(),
                    resolved.plan().dirsToCreate(),
                    true,
                    "",
                    resolved.fingerprint()
            );
        } catch (IOException e) {
            return new RestorePreview(filename, configuredWorld, "", List.of(), List.of(), List.of(), List.of(),
                    false, e.getMessage() == null ? "无法解析恢复目标" : e.getMessage(), "");
        }
    }

    static String restore(Data data, UUID id, String filename, TaskManager.Reporter reporter) throws IOException {
        return restore(data, id, filename, reporter, Limits.DEFAULT, DEFAULT_MOVER);
    }

    static String restore(Data data, UUID id, String filename, TaskManager.Reporter reporter,
                          Limits limits, DirectoryMover mover) throws IOException {
        return restore(data, id, filename, reporter, limits, mover, DEFAULT_VERIFIER);
    }

    static String restore(Data data, UUID id, String filename, TaskManager.Reporter reporter,
                          Limits limits, DirectoryMover mover, SnapshotVerifier snapshotVerifier) throws IOException {
        return restore(data, id, filename, null, reporter, limits, mover, snapshotVerifier);
    }

    static String restore(Data data, UUID id, String filename, String expectedFingerprint, TaskManager.Reporter reporter,
                          Limits limits, DirectoryMover mover, SnapshotVerifier snapshotVerifier) throws IOException {
        try (var guard = acquireRestoreProtection(data, id, filename)) {
            return restoreLockedInternal(data, id, filename, expectedFingerprint, reporter, limits, mover, snapshotVerifier);
        } catch (IOException | RuntimeException | Error e) {
            throw e;
        } catch (Exception e) {
            throw new IOException(e.getMessage(), e);
        }
    }

    static String restoreWithProtectionHeld(Data data, UUID id, String filename, TaskManager.Reporter reporter) throws IOException {
        return restoreWithProtectionHeld(data, id, filename, null, reporter);
    }

    static String restoreWithProtectionHeld(Data data, UUID id, String filename, String expectedFingerprint,
                                            TaskManager.Reporter reporter) throws IOException {
        return restoreLockedInternal(data, id, filename, expectedFingerprint, reporter, Limits.DEFAULT, DEFAULT_MOVER, DEFAULT_VERIFIER);
    }

    private static String restoreLockedInternal(Data data, UUID id, String filename, String expectedFingerprint,
                                                TaskManager.Reporter reporter, Limits limits, DirectoryMover mover,
                                                SnapshotVerifier snapshotVerifier) throws IOException {
        data.require(id);
        validateBackupName(filename);
        Path dir = data.instance(id);
        try (var channel = FileChannel.open(dir.resolve("supervisor.lock"), StandardOpenOption.CREATE,
                StandardOpenOption.WRITE, LinkOption.NOFOLLOW_LINKS)) {
            java.nio.channels.FileLock lock;
            try {
                lock = channel.tryLock();
            } catch (java.nio.channels.OverlappingFileLockException e) {
                throw new IOException("实例正在执行其他维护任务（备份、恢复、版本切换或资源安装），请稍后再试", e);
            }
            try (lock) {
                if (lock == null || Files.exists(dir.resolve("active.json"), LinkOption.NOFOLLOW_LINKS)) {
                    throw new IOException("请先停止服务器后再恢复备份");
                }
            reconcilePendingRestoreLocked(data, id, dir);

            Path backupsDir = dir.resolve("backups");
            Path backupFile = backupsDir.resolve(filename);
            if (!Files.isRegularFile(backupFile, LinkOption.NOFOLLOW_LINKS)) {
                throw new IOException("找不到指定的备份文件：" + filename);
            }

            if (reporter != null) reporter.update(0.15, "正在校验并锁定目标备份快照…");
            Path server = dir.resolve("server");
            String configuredWorld = readWorldName(server);
            registerTrustedWorld(dir, server, configuredWorld);

            // Copy archive into private isolated stage snapshot to eliminate TOCTOU replacement between check and extraction.
            Path snapshotArchive = Files.createTempFile(dir, ".restore-src-", ".zip");
            Path stage = Files.createTempDirectory(dir, ".restore-stage-");
            boolean keepStageForCrashRecovery = false;
            try {
                copyRegularFileVerified(backupFile, snapshotArchive);
                ResolvedRestore preChecked = resolveRestorePlanChecked(dir, server, filename, snapshotArchive, metaFileFrom(dir, filename), limits, true, null);
                if (expectedFingerprint != null && !expectedFingerprint.isBlank()
                        && !expectedFingerprint.equals(preChecked.fingerprint())) {
                    throw new IOException("归档文件或恢复目标范围在确认后已发生变化，请刷新后重新确认");
                }
                if (Thread.currentThread().isInterrupted()) {
                    throw new InterruptedIOException("恢复任务已取消");
                }
                ResolvedRestore resolved = resolveRestorePlanChecked(dir, server, filename, snapshotArchive, metaFileFrom(dir, filename), limits, false, stage);
                if (expectedFingerprint != null && !expectedFingerprint.isBlank()
                        && !expectedFingerprint.equals(resolved.fingerprint())) {
                    throw new IOException("归档文件或恢复目标范围在确认后已发生变化，请刷新后重新确认");
                }
                if (Thread.currentThread().isInterrupted()) {
                    throw new InterruptedIOException("恢复任务已取消");
                }
                RestoreScope scope = resolved.scope();
                RestorePlan plan = resolved.plan();
                List<String> existingManaged = plan.existingManaged();

                // Create pre-restore snapshot strictly from the dirs about to be replaced/moved away and validate it BEFORE swap.
                if (!existingManaged.isEmpty()) {
                    if (reporter != null) reporter.update(0.55, "正在为即将替换的世界创建保护快照…");
                    createSnapshotForDirsLocked(data, id, plan.baseWorld(), existingManaged,
                            "恢复前自动快照", null, limits, false, snapshotVerifier);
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
                Files.deleteIfExists(snapshotArchive);
                if (!keepStageForCrashRecovery && Files.exists(stage, LinkOption.NOFOLLOW_LINKS)) {
                    discardDirQuietly(stage);
                }
            }
            }
        }
    }

    static String delete(Data data, UUID id, String filename) throws IOException {
        data.require(id);
        validateBackupName(filename);
        Path dir = data.instance(id);
        Path backupsDir = dir.resolve("backups");
        Path target = backupsDir.resolve(filename).toAbsolutePath().normalize();
        ArchiveSlot slot = pinSlot(target);
        try {
            synchronized (slot) {
                if (slot.activeRestores > 0 || slot.deletePending) {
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
                slot.deletePending = true;
                try {
                    if (onDeleteAfterUnprotectedCheckHook != null) onDeleteAfterUnprotectedCheckHook.run();
                    Files.deleteIfExists(target);
                    Files.deleteIfExists(backupsDir.resolve(filename + ".json"));
                    return "已删除备份 " + filename;
                } finally {
                    slot.deletePending = false;
                }
            }
        } finally {
            unpinSlot(target, slot);
        }
    }

    private static Path metaFileFrom(Path instanceDir, String filename) {
        return instanceDir.resolve("backups").resolve(filename + ".json");
    }

    private static void copyRegularFileVerified(Path source, Path dest) throws IOException {
        Data.assertNotLinkOrReparsePoint(source, source.getFileName().toString());
        if (!Files.isRegularFile(source, LinkOption.NOFOLLOW_LINKS)) {
            throw new IOException("找不到指定的备份文件：" + source.getFileName());
        }
        ensureUsableDiskSpace(dest.getParent(), Files.size(source));
        try (var in = Files.newInputStream(source, LinkOption.NOFOLLOW_LINKS);
             var out = Files.newOutputStream(dest, StandardOpenOption.CREATE, StandardOpenOption.TRUNCATE_EXISTING, LinkOption.NOFOLLOW_LINKS)) {
            byte[] buf = new byte[64 * 1024];
            for (int n; (n = in.read(buf)) != -1;) {
                if (Thread.currentThread().isInterrupted()) {
                    throw new InterruptedIOException("恢复任务已取消");
                }
                out.write(buf, 0, n);
            }
        }
    }

    private static ResolvedRestore resolveRestorePlanChecked(Path instanceDir, Path server, String filename,
                                                             Limits limits, boolean inspectOnly, Path extractStage) throws IOException {
        Path backupsDir = instanceDir.resolve("backups");
        Data.assertNotLinkOrReparsePoint(backupsDir, "backups");
        Path backupFile = backupsDir.resolve(filename);
        return resolveRestorePlanChecked(instanceDir, server, filename, backupFile, metaFileFrom(instanceDir, filename),
                limits, inspectOnly, extractStage);
    }

    private static ResolvedRestore resolveRestorePlanChecked(Path instanceDir, Path server, String filename,
                                                             Path archiveToRead, Path metaFile,
                                                             Limits limits, boolean inspectOnly, Path extractStage) throws IOException {
        Data.assertNotLinkOrReparsePoint(instanceDir, "instance");
        Data.assertNotLinkOrReparsePoint(server, "server");
        Data.assertNotLinkOrReparsePoint(archiveToRead, filename);
        if (!Files.isRegularFile(archiveToRead, LinkOption.NOFOLLOW_LINKS)) {
            throw new IOException("找不到指定的备份文件：" + filename);
        }
        Data.assertNotLinkOrReparsePoint(metaFile, filename + ".json");
        MetaReadResult metaRes = readMetadataChecked(metaFile);
        if (metaRes.corrupt()) {
            throw new IOException(metaRes.error() + "，恢复范围不明确，已拒绝恢复");
        }
        // Always inspect archive & validate restore scope BEFORE any extraction to disk.
        Set<String> inspectedTopDirs = inspectArchiveTopDirs(archiveToRead, limits);
        if (inspectedTopDirs.isEmpty()) throw new IOException("备份包无效或不含有效世界目录");

        String configuredWorld = readWorldName(server);
        RestoreScope scope = resolveRestoreScope(instanceDir, server, metaRes.entry(), inspectedTopDirs);
        validateServerTargetPaths(server, scope);

        if (!inspectOnly) {
            Set<String> extractedTopDirs = extractSafely(archiveToRead, extractStage, limits);
            if (!extractedTopDirs.equals(inspectedTopDirs)) {
                throw new IOException("备份归档在校验与解压期间发生变化，已拒绝恢复");
            }
        }
        RestorePlan plan = buildRestorePlan(server, scope);

        var affected = new LinkedHashSet<String>();
        affected.addAll(plan.dirsToReplace());
        affected.addAll(plan.dirsToMoveAway());
        affected.addAll(plan.dirsToCreate());

        String fp = computeRestoreFingerprint(filename, archiveToRead, metaFile, metaRes.exists(),
                configuredWorld, plan, List.copyOf(affected));
        return new ResolvedRestore(scope, plan, configuredWorld, List.copyOf(affected), fp);
    }

    private static void validateServerTargetPaths(Path server, RestoreScope scope) throws IOException {
        Path normServer = server.toAbsolutePath().normalize();
        for (String managed : scope.managedDirs()) {
            validateWorldDirName(managed, "恢复目标目录");
            Path target = normServer.resolve(managed).normalize();
            if (!target.startsWith(normServer) || target.equals(normServer)) {
                throw new IOException("恢复目标目录越界：" + managed);
            }
            if (Files.exists(target, LinkOption.NOFOLLOW_LINKS)) {
                Data.assertNotLinkOrReparsePoint(target, managed);
                if (!Files.isDirectory(target, LinkOption.NOFOLLOW_LINKS)) {
                    throw new IOException("恢复目标路径不是目录：" + managed);
                }
            }
        }
    }

    private static String computeFileSha256(Path file) throws IOException {
        try {
            var md = java.security.MessageDigest.getInstance("SHA-256");
            byte[] buf = new byte[64 * 1024];
            try (var in = Files.newInputStream(file, LinkOption.NOFOLLOW_LINKS)) {
                for (int n; (n = in.read(buf)) != -1;) {
                    if (Thread.currentThread().isInterrupted()) {
                        throw new InterruptedIOException("指纹计算已取消");
                    }
                    md.update(buf, 0, n);
                }
            }
            return HexFormat.of().formatHex(md.digest());
        } catch (java.security.NoSuchAlgorithmException e) {
            throw new IOException(e);
        }
    }

    private static String computeRestoreFingerprint(String filename, Path zipFile, Path metaFile, boolean metaExists,
                                                    String configuredWorld, RestorePlan plan, List<String> affectedDirs) throws IOException {
        String zipContentHash = computeFileSha256(zipFile);
        String metaHash = "none";
        if (metaExists && Files.isRegularFile(metaFile, LinkOption.NOFOLLOW_LINKS)) {
            metaHash = computeFileSha256(metaFile);
        }
        String raw = String.join("|",
                filename,
                zipContentHash,
                metaHash,
                configuredWorld,
                plan.baseWorld(),
                String.join(",", affectedDirs),
                String.join(",", plan.dirsToReplace()),
                String.join(",", plan.dirsToMoveAway()),
                String.join(",", plan.dirsToCreate()));
        try {
            var md = java.security.MessageDigest.getInstance("SHA-256");
            byte[] digest = md.digest(raw.getBytes(java.nio.charset.StandardCharsets.UTF_8));
            return HexFormat.of().formatHex(digest);
        } catch (java.security.NoSuchAlgorithmException e) {
            throw new IOException(e);
        }
    }

    private static MetaReadResult readMetadataChecked(Path metaFile) {
        if (!Files.exists(metaFile, LinkOption.NOFOLLOW_LINKS)) {
            return new MetaReadResult(null, false, false, null);
        }
        if (!Files.isRegularFile(metaFile, LinkOption.NOFOLLOW_LINKS)) {
            return new MetaReadResult(null, true, true, "备份元数据路径异常：" + metaFile.getFileName());
        }
        try {
            BackupEntry entry = Data.read(metaFile, BackupEntry.class);
            if (entry == null || entry.file() == null || entry.file().isBlank()) {
                return new MetaReadResult(null, true, true, "备份元数据字段不完整：" + metaFile.getFileName());
            }
            return new MetaReadResult(entry, true, false, null);
        } catch (IOException e) {
            return new MetaReadResult(null, true, true, "备份元数据文件损坏：" + metaFile.getFileName());
        }
    }

    private static Set<String> inspectArchiveTopDirs(Path zipPath, Limits limits) throws IOException {
        var topDirs = new LinkedHashSet<String>();
        var topDirsFolded = new HashMap<String, String>();
        var seenFilesFolded = new HashSet<String>();
        var seenDirsFolded = new HashSet<String>();
        int count = 0;
        long declaredBytes = 0;
        try (var zf = new ZipFile(zipPath.toFile())) {
            if (zf.size() == 0) throw new IOException("备份归档为空或不含世界目录");
            var entries = zf.entries();
            while (entries.hasMoreElements()) {
                ZipEntry entry = entries.nextElement();
                if (++count > limits.maxEntries()) {
                    throw new IOException("备份条目数超出安全限制 (" + limits.maxEntries() + ")");
                }
                String name = entry.getName();
                String[] parts = validateArchivePath(name, entry.isDirectory());
                registerArchivePath(parts, entry.isDirectory(), name, seenFilesFolded, seenDirsFolded);
                registerTopDir(parts[0], topDirs, topDirsFolded);
                if (!entry.isDirectory()) {
                    long sz = entry.getSize();
                    long comp = entry.getCompressedSize();
                    if (sz > 0) {
                        declaredBytes += sz;
                        if (declaredBytes > limits.maxBytes()) {
                            throw new IOException("备份解压体积超出限制 (" + limits.maxBytes() + " 字节)");
                        }
                        if (sz >= COMPRESSION_RATIO_MIN_BYTES && comp > 0
                                && ((double) sz / (double) comp) > limits.maxCompressionRatio()) {
                            throw new IOException("备份压缩比异常，已拒绝恢复：" + name);
                        }
                    }
                }
            }
        }
        return topDirs;
    }

    private static RestoreScope resolveRestoreScope(Path server, BackupEntry meta, Set<String> topDirs) throws IOException {
        return resolveRestoreScope(null, server, meta, topDirs);
    }

    private static RestoreScope resolveRestoreScope(Path instanceDir, Path server, BackupEntry meta, Set<String> topDirs) throws IOException {
        String configuredWorld = readWorldName(server);
        Set<String> authorizedWorlds = loadAuthorizedWorlds(instanceDir, server, configuredWorld);
        for (String d : topDirs) {
            validateWorldDirName(d, "备份归档根目录");
        }
        if (meta != null && meta.worldDirs() != null && !meta.worldDirs().isEmpty()) {
            var recorded = new LinkedHashSet<String>();
            var recordedFolded = new HashSet<String>();
            for (String d : meta.worldDirs()) {
                validateWorldDirName(d, "备份清单目录");
                if (!recordedFolded.add(d.toLowerCase(Locale.ROOT))) {
                    throw new IOException("备份清单包含重复或大小写冲突的世界目录：" + d);
                }
                recorded.add(d);
            }
            if (!topDirs.equals(recorded)) {
                throw new IOException("备份归档目录与清单记录不一致，已拒绝恢复");
            }
            String inferred = inferSingleBaseWorld(recorded);
            if (inferred == null) {
                throw new IOException("备份清单包含多个不相关的世界目录 " + recorded + "，已拒绝恢复");
            }
            String base = inferred;
            if (meta.worldName() != null && !meta.worldName().isBlank()) {
                validateWorldDirName(meta.worldName(), "备份清单世界名称");
                if (!meta.worldName().equals(inferred)) {
                    throw new IOException("备份清单世界名称 [" + meta.worldName() + "] 与归档目录 [" + inferred + "] 不一致，已拒绝恢复");
                }
                base = meta.worldName();
            }
            if (!base.equals(configuredWorld) && !authorizedWorlds.contains(base)) {
                throw new IOException("目标世界「" + base + "」未在当前配置或可信历史世界登记表中，无法自动授权覆盖，已拒绝恢复");
            }
            var allowed = Set.of(base, base + "_nether", base + "_the_end");
            for (String d : recorded) {
                if (!allowed.contains(d)) {
                    throw new IOException("备份清单包含超出世界维度范围的目录「" + d + "」，已拒绝恢复");
                }
            }
            var managed = List.of(base, base + "_nether", base + "_the_end");
            return new RestoreScope(base, List.copyOf(topDirs), managed);
        }

        // Legacy backup without explicit worldDirs metadata: derive strictly from archive entries & level-name.
        String base = inferSingleBaseWorld(topDirs);
        if (base == null) {
            throw new IOException("旧版备份包含多个不相关的根目录 " + topDirs + "，世界维度范围不明确，已中止恢复");
        }
        validateWorldDirName(base, "旧版备份世界名称");
        if (meta != null && meta.worldName() != null && !meta.worldName().isBlank()) {
            validateWorldDirName(meta.worldName(), "备份元信息世界名称");
            if (!meta.worldName().equals(base)) {
                throw new IOException("旧版备份目录 [" + base + "] 与元信息世界名 [" + meta.worldName() + "] 不一致");
            }
        }
        if (!base.equals(configuredWorld) && !authorizedWorlds.contains(base)) {
            throw new IOException("旧版备份目录 [" + base + "] 与当前配置世界名 [" + configuredWorld + "] 不一致且未通过可信授权，已中止恢复");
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

    private static Path safeChildPath(Path root, String childName, String label) throws IOException {
        validateWorldDirName(childName, label);
        Path normRoot = root.toAbsolutePath().normalize();
        Path child = normRoot.resolve(childName).normalize();
        if (!child.startsWith(normRoot) || child.equals(normRoot)) {
            throw new IOException(label + "路径越界：" + childName);
        }
        Data.assertNotLinkOrReparsePoint(child, childName);
        return child;
    }

    private static void rollbackFromHold(Path server, Path hold, List<String> managedDirs,
                                         List<String> originalExistingDirs, DirectoryMover mover) throws IOException {
        var origSet = new HashSet<>(originalExistingDirs == null ? List.of() : originalExistingDirs);
        var scope = new LinkedHashSet<>(managedDirs == null ? List.of() : managedDirs);
        scope.addAll(origSet);
        IOException firstError = null;
        for (String d : scope) {
            try {
                Path held = safeChildPath(hold, d, "回滚暂存目录");
                Path dest = safeChildPath(server, d, "回滚目标目录");
                if (Files.exists(held, LinkOption.NOFOLLOW_LINKS)) {
                    if (Files.exists(dest, LinkOption.NOFOLLOW_LINKS)) {
                        Data.discardStage(dest);
                    }
                    mover.move(held, dest);
                } else if (!origSet.contains(d) && Files.exists(dest, LinkOption.NOFOLLOW_LINKS)) {
                    Data.discardStage(dest);
                }
            } catch (IOException e) {
                if (firstError == null) firstError = e;
                else firstError.addSuppressed(e);
            }
        }
        if (firstError != null) throw firstError;
    }

    private static Set<String> extractSafely(Path zipPath, Path stage, Limits limits) throws IOException {
        // Validate ZIP central directory first so truncated/corrupt archives fail immediately.
        var compressedSizes = new HashMap<String, Long>();
        try (var zf = new ZipFile(zipPath.toFile())) {
            if (zf.size() == 0) throw new IOException("备份归档为空或不含世界目录");
            var entries = zf.entries();
            while (entries.hasMoreElements()) {
                ZipEntry e = entries.nextElement();
                if (!e.isDirectory() && e.getCompressedSize() > 0) {
                    compressedSizes.put(e.getName(), e.getCompressedSize());
                }
            }
        }
        Path stageReal = stage.toRealPath();
        var topDirs = new LinkedHashSet<String>();
        var topDirsFolded = new HashMap<String, String>();
        var seenFilesFolded = new HashSet<String>();
        var seenDirsFolded = new HashSet<String>();
        int count = 0;
        long bytes = 0;
        try (var zis = new ZipInputStream(Files.newInputStream(zipPath, LinkOption.NOFOLLOW_LINKS))) {
            byte[] buf = new byte[64 * 1024];
            for (ZipEntry entry; (entry = zis.getNextEntry()) != null;) {
                if (Thread.currentThread().isInterrupted()) {
                    throw new InterruptedIOException("恢复任务已取消");
                }
                if (++count > limits.maxEntries()) {
                    throw new IOException("备份条目数超出安全限制 (" + limits.maxEntries() + ")");
                }
                String name = entry.getName();
                String[] parts = validateArchivePath(name, entry.isDirectory());
                registerArchivePath(parts, entry.isDirectory(), name, seenFilesFolded, seenDirsFolded);
                registerTopDir(parts[0], topDirs, topDirsFolded);

                Path target = stageReal;
                for (String p : parts) target = target.resolve(p);
                target = target.normalize();
                if (!target.startsWith(stageReal) || target.equals(stageReal)) {
                    throw new IOException("备份路径越界");
                }
                if (entry.isDirectory()) {
                    Files.createDirectories(target);
                } else {
                    Files.createDirectories(target.getParent());
                    long entryBytes = 0;
                    long compSize = entry.getCompressedSize() > 0
                            ? entry.getCompressedSize()
                            : compressedSizes.getOrDefault(name, -1L);
                    try (var out = Files.newOutputStream(target, StandardOpenOption.CREATE_NEW)) {
                        for (int n; (n = zis.read(buf)) != -1;) {
                            if (Thread.currentThread().isInterrupted()) {
                                throw new InterruptedIOException("恢复任务已取消");
                            }
                            bytes += n;
                            entryBytes += n;
                            if (bytes > limits.maxBytes()) {
                                throw new IOException("备份解压体积超出限制 (" + limits.maxBytes() + " 字节)");
                            }
                            if (entryBytes >= COMPRESSION_RATIO_MIN_BYTES && compSize > 0
                                    && ((double) entryBytes / (double) compSize) > limits.maxCompressionRatio()) {
                                throw new IOException("备份压缩比异常，已拒绝恢复：" + name);
                            }
                            out.write(buf, 0, n);
                        }
                    }
                }
            }
        }
        return topDirs;
    }

    private static String[] validateArchivePath(String name, boolean isDir) throws IOException {
        if (name == null || name.isEmpty() || name.length() > MAX_ARCHIVE_PATH_LEN || name.startsWith("/") || name.startsWith("\\")
                || name.contains("\\") || name.contains(":") || name.indexOf('\0') >= 0) {
            throw new IOException("备份包含非法或过长路径：" + name);
        }
        String trimmed = isDir && name.endsWith("/") ? name.substring(0, name.length() - 1) : name;
        if (trimmed.isEmpty()) throw new IOException("备份包含非法目录名：" + name);
        String[] parts = trimmed.split("/", -1);
        if (parts.length > MAX_ARCHIVE_DEPTH) {
            throw new IOException("备份目录层级超出深度限制 (" + MAX_ARCHIVE_DEPTH + ")：" + name);
        }
        for (String p : parts) {
            validatePathSegment(p, name);
        }
        if (!isDir && parts.length < 2) {
            throw new IOException("备份根条目必须是世界子目录：" + name);
        }
        return parts;
    }

    private static void validatePathSegment(String seg, String context) throws IOException {
        if (seg == null || seg.isEmpty() || seg.equals(".") || seg.equals("..")
                || seg.endsWith(".") || seg.endsWith(" ")) {
            throw new IOException("备份包含非法路径段：" + context);
        }
        for (int i = 0; i < seg.length(); i++) {
            char c = seg.charAt(i);
            if (c < 0x20 || c == 0x7F || "<>\"|?*:\\/".indexOf(c) >= 0) {
                throw new IOException("备份包含非法文件名字符：" + context);
            }
        }
        String upper = seg.toUpperCase(Locale.ROOT);
        int dot = upper.indexOf('.');
        String stem = dot >= 0 ? upper.substring(0, dot) : upper;
        if (WINDOWS_RESERVED_DEVICES.contains(stem)) {
            throw new IOException("备份包含 Windows 保留设备名：" + context);
        }
    }

    private static void registerArchivePath(String[] parts, boolean isDir, String rawName,
                                            Set<String> seenFilesFolded, Set<String> seenDirsFolded) throws IOException {
        StringBuilder prefix = new StringBuilder();
        for (int i = 0; i < parts.length; i++) {
            if (i > 0) prefix.append('/');
            prefix.append(parts[i].toLowerCase(Locale.ROOT));
            String folded = prefix.toString();
            boolean leaf = (i == parts.length - 1);
            if (!leaf || isDir) {
                if (seenFilesFolded.contains(folded)) {
                    throw new IOException("备份包含重复或大小写冲突路径：" + rawName);
                }
                seenDirsFolded.add(folded);
            } else {
                if (seenDirsFolded.contains(folded) || !seenFilesFolded.add(folded)) {
                    throw new IOException("备份包含重复或大小写冲突路径：" + rawName);
                }
            }
        }
    }

    private static void registerTopDir(String top, Set<String> topDirs, Map<String, String> topDirsFolded) throws IOException {
        String folded = top.toLowerCase(Locale.ROOT);
        String prev = topDirsFolded.putIfAbsent(folded, top);
        if (prev != null && !prev.equals(top)) {
            throw new IOException("备份包含大小写冲突的顶级目录：" + prev + " 与 " + top);
        }
        topDirs.add(top);
    }

    static void validateWorldDirName(String name, String source) throws IOException {
        if (name == null || name.isBlank() || name.length() > 100) {
            throw new IOException(source + "无效：" + name);
        }
        validatePathSegment(name, source + " " + name);
        if (RESERVED_NON_WORLD_DIRS.contains(name.toLowerCase(Locale.ROOT))) {
            throw new IOException(source + "不允许指向非世界目录「" + name + "」");
        }
    }

    private static void pruneOld(Data data, UUID id) throws IOException {
        int retention = InstanceConfig.readOps(data.instance(id)).backupRetention();
        if (retention <= 0) return;
        var all = list(data, id);
        if (all.size() <= retention) return;
        Path backupsDir = data.instance(id).resolve("backups");
        Path journalFile = data.instance(id).resolve(JOURNAL_FILE);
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
            if (!tryDeleteUnprotected(file, backupsDir.resolve(entry.file() + ".json"), journalFile)) {
                continue;
            }
        }
    }

    private static boolean tryDeleteUnprotected(Path target, Path metaTarget, Path journalFile) throws IOException {
        Path norm = target.toAbsolutePath().normalize();
        ArchiveSlot slot = pinSlot(norm);
        try {
            synchronized (slot) {
                if (slot.activeRestores > 0 || slot.deletePending) {
                    return false;
                }
                if (journalFile != null && Files.isRegularFile(journalFile, LinkOption.NOFOLLOW_LINKS)) {
                    try {
                        RestoreJournal journal = Data.read(journalFile, RestoreJournal.class);
                        if (norm.getFileName().toString().equals(journal.backupFile())) {
                            return false;
                        }
                    } catch (IOException ignored) {
                        return false;
                    }
                }
                slot.deletePending = true;
                try {
                    Files.deleteIfExists(norm);
                    Files.deleteIfExists(metaTarget);
                    return true;
                } finally {
                    slot.deletePending = false;
                }
            }
        } finally {
            unpinSlot(norm, slot);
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
        validateWorldDirName(level, "server.properties level-name");
        return level;
    }

    private static void validateBackupName(String filename) throws IOException {
        if (filename == null || !filename.matches("[A-Za-z0-9._-]+\\.zip") || filename.startsWith(".")) {
            throw new IOException("非法备份文件名");
        }
    }
}
