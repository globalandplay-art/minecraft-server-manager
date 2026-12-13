package msl.app;

import com.fasterxml.jackson.databind.JsonNode;
import msl.core.*;
import java.io.*;
import java.time.Instant;
import java.nio.channels.FileChannel;
import java.nio.file.*;
import java.util.*;
import java.util.concurrent.CountDownLatch;
import java.util.concurrent.Executors;
import java.util.concurrent.TimeUnit;

final class Daemon {
    private final Data data;
    private final CountDownLatch exit = new CountDownLatch(1);
    private final Object sakuraChanges = new Object();
    private final Object mutations = new Object();
    private final TaskManager tasks = new TaskManager();
    private final Map<UUID, Long> lastAutoBackupMillis = new java.util.concurrent.ConcurrentHashMap<>();
    private volatile boolean shuttingDown;
    private static final Set<String> ASYNC_MUTATION_OPS = Set.of(
            "install-async", "switch-version-async", "import-copy-async", "resources-install-async",
            "import-mrpack-async", "backup-create-async", "backup-restore-async", "backup-delete",
            "install-sakura-client-async"
    );

    Daemon(Data data) { this.data = data; }

    void run() throws Exception {
        Path endpoint = data.root.resolve("daemon.control");
        try (var channel = FileChannel.open(data.root.resolve("daemon.lock"), StandardOpenOption.CREATE,
                StandardOpenOption.WRITE, LinkOption.NOFOLLOW_LINKS);
             var lock = channel.tryLock()) {
            if (lock == null) throw new IOException("Daemon already running");
            Backups.reconcileAllPendingRestores(data);
            var reaper = Executors.newSingleThreadScheduledExecutor(Thread.ofPlatform().daemon().factory());
            try (var rpc = new LocalRpc(identity(data), this::handle)) {
                rpc.publish(endpoint);
                reaper.scheduleWithFixedDelay(this::recoverOrphanTunnels, 0, 5, TimeUnit.SECONDS);
                reaper.scheduleWithFixedDelay(this::runScheduledBackups, 15, 30, TimeUnit.SECONDS);
                exit.await();
            } finally {
                tasks.shutdownGracefully(java.time.Duration.ofSeconds(10));
                reaper.shutdownNow();
                Files.deleteIfExists(endpoint);
            }
        }
    }

    private void recoverOrphanTunnels() {
        try {
            for (var instance : data.list()) {
                try {
                    TunnelProcess.recoverIfUnowned(data.instance(instance.id()));
                } catch (IOException | RuntimeException ignored) {
                    // Keep the marker for the explicit recovery command when identity cannot be verified.
                }
            }
        } catch (IOException ignored) {
            // A later scan can retry data directory errors.
        }
    }

    void runScheduledBackups() {
        runScheduledBackups(System.currentTimeMillis());
    }

    void runScheduledBackups(long nowMillis) {
        if (shuttingDown) return;
        try {
            for (var instance : data.list()) {
                if (shuttingDown) return;
                UUID id = instance.id();
                Path dir = data.instance(id);
                var ops = InstanceConfig.readOps(dir);
                if (!ops.autoBackupEnabled()) {
                    lastAutoBackupMillis.remove(id);
                    continue;
                }
                long intervalMs = ops.autoBackupIntervalMinutes() * 60_000L;
                long anchor = lastAutoBackupMillis.computeIfAbsent(id, k -> latestBackupMillis(id, nowMillis));
                if (nowMillis - anchor >= intervalMs) {
                    lastAutoBackupMillis.put(id, nowMillis);
                    try {
                        tasks.submitUnique("backup-create:" + id, "backup", "定时备份 " + instance.name(),
                                reporter -> Backups.create(data, id, "定时自动备份", reporter));
                    } catch (RuntimeException ignored) {
                    }
                }
            }
        } catch (IOException ignored) {
        }
    }

    private long latestBackupMillis(UUID id, long fallbackNow) {
        try {
            var list = Backups.list(data, id);
            if (!list.isEmpty()) {
                return Instant.parse(list.getFirst().createdAt()).toEpochMilli();
            }
        } catch (Exception ignored) {
        }
        return fallbackNow;
    }

    private Map<String, Object> backupPolicyMap(UUID id, InstanceConfig.Ops ops) {
        long now = System.currentTimeMillis();
        String nextAt = "";
        if (ops.autoBackupEnabled()) {
            long anchor = lastAutoBackupMillis.computeIfAbsent(id, k -> latestBackupMillis(id, now));
            long nextMs = anchor + ops.autoBackupIntervalMinutes() * 60_000L;
            if (nextMs < now) nextMs = now;
            nextAt = Instant.ofEpochMilli(nextMs).toString();
        }
        return Map.of(
                "backupRetention", ops.backupRetention(),
                "autoBackupEnabled", ops.autoBackupEnabled(),
                "autoBackupIntervalMinutes", ops.autoBackupIntervalMinutes(),
                "nextBackupAt", nextAt
        );
    }

