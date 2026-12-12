package msl.app;

import com.fasterxml.jackson.databind.JsonNode;
import msl.core.*;
import java.io.*;
import java.nio.channels.FileChannel;
import java.nio.file.*;
import java.util.*;

final class InstanceConfig {
    record Ops(boolean autoRestart, int maxAutoRestarts, int backupRetention,
               boolean autoBackupEnabled, int autoBackupIntervalMinutes) {
        Ops {
            maxAutoRestarts = Math.max(0, Math.min(5, maxAutoRestarts));
            backupRetention = Math.max(1, Math.min(100, backupRetention));
            if (autoBackupIntervalMinutes <= 0) autoBackupIntervalMinutes = 60;
            autoBackupIntervalMinutes = Math.max(5, Math.min(1440, autoBackupIntervalMinutes));
        }

        Ops(boolean autoRestart, int maxAutoRestarts, int backupRetention) {
            this(autoRestart, maxAutoRestarts, backupRetention, false, 60);
        }

        static Ops defaults() { return new Ops(false, 3, 10, false, 60); }
    }

    private static final Object OPS_LOCK = new Object();

    private static final List<String> EDITABLE_PROPS = List.of(
            "motd", "max-players", "gamemode", "difficulty", "pvp", "white-list",
            "spawn-protection", "view-distance", "simulation-distance",
            "level-name", "level-seed", "allow-flight", "hardcore", "online-mode"
    );

    private InstanceConfig() {}

    static Ops readOps(Path instanceDir) {
        Path file = instanceDir.resolve("ops.json");
        if (!Files.isRegularFile(file, LinkOption.NOFOLLOW_LINKS)) return Ops.defaults();
        try {
            return Data.read(file, Ops.class);
        } catch (IOException e) {
            return Ops.defaults();
        }
    }

    static Map<String, Object> read(Data data, UUID id) throws IOException {
        var instance = data.require(id);
        Path dir = data.instance(id);
        Path propsFile = dir.resolve("server/server.properties");
        var props = new Properties();
        if (Files.isRegularFile(propsFile, LinkOption.NOFOLLOW_LINKS)) {
            try (var in = Files.newInputStream(propsFile, LinkOption.NOFOLLOW_LINKS)) { props.load(in); }
        }
        var curated = new LinkedHashMap<String, String>();
        curated.put("motd", props.getProperty("motd", "A Minecraft Server"));
        curated.put("max-players", props.getProperty("max-players", "20"));
        curated.put("gamemode", props.getProperty("gamemode", "survival"));
        curated.put("difficulty", props.getProperty("difficulty", "normal"));
        curated.put("pvp", props.getProperty("pvp", "true"));
        curated.put("white-list", props.getProperty("white-list", "false"));
        curated.put("spawn-protection", props.getProperty("spawn-protection", "16"));
        curated.put("view-distance", props.getProperty("view-distance", "10"));
        curated.put("simulation-distance", props.getProperty("simulation-distance", "10"));
        curated.put("level-name", props.getProperty("level-name", "world"));
        curated.put("level-seed", props.getProperty("level-seed", ""));
        curated.put("allow-flight", props.getProperty("allow-flight", "false"));
        curated.put("hardcore", props.getProperty("hardcore", "false"));
        curated.put("online-mode", props.getProperty("online-mode", "true"));
        String ip = props.getProperty("server-ip", "127.0.0.1");
        curated.put("server-ip", (ip == null || ip.isBlank()) ? "all" : ip.trim());
        curated.put("server-port", props.getProperty("server-port", Integer.toString(instance.port())));
        return Map.of("instance", instance, "properties", curated, "ops", readOps(dir));
    }

    static Ops saveBackupPolicy(Data data, UUID id, int backupRetention, boolean autoBackupEnabled, int autoBackupIntervalMinutes) throws IOException {
        data.require(id);
        Path dir = data.instance(id);
        synchronized (OPS_LOCK) {
            Ops current = readOps(dir);
            Ops next = new Ops(current.autoRestart(), current.maxAutoRestarts(), backupRetention,
                    autoBackupEnabled, autoBackupIntervalMinutes);
            Data.write(dir.resolve("ops.json"), next);
            return next;
        }
    }

