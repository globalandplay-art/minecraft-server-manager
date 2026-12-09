package msl.app;

import msl.core.Data;
import java.io.*;
import java.nio.channels.FileChannel;
import java.nio.file.*;
import java.time.*;
import java.time.format.DateTimeFormatter;
import java.util.*;
import java.util.zip.*;

final class Backups {
    private static final DateTimeFormatter STAMP = DateTimeFormatter.ofPattern("yyyyMMdd-HHmmss").withZone(ZoneId.systemDefault());
    private static final long MAX_RESTORE_BYTES = 8L * 1024 * 1024 * 1024;
    private static final int MAX_ENTRIES = 100_000;

    record BackupEntry(String file, String createdAt, String worldName, long sizeBytes, String note) {}

    private Backups() {}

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
                        "world", Files.size(file), ""));
            }
        }
        entries.sort(Comparator.comparing(BackupEntry::createdAt).reversed());
        return List.copyOf(entries);
    }

    static BackupEntry create(Data data, UUID id, String note, TaskManager.Reporter reporter) throws IOException {
        data.require(id);
        Path dir = data.instance(id);
        try (var channel = FileChannel.open(dir.resolve("supervisor.lock"), StandardOpenOption.CREATE,
                StandardOpenOption.WRITE, LinkOption.NOFOLLOW_LINKS); var lock = channel.tryLock()) {
            if (lock == null || Files.exists(dir.resolve("active.json"), LinkOption.NOFOLLOW_LINKS)) {
                throw new IOException("请先停止服务器后再创建世界备份，以确保存档一致性");
            }
            return createLocked(data, id, note, reporter);
        }
    }

    private static BackupEntry createLocked(Data data, UUID id, String note, TaskManager.Reporter reporter) throws IOException {
        Path dir = data.instance(id);
        Path server = dir.resolve("server");
        String worldName = readWorldName(server);
        var worldDirs = new ArrayList<Path>();
        for (String candidate : List.of(worldName, worldName + "_nether", worldName + "_the_end")) {
            Path p = server.resolve(candidate);
            if (Files.isDirectory(p, LinkOption.NOFOLLOW_LINKS)) worldDirs.add(p);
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
            for (Path worldDir : worldDirs) {
                try (var walk = Files.walk(worldDir)) {
                    for (Path p : (Iterable<Path>) walk::iterator) {
                        if (Files.isRegularFile(p, LinkOption.NOFOLLOW_LINKS)
                                && !p.getFileName().toString().equals("session.lock")) {
                            files.add(p);
                        }
                    }
                }
            }
            try (var zos = new ZipOutputStream(Files.newOutputStream(tmp))) {
                byte[] buffer = new byte[64 * 1024];
                int done = 0;
                for (Path file : files) {
                    String entryName = server.relativize(file).toString().replace('\\', '/');
                    zos.putNextEntry(new ZipEntry(entryName));
                    try (var in = Files.newInputStream(file, LinkOption.NOFOLLOW_LINKS)) {
                        for (int n; (n = in.read(buffer)) != -1;) zos.write(buffer, 0, n);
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
            var entry = new BackupEntry(filename, Instant.now().toString(), worldName, Files.size(target), cleanNote);
            Data.write(backupsDir.resolve(filename + ".json"), entry);
            pruneOld(data, id);
            if (reporter != null) reporter.update(1.0, "备份完成");
            return entry;
        } finally {
            Files.deleteIfExists(tmp);
        }
    }

    static String restore(Data data, UUID id, String filename, TaskManager.Reporter reporter) throws IOException {
        data.require(id);
        validateBackupName(filename);
        Path dir = data.instance(id);
        try (var channel = FileChannel.open(dir.resolve("supervisor.lock"), StandardOpenOption.CREATE,
                StandardOpenOption.WRITE, LinkOption.NOFOLLOW_LINKS); var lock = channel.tryLock()) {
            if (lock == null || Files.exists(dir.resolve("active.json"), LinkOption.NOFOLLOW_LINKS)) {
                throw new IOException("请先停止服务器后再恢复备份");
            }
            Path backupFile = dir.resolve("backups").resolve(filename);
            if (!Files.isRegularFile(backupFile, LinkOption.NOFOLLOW_LINKS)) {
                throw new IOException("找不到指定的备份文件：" + filename);
            }
            Path server = dir.resolve("server");
            String worldName = readWorldName(server);
            // Always snapshot existing world before destructive restore
            if (Files.isDirectory(server.resolve(worldName), LinkOption.NOFOLLOW_LINKS)) {
                if (reporter != null) reporter.update(0.15, "恢复前正在为当前存档创建保护快照…");
                createLocked(data, id, "恢复前自动快照", null);
            }
            if (reporter != null) reporter.update(0.40, "正在校验并解压目标备份…");
            Path stage = Files.createTempDirectory(dir, ".restore-");
            try {
                Set<String> topDirs = extractSafely(backupFile, stage);
                if (topDirs.isEmpty()) throw new IOException("备份包内不含有效世界目录");
                if (reporter != null) reporter.update(0.80, "正在替换世界目录…");
                for (String top : topDirs) {
                    Path dest = server.resolve(top);
                    if (Files.exists(dest, LinkOption.NOFOLLOW_LINKS)) Data.discardStage(dest);
                    Files.move(stage.resolve(top), dest, StandardCopyOption.ATOMIC_MOVE);
                }
                if (reporter != null) reporter.update(1.0, "世界存档已恢复");
                return "已从 " + filename + " 恢复存档（旧世界已自动备份快照）";
            } finally {
                if (Files.exists(stage)) Data.discardStage(stage);
            }
        }
    }

    static String delete(Data data, UUID id, String filename) throws IOException {
        data.require(id);
        validateBackupName(filename);
        Path backupsDir = data.instance(id).resolve("backups");
        Files.deleteIfExists(backupsDir.resolve(filename));
        Files.deleteIfExists(backupsDir.resolve(filename + ".json"));
        return "已删除备份 " + filename;
    }

    private static Set<String> extractSafely(Path zipPath, Path stage) throws IOException {
        var topDirs = new LinkedHashSet<String>();
        int count = 0;
        long bytes = 0;
        try (var zis = new ZipInputStream(Files.newInputStream(zipPath, LinkOption.NOFOLLOW_LINKS))) {
            byte[] buf = new byte[64 * 1024];
            for (ZipEntry entry; (entry = zis.getNextEntry()) != null;) {
                if (++count > MAX_ENTRIES) throw new IOException("备份条目数超出安全限制");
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
                            if (bytes > MAX_RESTORE_BYTES) throw new IOException("备份解压体积超出限制");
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
        for (int i = retention; i < all.size(); i++) {
            String name = all.get(i).file();
            Files.deleteIfExists(backupsDir.resolve(name));
            Files.deleteIfExists(backupsDir.resolve(name + ".json"));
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