    Object handle(List<String> args) throws Exception {
        if (shuttingDown && ASYNC_MUTATION_OPS.contains(args.getFirst())) {
            throw new IOException("Daemon is shutting down");
        }
        try {
            return handleCommand(args);
        } catch (java.util.concurrent.RejectedExecutionException e) {
            throw new IOException("Daemon is shutting down", e);
        }
    }

    private Object handleCommand(List<String> args) throws Exception {
        return switch (args.getFirst()) {
            case "ping" -> "MSL";
            case "lan-addresses" -> Lan.addresses();
            case "network-addresses" -> Lan.discover();
            case "runtimes" -> new Installation(data).runtime().listInstalled();
            case "tasks" -> tasks.list();
            case "task" -> {
                if (args.size() != 2) throw new IOException("Usage: task TASK_ID");
                yield tasks.get(args.get(1));
            }
            case "task-cancel" -> {
                if (args.size() != 2) throw new IOException("Usage: task-cancel TASK_ID");
                yield tasks.cancel(args.get(1));
            }
            case "install-async" -> {
                if (shuttingDown) throw new IOException("Daemon is shutting down");
                if (args.size() != 8) throw new IOException("Usage: install-async KIND NAME VERSION PORT MEMORY JAVA EULA");
                String kind = args.get(1), name = args.get(2), version = args.get(3);
                int port = parseValidatedPort(args.get(4));
                int memory = parseValidatedMemory(args.get(5));
                validateInstanceNameForRpc(name);
                String java = "auto".equals(args.get(6)) ? "" : args.get(6);
                if (!Set.of("--accept-eula", "--review-eula").contains(args.get(7))) throw new IOException("Specify EULA choice");
                boolean acceptEula = "--accept-eula".equals(args.get(7));
                String dedupKey = "install:" + kind + ":" + name + ":" + version + ":" + port;
                yield tasks.submitUnique(dedupKey, "install", "安装 " + name + " (" + kind + " " + version + ")", reporter ->
                        new Installation(data).install(kind, name, version, port, memory, java, acceptEula, reporter::update));
            }
            case "switch-version-async" -> {
                if (shuttingDown) throw new IOException("Daemon is shutting down");
                if (args.size() < 4 || args.size() > 5) throw new IOException("Usage: switch-version-async UUID KIND VERSION [JAVA]");
                UUID id = id(args);
                String kind = args.get(2), version = args.get(3);
                String java = args.size() == 5 && !"auto".equals(args.get(4)) ? args.get(4) : "";
                var inst = data.require(id);
                var st = status(id);
                if (st instanceof Map<?, ?> map && Set.of("RUNNING", "STARTING", "STOPPING").contains(String.valueOf(map.get("state")))) {
                    throw new IOException("请先停止服务器后再更换版本");
                }
                yield tasks.submitUnique("switch-version:" + id, "switch-version", "更换版本 " + inst.name() + " (" + kind + " " + version + ")", reporter ->
                        new Installation(data).switchVersion(id, kind, version, java, reporter::update));
            }
            case "import-copy-async" -> {
                if (shuttingDown) throw new IOException("Daemon is shutting down");
                if (args.size() != 7 || !"--trusted-stopped".equals(args.get(6)))
                    throw new IOException("Confirm the source server is stopped and trusted using --trusted-stopped");
                Path src = Path.of(args.get(1));
                String name = args.get(2);
                int port = parseValidatedPort(args.get(3));
                int memory = parseValidatedMemory(args.get(4));
                validateInstanceNameForRpc(name);
                int major;
                try {
                    major = Integer.parseInt(args.get(5));
                } catch (NumberFormatException e) {
                    throw new IOException("Java 主版本必须为整数");
                }
                yield tasks.submitUnique("import-copy:" + name + ":" + port, "import", "导入实例 " + name, reporter -> {
                    reporter.update(0.2, "正在校验并复制服务端目录…");
                    var created = new Installation(data).importCopy(src, name, port, memory, major);
                    reporter.update(1.0, "导入完成");
                    return created;
                });
            }
            case "resources-install-async" -> {
                if (shuttingDown) throw new IOException("Daemon is shutting down");
                if (args.size() < 6 || args.size() > 7) throw new IOException("Usage: resources-install-async UUID TYPE PROJECT VERSION CONFIRM [--with-deps]");
                var installArgs = new ArrayList<String>();
                installArgs.add("resources-install");
                installArgs.addAll(args.subList(1, args.size()));
                String dedupKey = "resource-install:" + args.get(1) + ":" + args.get(3) + ":" + args.get(4);
                yield tasks.submitUnique(dedupKey, "resource", "安装资源 " + args.get(3), reporter -> {
                    reporter.update(0.2, "正在从 Modrinth 校验并下载…");
                    Object result = Resources.manage(data, installArgs);
                    reporter.update(1.0, "安装完成");
                    return result;
                });
            }
            case "inspect-mrpack" -> {
                if (args.size() != 2) throw new IOException("Usage: inspect-mrpack FILE");
                yield Modpack.inspect(Path.of(args.get(1)));
            }
            case "import-mrpack-async" -> {
                if (shuttingDown) throw new IOException("Daemon is shutting down");
                if (args.size() != 7) throw new IOException("Usage: import-mrpack-async FILE NAME PORT MEMORY JAVA EULA");
                Path file = Path.of(args.get(1));
                String name = args.get(2);
                int port = parseValidatedPort(args.get(3));
                int memory = parseValidatedMemory(args.get(4));
                validateInstanceNameForRpc(name);
                String java = "auto".equals(args.get(5)) ? "" : args.get(5);
                if (!Set.of("--accept-eula", "--review-eula").contains(args.get(6))) throw new IOException("Specify EULA choice");
                boolean acceptEula = "--accept-eula".equals(args.get(6));
                yield tasks.submitUnique("import-mrpack:" + name + ":" + port, "modpack", "导入整合包 " + name, reporter ->
                        Modpack.importMrpack(data, file, name, port, memory, java, acceptEula, reporter::update));
            }
            case "backup-list" -> Backups.list(data, id(args));
            case "backup-restore-preview" -> {
                if (args.size() != 3) throw new IOException("Usage: backup-restore-preview UUID BACKUP_FILE");
                yield Backups.previewRestore(data, id(args), args.get(2));
            }
            case "backup-create-async" -> {
                if (shuttingDown) throw new IOException("Daemon is shutting down");
                UUID id = id(args);
                String note = args.size() >= 3 ? args.get(2) : "";
                var inst = data.require(id);
                yield tasks.submitUnique("backup-create:" + id, "backup", "备份世界 " + inst.name(), reporter -> Backups.create(data, id, note, reporter));
            }
            case "backup-restore-async" -> {
                if (shuttingDown) throw new IOException("Daemon is shutting down");
                if (args.size() < 3 || args.size() > 4) {
                    throw new IOException("Usage: backup-restore-async UUID BACKUP_FILE [EXPECTED_FINGERPRINT]");
                }
                UUID id = id(args);
                String file = args.get(2);
                String expectedFp = args.size() == 4 ? args.get(3) : null;
                var inst = data.require(id);
                var guard = Backups.acquireRestoreProtection(data, id, file);
                try {
                    if (expectedFp != null && !expectedFp.isBlank()) {
                        var preview = Backups.previewRestore(data, id, file);
                        if (!preview.resolvable()) {
                            throw new IOException(preview.reason());
                        }
                        if (!expectedFp.equals(preview.fingerprint())) {
                            throw new IOException("归档文件或恢复目标范围在确认后已发生变化，请刷新后重新确认");
                        }
                    }
                    yield tasks.submitUnique("backup-restore:" + id + ":" + file, "restore", "恢复备份 " + inst.name(),
                            reporter -> Backups.restoreWithProtectionHeld(data, id, file, expectedFp, reporter),
                            guard);
                } catch (IOException | RuntimeException | Error e) {
                    guard.close();
                    throw e;
                }
            }
            case "backup-delete" -> {
                if (args.size() != 3) throw new IOException("Usage: backup-delete UUID BACKUP_FILE");
                yield Backups.delete(data, id(args), args.get(2));
            }
            case "backup-policy-get" -> {
                UUID id = id(args);
                data.require(id);
                yield backupPolicyMap(id, InstanceConfig.readOps(data.instance(id)));
            }
            case "backup-policy-save" -> {
                if (args.size() != 5) {
                    throw new IOException("Usage: backup-policy-save UUID RETENTION ENABLED INTERVAL_MIN");
                }
                UUID id = id(args);
                int retention = Integer.parseInt(args.get(2));
                boolean enabled = Boolean.parseBoolean(args.get(3));
                int interval = Integer.parseInt(args.get(4));
                var next = InstanceConfig.saveBackupPolicy(data, id, retention, enabled, interval);
                if (enabled) {
                    lastAutoBackupMillis.put(id, System.currentTimeMillis());
                } else {
                    lastAutoBackupMillis.remove(id);
                }
                yield backupPolicyMap(id, next);
            }
            case "players-get" -> PlayerManagement.snapshot(data,id(args));
            case "world-check" -> {
                Path world = PlayerManagement.world(data,id(args),args.get(2));
                yield Map.of("exists",Files.isDirectory(world, LinkOption.NOFOLLOW_LINKS),"path",world.toString());
            }
            case "config-get" -> InstanceConfig.read(data, id(args));
            case "resources-updates" -> Resources.manage(data, args);
            case "modrinth-search" -> {
                if (args.size() != 4) throw new IOException("Usage: modrinth-search QUERY GAME_VERSION LOADER");
                yield new Modrinth(new Downloads(data.root.resolve("cache"))).search(args.get(1), args.get(2), args.get(3));
            }
            case "modrinth-versions" -> {
                if (args.size() != 4) throw new IOException("Usage: modrinth-versions PROJECT GAME_VERSION LOADER");
                Set<String> loaders = "paper".equals(args.get(3))
                        ? Set.of("paper", "spigot", "bukkit") : Set.of(args.get(3));
                yield new Modrinth(new Downloads(data.root.resolve("cache"))).versions(args.get(1), args.get(2), loaders);
            }
            case "sakura-vault-status" -> Map.of("saved", Files.isRegularFile(data.root.resolve("credentials/sakurafrp.vault"), LinkOption.NOFOLLOW_LINKS));
            case "sakura-vault-clear" -> {
                new CredentialVault(data).clear("SakuraFrp");
                yield "已清除本地保存的 SakuraFrp 凭据";
            }
            case "sakura-manage" -> {
                if (args.size() != 5 || shuttingDown) throw new IOException("无法管理隧道");
                var instance = data.require(id(args));
                var form = Data.JSON.readTree(args.get(4));
                char[] secret = args.get(3).toCharArray(), key = null;
                try {
                    key = switch (args.get(2)) {
                        case "vault" -> new CredentialVault(data).load("SakuraFrp", secret);
                        case "key" -> secret;
                        default -> throw new IOException("请选择凭据");
                    };
                    synchronized (sakuraChanges) {
                        if (Set.of("edit","delete","move").contains(form.path("op").asText())) {
                            for (var owner : data.list()) {
                                var bound = tunnelBinding(owner.id());
                                if (bound != null && "SakuraFrp".equals(bound.path("provider").asText())
                                    && bound.path("id").asText().equals(form.path("id").asText()))
                                    yield Map.of("bound",true);
                            }
                        }
                        yield SakuraManager.run(key, instance.port(), form);
                    }
                } finally {
                    Arrays.fill(secret, (char)0);
                    if (key != null) Arrays.fill(key, (char)0);
                }
            }
            case "sakura-query" -> {
                if (args.size() < 2 || args.size() > 3) throw new IOException("Usage: sakura-query KEY [VAULT_PASSWORD]");
                char[] key = args.get(1).toCharArray();
                try {
                    var inv = NetworkProvider.sakura().inventory(key);
                    if (args.size() == 3 && !args.get(2).isEmpty()) {
                        char[] pwd = args.get(2).toCharArray();
                        try { new CredentialVault(data).save("SakuraFrp", key, pwd); }
                        finally { Arrays.fill(pwd, '\0'); }
                    }
                    yield inv;
                } finally {
                    Arrays.fill(key, '\0');
                }
            }
            case "sakura-unlock" -> {
                if (args.size() != 2) throw new IOException("Usage: sakura-unlock VAULT_PASSWORD");
                char[] pwd = args.get(1).toCharArray();
                char[] key = null;
                try {
                    key = new CredentialVault(data).load("SakuraFrp", pwd);
                    yield NetworkProvider.sakura().inventory(key);
                } finally {
                    Arrays.fill(pwd, '\0');
                    if (key != null) Arrays.fill(key, '\0');
                }
            }
            case "install-sakura-client-async" -> tasks.submitUnique("sakura-client-install", "client", "部署 SakuraFrp 官方客户端", reporter -> {
                reporter.update(0.05, "正在检查或下载 SakuraFrp 客户端…");
                Path installed = SakuraClient.install(data, (done, total, detail) -> {
                    double p = total > 0 ? Math.min(0.95, 0.05 + 0.90 * ((double) done / total)) : -1.0;
                    reporter.update(p, detail);
                });
                reporter.update(1.0, "客户端已部署：" + installed.getFileName());
                return installed.toString();
            });
            case "probe" -> {
                if (args.size() != 3) throw new IOException("Usage: probe HOST PORT");
                yield MinecraftStatus.query(args.get(1), Integer.parseInt(args.get(2)));
            }
            case "versions" -> new Installation(data).provider(args.size() == 2 ? args.get(1) : "vanilla").versions();
            case "vanilla-catalog" -> new Installation(data).vanillaCatalog();
            case "list" -> {
                var instances = new ArrayList<Map<String, Object>>();
                for (var instance : data.list()) {
                    var entry = new LinkedHashMap<String, Object>();
                    entry.put("instance", instance);
                    entry.put("status", status(instance.id()));
                    entry.put("eula", eulaAccepted(instance.id()));
                    entry.put("serverIp", currentServerIp(instance.id()));
                    entry.put("levelName", Backups.currentWorldName(data, instance.id()));
                    var binding = tunnelBinding(instance.id());
                    if (binding != null) entry.put("tunnel", binding);
                    instances.add(entry);
                }
                yield instances;
            }
            case "status" -> status(id(args));
            case "sakura-status" -> {
                UUID id = id(args);
                data.require(id);
                if (!Files.exists(data.instance(id).resolve("active.json"), LinkOption.NOFOLLOW_LINKS))
                    yield Map.of("client", "STOPPED", "reachability", "UNVERIFIED");
                yield control(id, List.of("sakura-status"), 5000);
            }
            case "logs" -> logs(id(args));
            case "resources-list", "resources-info", "resources-install", "resources-update", "resources-rollback",
                    "resources-import", "resources-disable", "resources-enable", "resources-remove",
                    "player-change", "config-save", "sakura-arm", "sakura-arm-vault", "sakura-stop", "tunnel-bind-new", "tunnel-bind", "tunnel-unbind", "import-copy", "recover",
                    "install", "install-paper", "install-fabric", "install-forge", "install-neoforge", "accept-eula",
                    "bind-game", "start", "stop", "restart", "start-all", "stop-all", "command", "shutdown" -> {
                synchronized (mutations) {
                    if (shuttingDown) throw new IOException("Daemon is shutting down");
                    yield mutate(args);
                }
            }
            default -> throw new IOException("Unknown command: " + args.getFirst());
        };
    }