    static Map<String, Object> save(Data data, UUID id, String jsonPayload) throws IOException {
        var existing = data.require(id);
        Path dir = data.instance(id);
        try (var channel = FileChannel.open(dir.resolve("supervisor.lock"), StandardOpenOption.CREATE,
                StandardOpenOption.WRITE, LinkOption.NOFOLLOW_LINKS); var lock = channel.tryLock()) {
            if (lock == null || Files.exists(dir.resolve("active.json"), LinkOption.NOFOLLOW_LINKS)) {
                throw new IOException("请先停止服务器后再修改实例配置");
            }
            JsonNode root = Data.JSON.readTree(jsonPayload);
            String name = root.path("name").asText(existing.name()).trim();
            int port = root.path("port").asInt(existing.port());
            int memory = root.path("memoryMiB").asInt(existing.memoryMiB());
            String javaExec = root.path("javaExecutable").asText(existing.javaExecutable());
            if (port != existing.port()) {
                for (var other : data.list()) {
                    if (!other.id().equals(id) && other.port() == port) {
                        throw new IOException("端口 " + port + " 已被实例 " + other.name() + " 占用");
                    }
                }
            }
            var updated = new Data.Instance(existing.id(), name, existing.provider(), existing.version(),
                    existing.javaMajor(), javaExec, port, memory);

            Path propsFile = dir.resolve("server/server.properties");
            var props = new Properties();
            if (Files.isRegularFile(propsFile, LinkOption.NOFOLLOW_LINKS)) {
                try (var in = Files.newInputStream(propsFile, LinkOption.NOFOLLOW_LINKS)) { props.load(in); }
            }
            JsonNode propsNode = root.path("properties");
            if (propsNode.isObject()) {
                for (String key : EDITABLE_PROPS) {
                    if (!propsNode.has(key)) continue;
                    String val = propsNode.get(key).asText("").trim();
                    if (key.equals("level-name")) {
                        Backups.validateWorldDirName(val, "level-name");
                    }
                    if (key.equals("max-players") || key.equals("spawn-protection")
                            || key.equals("view-distance") || key.equals("simulation-distance")) {
                        int n = Integer.parseInt(val);
                        if (n < 0 || n > 1000) throw new IOException(key + " 数值超出合理范围");
                    }
                    props.setProperty(key, val);
                }
                if (propsNode.has("server-ip")) {
                    props.setProperty("server-ip", Lan.normalizeBindTarget(propsNode.get("server-ip").asText("127.0.0.1")));
                }
            }
            props.setProperty("server-port", Integer.toString(port));
            props.setProperty("enable-rcon", "false");
            props.setProperty("enable-query", "false");
            props.setProperty("enable-status", "true");
            props.setProperty("management-server-enabled", "false");
            var propsBytesStream = new ByteArrayOutputStream();
            props.store(propsBytesStream, "MSL server settings");
            byte[] nextPropsBytes = propsBytesStream.toByteArray();

            JsonNode opsNode = root.path("ops");
            Ops nextOps = null;
            if (opsNode.isObject()) {
                var currentOps = readOps(dir);
                nextOps = new Ops(
                        opsNode.path("autoRestart").asBoolean(currentOps.autoRestart()),
                        opsNode.path("maxAutoRestarts").asInt(currentOps.maxAutoRestarts()),
                        opsNode.path("backupRetention").asInt(currentOps.backupRetention()),
                        opsNode.path("autoBackupEnabled").asBoolean(currentOps.autoBackupEnabled()),
                        opsNode.path("autoBackupIntervalMinutes").asInt(currentOps.autoBackupIntervalMinutes()));
            }
            byte[] nextInstanceBytes = Data.JSON.writeValueAsBytes(updated);
            byte[] nextOpsBytes = nextOps != null ? Data.JSON.writeValueAsBytes(nextOps) : null;

            Path instFile = dir.resolve("instance.json");
            Path opsFile = dir.resolve("ops.json");
            return Installation.withPortLock(data, () -> {
                if (updated.port() != existing.port()) {
                    Installation.checkPortExcluding(data, id, updated.port());
                }
                byte[] origProps = Files.isRegularFile(propsFile, LinkOption.NOFOLLOW_LINKS)
                        ? Files.readAllBytes(propsFile) : null;
                byte[] origInst = Files.isRegularFile(instFile, LinkOption.NOFOLLOW_LINKS)
                        ? Files.readAllBytes(instFile) : null;
                byte[] origOps = Files.isRegularFile(opsFile, LinkOption.NOFOLLOW_LINKS)
                        ? Files.readAllBytes(opsFile) : null;
                boolean wroteProps = false;
                boolean wroteInst = false;
                boolean wroteOps = false;
                try {
                    Data.atomic(propsFile, nextPropsBytes);
                    wroteProps = true;
                    Data.atomic(instFile, nextInstanceBytes);
                    wroteInst = true;
                    if (nextOpsBytes != null) {
                        Data.atomic(opsFile, nextOpsBytes);
                        wroteOps = true;
                    }
                    String savedWorld = props.getProperty("level-name", "world").trim();
                    if (!savedWorld.isEmpty()) {
                        Backups.registerTrustedWorld(dir, dir.resolve("server"), savedWorld);
                    }
                    return read(data, id);
                } catch (IOException | RuntimeException | Error e) {
                    if (wroteOps) restoreOrDelete(opsFile, origOps, e);
                    if (wroteInst) restoreOrDelete(instFile, origInst, e);
                    if (wroteProps) restoreOrDelete(propsFile, origProps, e);
                    throw e;
                }
            });
        }
    }

    private static void restoreOrDelete(Path file, byte[] previousBytes, Throwable primaryError) {
        try {
            if (previousBytes != null) {
                Data.atomic(file, previousBytes);
            } else if (Files.isRegularFile(file, LinkOption.NOFOLLOW_LINKS)) {
                Files.deleteIfExists(file);
            }
        } catch (IOException suppressed) {
            primaryError.addSuppressed(suppressed);
        }
    }
}
