package msl.app;

import com.fasterxml.jackson.databind.JsonNode;
import msl.core.*;
import java.io.*;
import java.nio.channels.FileChannel;
import java.nio.file.*;
import java.util.*;
import java.util.concurrent.CountDownLatch;
import java.util.concurrent.Executors;
import java.util.concurrent.TimeUnit;

final class Daemon {
    private final Data data;
    private final CountDownLatch exit = new CountDownLatch(1);
    private final Object mutations = new Object();
    private boolean shuttingDown;

    Daemon(Data data) { this.data = data; }

    void run() throws Exception {
        Path endpoint = data.root.resolve("daemon.control");
        try (var channel = FileChannel.open(data.root.resolve("daemon.lock"), StandardOpenOption.CREATE,
                StandardOpenOption.WRITE, LinkOption.NOFOLLOW_LINKS);
             var lock = channel.tryLock()) {
            if (lock == null) throw new IOException("Daemon already running");
            var reaper = Executors.newSingleThreadScheduledExecutor(Thread.ofPlatform().daemon().factory());
            try (var rpc = new LocalRpc(identity(data), this::handle)) {
                rpc.publish(endpoint);
                reaper.scheduleWithFixedDelay(this::recoverOrphanTunnels, 0, 5, TimeUnit.SECONDS);
                exit.await();
            } finally {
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

    private Object handle(List<String> args) throws Exception {
        return switch (args.getFirst()) {
            case "ping" -> "MSL";
            case "lan-addresses" -> Lan.addresses();
            case "versions" -> new Installation(data).provider(args.size() == 2 ? args.get(1) : "vanilla").versions();
            case "list" -> {
                var instances = new ArrayList<Map<String, Object>>();
                for (var instance : data.list()) {
                    instances.add(Map.of("instance", instance, "status", status(instance.id())));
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
            case "resources-list", "resources-info", "resources-install", "resources-import", "resources-disable", "resources-enable", "resources-remove",
                    "sakura-arm", "sakura-stop", "tunnel-bind", "tunnel-unbind", "import-copy", "recover", "install", "install-paper", "install-fabric", "install-forge", "install-neoforge", "accept-eula", "bind-game", "start", "stop", "restart", "start-all", "stop-all", "command", "shutdown" -> {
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
                if (args.size() != 3) throw new IOException("Usage: bind-game UUID PRIVATE_IPV4");
                Path dir = data.instance(id);
                if (Files.exists(dir.resolve("active.json"), LinkOption.NOFOLLOW_LINKS))
                    throw new IOException("Stop the server before changing the game address");
                Path server = dir.resolve("server");
                if (!Files.isDirectory(server, LinkOption.NOFOLLOW_LINKS)) throw new IOException("Missing server directory");
                Path settingsFile = server.resolve("server.properties");
                Properties settings = new Properties();
                try (var input = Files.newInputStream(settingsFile, LinkOption.NOFOLLOW_LINKS)) { settings.load(input); }
                settings.setProperty("server-ip", Lan.validate(args.get(2)));
                var bytes = new ByteArrayOutputStream();
                settings.store(bytes, "MSL server settings");
                Data.atomic(settingsFile, bytes.toByteArray());
                yield settings.getProperty("server-ip");
            }
            case "resources-list", "resources-info", "resources-install", "resources-import", "resources-disable", "resources-enable", "resources-remove" ->
                    Resources.manage(data, args);
            case "sakura-arm" -> {
                if (args.size() != 3) throw new IOException("Expected an unlocked SakuraFrp key");
                UUID id = id(args);
                data.require(id);
                var binding = Data.read(data.instance(id).resolve("tunnel-binding.json"), JsonNode.class);
                if (!"SakuraFrp".equals(binding.path("provider").asText()))
                    throw new IOException("Bind a SakuraFrp tunnel first");
                yield control(id, List.of("sakura-arm", binding.path("id").asText(), args.get(2)), 10_000);
            }
            case "sakura-stop" -> {
                UUID id = id(args);
                stopSakura(id);
                yield "SakuraFrp stopped";
            }
            case "tunnel-bind" -> {
                if (args.size() != 8) throw new IOException("Invalid tunnel binding");
                var instance = data.require(id(args));
                if (!Set.of("SakuraFrp", "OpenFrp").contains(args.get(2)) || !args.get(3).matches("[0-9]+")
                        || !"tcp".equals(args.get(4)) || !"127.0.0.1".equals(args.get(5))
                        || instance.port() != Integer.parseInt(args.get(6))) {
                    throw new IOException("选择映射到当前实例回环端口的 TCP 隧道");
                }
                stopSakura(instance.id());
                Data.write(data.instance(instance.id()).resolve("tunnel-binding.json"), Map.of(
                        "provider", args.get(2), "id", args.get(3), "remote", args.get(7)));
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
            default -> throw new IOException("Unknown operation");
        };
    }

    private String batch(boolean launch) throws Exception {
        List<String> failures = new ArrayList<>();
        for (var instance : data.list()) {
            try {
                if (launch) {
                    var current = Data.JSON.valueToTree(status(instance.id())).path("state").asText();
                    if (!Set.of("RUNNING", "STARTING").contains(current)) start(instance.id());
                } else {
                    stop(instance.id());
                }
            } catch (IOException e) {
                failures.add(instance.name() + ": " + e.getMessage());
            }
        }
        if (!failures.isEmpty()) throw new IOException(String.join("\n", failures));
        return launch ? "Start requests handled" : "All servers stopped";
    }

    private Object shutdown() throws Exception {
        shuttingDown = true;
        try {
            batch(false);
            exit.countDown();
            return "MSL stopped";
        } catch (Exception e) {
            shuttingDown = false;
            throw e;
        }
    }

    private Object start(UUID id) throws Exception {
        data.require(id);
        Path dir = data.instance(id);
        if (Files.exists(dir.resolve("active.json"), LinkOption.NOFOLLOW_LINKS))
            throw new IOException("Instance is already active or needs manual ownership recovery");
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

    private static UUID id(List<String> args) { return UUID.fromString(args.get(1)); }

    static String identity(Data data) { return "daemon:" + data.root; }
}