    private Object mutate(List<String> args) throws Exception {
        return switch (args.getFirst()) {
            case "install", "install-paper", "install-fabric", "install-forge", "install-neoforge" -> {
                if (args.size() != 7) throw new IOException("Invalid install arguments");
                String kind = args.getFirst().equals("install") ? "vanilla" : args.getFirst().substring("install-".length());
                if (!Set.of("--accept-eula", "--review-eula").contains(args.get(6))) throw new IOException("Specify EULA choice");
                yield new Installation(data).install(kind, args.get(1), args.get(2), Integer.parseInt(args.get(3)),
                        Integer.parseInt(args.get(4)), args.get(5), "--accept-eula".equals(args.get(6)));
            }
            case "accept-eula" -> {
                UUID id = id(args);
                data.require(id);
                Path dir = data.instance(id);
                if (Files.exists(dir.resolve("active.json"), LinkOption.NOFOLLOW_LINKS))
                    throw new IOException("Cannot change EULA state for an active instance");
                Path server = dir.resolve("server");
                if (!Files.isDirectory(server, LinkOption.NOFOLLOW_LINKS)) throw new IOException("Missing server directory");
                Data.atomic(server.resolve("eula.txt"), "eula=true\n".getBytes(java.nio.charset.StandardCharsets.US_ASCII));
                yield "Minecraft EULA acceptance recorded";
            }
            case "bind-game" -> {
                UUID id = id(args);
                data.require(id);
                if (args.size() != 3) throw new IOException("Usage: bind-game UUID ADDRESS_OR_ALL");
                Path dir = data.instance(id);
                if (Files.exists(dir.resolve("active.json"), LinkOption.NOFOLLOW_LINKS))
                    throw new IOException("Stop the server before changing the game address");
                Path server = dir.resolve("server");
                if (!Files.isDirectory(server, LinkOption.NOFOLLOW_LINKS)) throw new IOException("Missing server directory");
                Path settingsFile = server.resolve("server.properties");
                Properties settings = new Properties();
                try (var input = Files.newInputStream(settingsFile, LinkOption.NOFOLLOW_LINKS)) { settings.load(input); }
                String normalized = Lan.normalizeBindTarget(args.get(2));
                settings.setProperty("server-ip", normalized);
                var bytes = new ByteArrayOutputStream();
                settings.store(bytes, "MSL server settings");
                Data.atomic(settingsFile, bytes.toByteArray());
                yield normalized.isEmpty() ? "all" : normalized;
            }
            case "resources-list", "resources-info", "resources-install", "resources-update", "resources-rollback",
                    "resources-import", "resources-disable", "resources-enable", "resources-remove" ->
                    Resources.manage(data, args);
            case "player-change" -> {
                if (args.size()!=5 || !args.get(3).matches("[A-Za-z0-9_]{1,16}")) throw new IOException("玩家名称无效");
                var playerId=id(args);
                String action=args.get(2), name=args.get(3);
                String state=Data.JSON.valueToTree(status(playerId)).path("state").asText();
                if ("RUNNING".equals(state)) {
                    String cmd=switch(action) {
                        case "white+" -> "whitelist add";
                        case "white-" -> "whitelist remove";
                        case "ops+" -> "op";
                        case "ops-" -> "deop";
                        case "ban+" -> "ban";
                        case "ban-" -> "pardon";
                        case "kick" -> "kick";
                        default -> throw new IOException("未知操作");
                    };
                    control(playerId,List.of("command",cmd+" "+name),5000);
                    yield Map.of("pending",true);
                }
                if (!"STOPPED".equals(state) || !action.endsWith("-")) throw new IOException("当前状态不允许该操作");
                PlayerManagement.remove(data,playerId,action.substring(0,action.length()-1),name,args.get(4));
                yield Map.of("pending",false);
            }
            case "config-save" -> {
                if (args.size() != 3) throw new IOException("Usage: config-save UUID JSON");
                yield InstanceConfig.save(data, id(args), args.get(2));
            }
            case "sakura-arm" -> {
                if (args.size() != 3) throw new IOException("Expected an unlocked SakuraFrp key");
                UUID id = id(args);
                data.require(id);
                var binding = tunnelBinding(id);
                if (binding == null || !"SakuraFrp".equals(binding.path("provider").asText())
                        || !binding.path("id").asText().matches("[0-9]+"))
                    throw new IOException("请先绑定有效的 SakuraFrp 隧道");
                yield control(id, List.of("sakura-arm", binding.path("id").asText(), args.get(2)), 10_000);
            }
            case "sakura-arm-vault" -> {
                if (args.size() != 3) throw new IOException("Expected instance UUID and vault password");
                UUID id = id(args);
                data.require(id);
                var binding = tunnelBinding(id);
                if (binding == null || !"SakuraFrp".equals(binding.path("provider").asText())
                        || !binding.path("id").asText().matches("[0-9]+"))
                    throw new IOException("请先绑定有效的 SakuraFrp 隧道");
                char[] pwd = args.get(2).toCharArray();
                char[] key = null;
                try {
                    key = new CredentialVault(data).load("SakuraFrp", pwd);
                    yield control(id, List.of("sakura-arm", binding.path("id").asText(), new String(key)), 10_000);
                } finally {
                    Arrays.fill(pwd, '\0');
                    if (key != null) Arrays.fill(key, '\0');
                }
            }
            case "sakura-stop" -> {
                UUID id = id(args);
                stopSakura(id);
                yield "SakuraFrp stopped";
            }
            case "tunnel-bind-new", "tunnel-bind" -> {
                if (args.size() != 8) throw new IOException("Invalid tunnel binding");
                var instance = data.require(id(args));
                if (!Set.of("SakuraFrp", "OpenFrp").contains(args.get(2)) || !args.get(3).matches("[0-9]+")
                        || !"tcp".equals(args.get(4)) || !"127.0.0.1".equals(args.get(5))
                        || instance.port() != Integer.parseInt(args.get(6))) {
                    throw new IOException("选择映射到当前实例回环端口的 TCP 隧道");
                }
                if (args.getFirst().equals("tunnel-bind-new") &&
                        Files.exists(data.instance(instance.id()).resolve("tunnel-binding.json"), LinkOption.NOFOLLOW_LINKS))
                    throw new IOException("已有绑定，请刷新实例");
                stopSakura(instance.id());
                synchronized (sakuraChanges) {
                    Data.write(data.instance(instance.id()).resolve("tunnel-binding.json"), Map.of(
                        "provider", args.get(2), "id", args.get(3), "remote", args.get(7)));
                }
                yield "绑定已保存 · 公网可达性待验证";
            }
            case "tunnel-unbind" -> {
                var instance = data.require(id(args));
                stopSakura(instance.id());
                Files.deleteIfExists(data.instance(instance.id()).resolve("tunnel-binding.json"));
                yield "本地绑定已解除";
            }
            case "import-copy" -> {
                if (args.size() != 7 || !"--trusted-stopped".equals(args.get(6)))
                    throw new IOException("Confirm the source server is stopped and trusted using --trusted-stopped");
                yield new Installation(data).importCopy(Path.of(args.get(1)), args.get(2), Integer.parseInt(args.get(3)),
                        Integer.parseInt(args.get(4)), Integer.parseInt(args.get(5)));
            }
            case "recover" -> Recovery.recover(data, id(args));
            case "start" -> start(id(args));
            case "stop" -> stop(id(args));
            case "restart" -> {
                UUID id = id(args);
                stop(id);
                yield start(id);
            }
            case "command" -> control(id(args), List.of("command", args.get(2)), 5000);
            case "start-all" -> batch(true);
            case "stop-all" -> batch(false);
            case "shutdown" -> shutdown();
            case "shutdown-status" -> shutdownStatus;
            default -> throw new IOException("Unknown operation");
        };
    }

