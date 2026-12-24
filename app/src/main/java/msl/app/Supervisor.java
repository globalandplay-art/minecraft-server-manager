package msl.app;

import msl.core.*;
import java.io.*;
import java.net.*;
import java.nio.channels.FileChannel;
import java.nio.charset.StandardCharsets;
import java.nio.file.*;
import java.time.Instant;
import java.util.*;
import java.util.concurrent.TimeUnit;

final class Supervisor {
    private final Data data;
    private final Data.Instance instance;
    private final Path dir;
    private volatile Process process;
    private volatile boolean stopping;
    private volatile boolean consoleStopRequested;
    private volatile List<String> testCommand;
    private final Object backoffLock = new Object();
    private final java.util.concurrent.CountDownLatch loopExited = new java.util.concurrent.CountDownLatch(1);

    Supervisor withTestCommand(List<String> command) {
        this.testCommand = List.copyOf(command);
        return this;
    }
    private volatile boolean worldReady;
    private final Object saveFlushLock = new Object();
    private int saveFlushSeq;
    private BufferedWriter input;
    private SakuraSession sakura;
    private String gameAddress;

    Supervisor(Data data, UUID id) throws IOException {
        this.data = data;
        instance = data.require(id);
        dir = data.instance(id);
    }

    void run() throws Exception {
        if (System.getProperty("os.name").startsWith("Linux")
                && new com.sun.security.auth.module.UnixSystem().getUid() == 0) {
            throw new IOException("Run MSL and Minecraft as an unprivileged user");
        }
        var tunnelCleanup = new Thread(this::stopSakura, "msl-sakura-stop");
        Runtime.getRuntime().addShutdownHook(tunnelCleanup);
        try (var channel = FileChannel.open(dir.resolve("supervisor.lock"), StandardOpenOption.CREATE, StandardOpenOption.WRITE,
                LinkOption.NOFOLLOW_LINKS);
             var lock = channel.tryLock()) {
            if (lock == null) throw new IOException("Supervisor already active");
            TunnelProcess.recover(dir);
            Path guard = dir.resolve("active.json");
            if (Files.exists(guard, LinkOption.NOFOLLOW_LINKS))
                throw new IOException("Previous launch has unresolved ownership. Check the server process before recovering.");
            Path server = dir.resolve("server");
            gameAddress = validateServer(server);
            Path java = data.root.resolve(instance.javaExecutable()).toRealPath();
            var javaPath = java.toString();
            var result = dir.resolve("exit.json");
            Files.deleteIfExists(result);
            var ops = InstanceConfig.readOps(dir);
            try (var rpc = new LocalRpc(identity(instance.id()), this::handle)) {
                rpc.publish(dir.resolve("control.json"));
                int autoRestarts = 0;
                try {
                    while (true) {
                        worldReady = false;
                        Data.write(guard, Map.of("instance", instance.id(), "server", server.toRealPath().toString(),
                                "stage", "launching"));
                        long launchNanos = System.nanoTime();
                        try {
                            Path launch = Installation.launcher(server, instance);
                            var command = testCommand != null
                                    ? new ArrayList<>(testCommand)
                                    : new ArrayList<>(List.of(javaPath, "-Dmsl.instance=" + instance.id(), "-Xmx" + instance.memoryMiB() + "M"));
                            if (testCommand == null) {
                                if (launch.getFileName().toString().endsWith("_args.txt")) command.add("@" + launch);
                                else command.addAll(List.of("-jar", launch.toString()));
                                command.add("nogui");
                            }
                            process = new ProcessBuilder(command)
                                    .directory(server.toFile()).redirectErrorStream(true).start();
                        } catch (IOException failure) {
                            Files.deleteIfExists(guard);
                            throw failure;
                        }
                        Data.write(guard, Map.of("instance", instance.id(), "server", server.toRealPath().toString(),
                                "pid", process.pid(), "started", process.info().startInstant().map(Instant::toString).orElse("unavailable")));
                        input = process.outputWriter(StandardCharsets.UTF_8);
                        pump();
                        int exitCode = process.waitFor();
                        long uptimeSeconds = TimeUnit.NANOSECONDS.toSeconds(System.nanoTime() - launchNanos);
                        if (uptimeSeconds >= 300) autoRestarts = 0;
                        if (!stopping && exitCode != 0 && ops.autoRestart() && autoRestarts < ops.maxAutoRestarts()) {
                            autoRestarts++;
                            stopSakura();
                            long waitSec = 5L << Math.min(2, autoRestarts - 1);
                            appendLog("[MSL] 服务端异常退出 (code=" + exitCode + ")，" + waitSec + " 秒后自动重启 ("
                                    + autoRestarts + "/" + ops.maxAutoRestarts() + ")…");
                            synchronized (backoffLock) {
                                long deadline = System.currentTimeMillis() + waitSec * 1000L;
                                while (!stopping) {
                                    long remaining = deadline - System.currentTimeMillis();
                                    if (remaining <= 0) break;
                                    backoffLock.wait(remaining);
                                }
                            }
                            if (stopping) {
                                Data.write(result, Map.of("code", exitCode, "expected", true));
                                Files.deleteIfExists(guard);
                                loopExited.countDown();
                                break;
                            }
                            continue;
                        }
                        Data.write(result, Map.of("code", exitCode, "expected", (stopping || consoleStopRequested) && exitCode == 0));
                        Files.deleteIfExists(guard);
                        loopExited.countDown();
                        break;
                    }
                } finally {
                    try {
                        stopSakura();
                        TunnelProcess.recover(dir);
                    } finally {
                        Files.deleteIfExists(dir.resolve("control.json"));
                    }
                }
            }
        } finally {
            Runtime.getRuntime().removeShutdownHook(tunnelCleanup);
        }
    }