    private volatile Map<String, Object> shutdownStatus =
            Map.of("phase", "IDLE", "detail", "", "done", 0, "total", 0, "error", "");

    private String batch(boolean launch) throws Exception {
        List<String> failures = new ArrayList<>();
        List<Data.Instance> instances = data.list();
        List<Data.Instance> targets = launch ? instances : instances.stream()
                .filter(inst -> Files.exists(data.instance(inst.id()).resolve("active.json"), LinkOption.NOFOLLOW_LINKS))
                .toList();
        int total = targets.size();
        int done = 0;
        for (var instance : targets) {
            if (!launch && shuttingDown) {
                shutdownStatus = Map.of("phase", "SAVING",
                        "detail", "正在保存并停止 " + instance.name() + " (" + (done + 1) + "/" + Math.max(1, total) + ")…",
                        "done", done, "total", total, "error", "");
            }
            try {
                if (launch) {
                    var current = Data.JSON.valueToTree(status(instance.id())).path("state").asText();
                    if (!Set.of("RUNNING", "STARTING").contains(current)) start(instance.id());
                } else {
                    stop(instance.id());
                    done++;
                    if (shuttingDown) {
                        shutdownStatus = Map.of("phase", "SAVING",
                                "detail", "已安全停止 " + instance.name() + " (" + done + "/" + Math.max(1, total) + ")",
                                "done", done, "total", total, "error", "");
                    }
                }
            } catch (IOException e) {
                failures.add(instance.name() + ": " + e.getMessage());
            }
        }
        if (!failures.isEmpty()) throw new IOException(String.join("\n", failures));
        return launch ? "Start requests handled" : "All servers stopped";
    }

    private Object shutdown() throws Exception {
        if (exit.getCount() == 0) {
            return "MSL stopped";
        }
        shuttingDown = true;
        shutdownStatus = Map.of("phase", "SAVING", "detail", "正在检查并停止运行中的服务端…",
                "done", 0, "total", 0, "error", "");
        try {
            batch(false);
            shutdownStatus = Map.of("phase", "SAVING", "detail", "正在等待后台任务完成取消、清理或回滚…",
                    "done", 0, "total", 0, "error", "");
            TaskManager.ShutdownResult taskShutdown = tasks.shutdownGracefully(java.time.Duration.ofSeconds(15));
            if (!taskShutdown.completed()) {
                String pendingNames = taskShutdown.pendingTasks().stream()
                        .map(s -> s.title() + " [" + s.state() + "]")
                        .limit(5)
                        .collect(java.util.stream.Collectors.joining("、"));
                String msg = "后台仍有 " + taskShutdown.pendingTasks().size()
                        + " 个任务超出安全等待时限未结束（" + pendingNames + "），已保留可恢复事务日志";
                shutdownStatus = Map.of("phase", "FAILED", "detail", "等待后台任务结束超时",
                        "done", 0, "total", 0, "error", msg);
                throw new IOException(msg);
            }
            shutdownStatus = Map.of("phase", "DONE", "detail", "所有服务端及后台任务已安全停止",
                    "done", 0, "total", 0, "error", "");
            exit.countDown();
            return "MSL stopped";
        } catch (Exception e) {
            shuttingDown = false;
            shutdownStatus = Map.of("phase", "FAILED", "detail", "安全关闭失败",
                    "done", 0, "total", 0, "error", Objects.toString(e.getMessage(), "安全关闭失败"));
            throw e;
        }
    }