    private String validateServer(Path server) throws IOException {
        if (!Files.isDirectory(server, LinkOption.NOFOLLOW_LINKS)
                || !Files.isRegularFile(Installation.launcher(server, instance), LinkOption.NOFOLLOW_LINKS)) {
            throw new IOException("Server JAR is unavailable");
        }
        Properties eula = properties(server.resolve("eula.txt"));
        if (!"true".equals(eula.getProperty("eula"))) throw new IOException("Minecraft EULA must be accepted");
        var settings = properties(server.resolve("server.properties"));
        String address = Lan.validate(settings.getProperty("server-ip", "127.0.0.1"));
        String onlineMode = settings.getProperty("online-mode", "true");
        if (!Integer.toString(instance.port()).equals(settings.getProperty("server-port"))
                || !Set.of("true", "false").contains(onlineMode)
                || !"false".equals(settings.getProperty("enable-rcon"))
                || !"false".equals(settings.getProperty("enable-query"))
                || !"false".equals(settings.getProperty("management-server-enabled", "false"))) {
            throw new IOException("Server port, binding or remote management settings were changed");
        }
        try (var socket = new ServerSocket()) {
            socket.bind(address.isEmpty() ? new InetSocketAddress(instance.port())
                    : new InetSocketAddress(address, instance.port()));
        } catch (BindException e) {
            throw new IOException("Game port is in use: " + instance.port(), e);
        }
        if (java.lang.management.ManagementFactory.getOperatingSystemMXBean() instanceof com.sun.management.OperatingSystemMXBean os) {
            long requiredBytes = (long) instance.memoryMiB() * 1024 * 1024;
            long freePhysical = Math.max(0L, os.getFreeMemorySize());
            long freeSwap = Math.max(0L, os.getFreeSwapSpaceSize());
            long totalAvailable = (Long.MAX_VALUE - freePhysical < freeSwap) ? Long.MAX_VALUE : (freePhysical + freeSwap);
            if (totalAvailable < requiredBytes) {
                throw new IOException("Available RAM and swap are below the configured maximum heap (" + instance.memoryMiB() + " MiB)");
            }
            if (freePhysical < requiredBytes) {
                try {
                    appendLog("[MSL] 提示：当前空闲物理内存（" + (freePhysical / (1024 * 1024))
                            + " MiB）低于最大堆设置（" + instance.memoryMiB() + " MiB），将依赖系统页面文件/缓存回收。");
                } catch (IOException ignored) { }
            }
        }
        return address;
    }

    private static Properties properties(Path file) throws IOException {
        Properties properties = new Properties();
        try (var reader = Files.newBufferedReader(file, StandardCharsets.ISO_8859_1)) { properties.load(reader); }
        return properties;
    }

    private void pump() throws IOException {
        Path log = dir.resolve("console.log");
        try (var out = Files.newBufferedWriter(log, StandardCharsets.UTF_8, StandardOpenOption.CREATE,
                StandardOpenOption.APPEND, LinkOption.NOFOLLOW_LINKS);
             var reader = process.inputReader(StandardCharsets.UTF_8)) {
            for (String line; (line = reader.readLine()) != null;) {
                if (line.contains("Done (") && line.contains("For help, type")) worldReady = true;
                if (line.contains("Saved the game") || line.contains("Saved the world")) {
                    synchronized (saveFlushLock) {
                        saveFlushSeq++;
                        saveFlushLock.notifyAll();
                    }
                }
                out.write(line);
                out.newLine();
                out.flush();
            }
        }
    }

    private SakuraSession.Game tunnelGame() {
        if (stopping || !process.isAlive() || !"127.0.0.1".equals(gameAddress))
            return SakuraSession.Game.UNAVAILABLE;
        if (!worldReady) return SakuraSession.Game.STARTING;
        try {
            MinecraftStatus.query(gameAddress, instance.port());
            return SakuraSession.Game.READY;
        } catch (IOException e) {
            return (!stopping && process.isAlive())
                    ? SakuraSession.Game.PROBE_FAILED
                    : SakuraSession.Game.UNAVAILABLE;
        }
    }