    private Object start(UUID id) throws Exception {
        data.require(id);
        Path dir = data.instance(id);
        Backups.assertNoPendingRestore(dir);
        if (Files.exists(dir.resolve("active.json"), LinkOption.NOFOLLOW_LINKS))
            throw new IOException("Instance is already active or needs manual ownership recovery");
        try (var ch = FileChannel.open(dir.resolve("supervisor.lock"), StandardOpenOption.CREATE,
                StandardOpenOption.WRITE, LinkOption.NOFOLLOW_LINKS)) {
            java.nio.channels.FileLock probe;
            try {
                probe = ch.tryLock();
            } catch (java.nio.channels.OverlappingFileLockException e) {
                throw new IOException("实例正在执行备份、恢复或版本切换，请稍后再启动", e);
            }
            if (probe == null) {
                throw new IOException("实例正在执行备份、恢复或版本切换，请稍后再启动");
            }
            probe.release();
        }
        Path startup = dir.resolve("supervisor.log");
        Files.deleteIfExists(startup);
        Process launcher = Main.spawn(data, startup, "supervisor", id.toString());
        long deadline = System.nanoTime() + java.util.concurrent.TimeUnit.SECONDS.toNanos(15);
        do {
            if (!launcher.isAlive()) throw new IOException("Supervisor launch failed: " + tail(startup));
            try {
                var endpoint = LocalRpc.readEndpoint(dir.resolve("control.json"), Supervisor.identity(id));
                if (endpoint.pid() == launcher.pid()) {
                    var status = LocalRpc.call(endpoint, List.of("status"), 3000);
                    if (status != null) return status;
                }
            } catch (IOException ignored) {
                // Wait for the new supervisor to publish its endpoint.
            }
            Thread.sleep(100);
        } while (System.nanoTime() < deadline);
        throw new IOException("Supervisor startup is unconfirmed. Check status before retrying.");
    }

    private String stop(UUID id) throws Exception {
        data.require(id);
        Path dir = data.instance(id);
        if (!Files.exists(dir.resolve("active.json"), LinkOption.NOFOLLOW_LINKS)) return "Instance already stopped";
        var endpoint = LocalRpc.readEndpoint(dir.resolve("control.json"), Supervisor.identity(id));
        var result = LocalRpc.call(endpoint, List.of("stop"), 125_000);
        long deadline = System.nanoTime() + java.util.concurrent.TimeUnit.SECONDS.toNanos(10);
        while (endpoint.processMatches() && System.nanoTime() < deadline) Thread.sleep(100);
        if (Files.exists(dir.resolve("active.json"), LinkOption.NOFOLLOW_LINKS))
            throw new IOException("Supervisor finalization is unconfirmed");
        return result.asText();
    }

    private Object status(UUID id) throws IOException {
        var instance = data.require(id);
        Path dir = data.instance(id);
        if (Files.exists(dir.resolve("active.json"), LinkOption.NOFOLLOW_LINKS)) {
            try { return control(id, List.of("status"), 3000); }
            catch (IOException e) { return Map.of("state", "DEGRADED", "detail", "Supervisor unavailable; startup blocked"); }
        }
        if (Backups.hasPendingRestore(dir)) {
            return Map.of("state", "DEGRADED", "detail", "存在未完成的世界恢复事务，请先完成恢复/回退");
        }
        try {
            if (!Files.isRegularFile(Installation.launcher(dir.resolve("server"), instance), LinkOption.NOFOLLOW_LINKS))
                return Map.of("state", "NOT_INSTALLED");
        } catch (IOException e) {
            return Map.of("state", "NOT_INSTALLED", "detail", e.getMessage());
        }
        Path exitFile = dir.resolve("exit.json");
        if (Files.exists(exitFile, LinkOption.NOFOLLOW_LINKS)) {
            var exit = Data.read(exitFile, JsonNode.class);
            if (!exit.path("expected").asBoolean()) return Map.of("state", "CRASHED", "exit", exit);
        }
        return Map.of("state", "STOPPED");
    }