    private synchronized void stopSakura() {
        if (sakura != null) sakura.close();
    }

    private Object handle(List<String> args) throws Exception {
        return switch (args.getFirst()) {
            case "sakura-arm" -> {
                synchronized (this) {
                    if (tunnelGame() == SakuraSession.Game.UNAVAILABLE)
                        throw new IOException("Start the instance on its loopback game port before enabling a tunnel");
                    if (!args.get(1).matches("[0-9]{1,20}") || !args.get(2).matches("[!-~]{1,4096}"))
                        throw new IOException("Invalid SakuraFrp tunnel or access key");
                    stopSakura();
                    sakura = SakuraSession.open(data, instance, args.get(1), args.get(2).toCharArray(), this::tunnelGame);
                }
                yield "SakuraFrp session armed";
            }
            case "sakura-stop" -> {
                stopSakura();
                yield "SakuraFrp stopped";
            }
            case "sakura-status" -> {
                synchronized (this) {
                    yield Map.of("client", sakura == null ? "STOPPED" : sakura.state(), "reachability", "UNVERIFIED");
                }
            }
            case "status" -> {
                if (!process.isAlive()) yield Map.of("state", "STOPPED");
                if (stopping) yield Map.of("state", "STOPPING");
                if (!worldReady) yield Map.of("state", "STARTING");
                try {
                    var status = MinecraftStatus.query(Lan.probeHost(gameAddress), instance.port());
                    yield Map.of("state", "RUNNING", "game", status,
                            "address", Lan.formatHostPort(gameAddress, instance.port()),
                            "bind", gameAddress.isEmpty() ? "all" : gameAddress);
                } catch (IOException e) {
                    yield Map.of("state", "DEGRADED");
                }
            }
            case "command" -> {
                String command = args.get(1);
                if (command.isBlank() || command.length() > 4096 || command.codePoints().anyMatch(Character::isISOControl))
                    throw new IOException("Expected a single console command");
                synchronized (this) {
                    if (stopping) throw new IOException("Server is stopping");
                    String trimmed = command.trim();
                    if (trimmed.equalsIgnoreCase("stop") || trimmed.trim().equalsIgnoreCase("/stop")) {
                        consoleStopRequested = true;
                    }
                    send(command);
                }
                yield "Command sent";
            }
            case "prepare-backup" -> {
                int seqBefore;
                synchronized (this) {
                    if (stopping || process == null || !process.isAlive()) {
                        throw new IOException("服务器未在运行中");
                    }
                    if (!worldReady) {
                        throw new IOException("服务器正在启动中，请等待世界加载完成后再热备份");
                    }
                    synchronized (saveFlushLock) {
                        seqBefore = saveFlushSeq;
                    }
                    send("save-off");
                    send("save-all flush");
                }
                long deadline = System.currentTimeMillis() + 4_000L;
                synchronized (saveFlushLock) {
                    while (saveFlushSeq == seqBefore && process != null && process.isAlive() && !stopping) {
                        long rem = deadline - System.currentTimeMillis();
                        if (rem <= 0) break;
                        saveFlushLock.wait(rem);
                    }
                }
                if (stopping || process == null || !process.isAlive()) {
                    throw new IOException("服务器正在停止，已中止热备份准备");
                }
                yield "Backup prepared";
            }
            case "finish-backup" -> {
                synchronized (this) {
                    if (!stopping && process != null && process.isAlive()) {
                        send("save-on");
                    }
                }
                yield "Backup finished";
            }
            case "stop" -> {
                boolean wasAlive;
                synchronized (this) {
                    stopping = true;
                    stopSakura();
                    wasAlive = process != null && process.isAlive();
                    if (wasAlive) {
                        send("say [MSL] Server is shutting down.");
                        send("stop");
                    }
                }
                synchronized (backoffLock) {
                    backoffLock.notifyAll();
                }
                if (wasAlive && !process.waitFor(120, TimeUnit.SECONDS))
                    throw new IOException("Still stopping after 120 seconds. Retry to continue waiting.");
                loopExited.await(15, TimeUnit.SECONDS);
                if (wasAlive && process.exitValue() != 0) throw new IOException("Server exited with code " + process.exitValue());
                yield "Server stopped";
            }
            default -> throw new IOException("Unknown supervisor operation");
        };
    }

    private void appendLog(String line) throws IOException {
        Path log = dir.resolve("console.log");
        try (var out = Files.newBufferedWriter(log, StandardCharsets.UTF_8, StandardOpenOption.CREATE,
                StandardOpenOption.APPEND, LinkOption.NOFOLLOW_LINKS)) {
            out.write(line);
            out.newLine();
        }
    }

    private void send(String command) throws IOException {
        input.write(command);
        input.newLine();
        input.flush();
    }

    static String identity(UUID id) { return "supervisor:" + id; }
}