    private void stopSakura(UUID id) throws IOException {
        data.require(id);
        if (Files.exists(data.instance(id).resolve("active.json"), LinkOption.NOFOLLOW_LINKS))
            control(id, List.of("sakura-stop"), 10_000);
    }

    private JsonNode control(UUID id, List<String> args, int timeout) throws IOException {
        data.require(id);
        return LocalRpc.call(data.instance(id).resolve("control.json"), Supervisor.identity(id), args, timeout);
    }

    private String logs(UUID id) throws IOException {
        data.require(id);
        return tail(data.instance(id).resolve("console.log"));
    }

    private static String tail(Path file) throws IOException {
        if (!Files.isRegularFile(file, LinkOption.NOFOLLOW_LINKS)) return "";
        try (var channel = FileChannel.open(file, StandardOpenOption.READ, LinkOption.NOFOLLOW_LINKS)) {
            long offset = Math.max(0, channel.size() - 64 * 1024);
            channel.position(offset);
            byte[] bytes = java.nio.channels.Channels.newInputStream(channel).readNBytes(64 * 1024);
            String text = new String(bytes, java.nio.charset.StandardCharsets.UTF_8);
            int firstLine = text.indexOf('\n');
            return offset > 0 && firstLine >= 0 ? text.substring(firstLine + 1) : text;
        }
    }

    private boolean eulaAccepted(UUID id) {
        Path file = data.instance(id).resolve("server/eula.txt");
        if (!Files.isRegularFile(file, LinkOption.NOFOLLOW_LINKS)) return false;
        try (var input = Files.newInputStream(file, LinkOption.NOFOLLOW_LINKS)) {
            var props = new Properties();
            props.load(input);
            return "true".equals(props.getProperty("eula"));
        } catch (IOException e) {
            return false;
        }
    }

    private String currentServerIp(UUID id) {
        Path file = data.instance(id).resolve("server/server.properties");
        if (!Files.isRegularFile(file, LinkOption.NOFOLLOW_LINKS)) return "127.0.0.1";
        try (var input = Files.newInputStream(file, LinkOption.NOFOLLOW_LINKS)) {
            var props = new Properties();
            props.load(input);
            String value = props.getProperty("server-ip", "127.0.0.1");
            return value == null || value.isBlank() ? "all" : value.trim();
        } catch (IOException e) {
            return "127.0.0.1";
        }
    }

    private JsonNode tunnelBinding(UUID id) {
        Path file = data.instance(id).resolve("tunnel-binding.json");
        if (!Files.isRegularFile(file, LinkOption.NOFOLLOW_LINKS)) return null;
        try {
            return Data.read(file, JsonNode.class);
        } catch (IOException e) {
            return null;
        }
    }

    private static void validateInstanceNameForRpc(String name) throws IOException {
        if (name == null || name.isBlank() || name.length() > 100 || name.codePoints().anyMatch(Character::isISOControl)) {
            throw new IOException("实例名称必须为 1–100 个非控制字符");
        }
    }

    private static int parseValidatedPort(String raw) throws IOException {
        try {
            int port = Integer.parseInt(raw == null ? "" : raw.trim());
            if (port < 1024 || port > 65535) {
                throw new IOException("游戏端口必须为 1024–65535 之间的整数");
            }
            return port;
        } catch (NumberFormatException e) {
            throw new IOException("游戏端口必须为 1024–65535 之间的整数");
        }
    }

    private static int parseValidatedMemory(String raw) throws IOException {
        try {
            int mem = Integer.parseInt(raw == null ? "" : raw.trim());
            if (mem < 512 || mem > 65536) {
                throw new IOException("最大内存必须为 512–65536 MiB 之间的整数");
            }
            return mem;
        } catch (NumberFormatException e) {
            throw new IOException("最大内存必须为 512–65536 MiB 之间的整数");
        }
    }

    private static UUID id(List<String> args) { return UUID.fromString(args.get(1)); }

    static String identity(Data data) { return "daemon:" + data.root; }
}
