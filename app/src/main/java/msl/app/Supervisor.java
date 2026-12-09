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
    private volatile boolean worldReady;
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
            try (var rpc = new LocalRpc(identity(instance.id()), this::handle)) {
                Data.write(guard, Map.of("instance", instance.id(), "server", server.toRealPath().toString(),
                        "stage", "launching"));
                try {
                    Path launch = Installation.launcher(server, instance);
                    var command = new ArrayList<>(List.of(javaPath, "-Dmsl.instance=" + instance.id(), "-Xmx" + instance.memoryMiB() + "M"));
                    if (launch.getFileName().toString().endsWith("_args.txt")) command.add("@" + launch);
                    else command.addAll(List.of("-jar", launch.toString()));
                    command.add("nogui");
                    process = new ProcessBuilder(command)
                            .directory(server.toFile()).redirectErrorStream(true).start();
                } catch (IOException failure) {
                    Files.delete(guard);
                    throw failure;
                }
                try {
                    Data.write(guard, Map.of("instance", instance.id(), "server", server.toRealPath().toString(),
                            "pid", process.pid(), "started", process.info().startInstant().map(Instant::toString).orElse("unavailable")));
                    input = process.outputWriter(StandardCharsets.UTF_8);
                    rpc.publish(dir.resolve("control.json"));
                    pump();
                    int exitCode = process.waitFor();
                    Data.write(result, Map.of("code", exitCode, "expected", stopping && exitCode == 0));
                    Files.delete(guard);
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
        String address = Lan.validate(settings.getProperty("server-ip"));
        if (!Integer.toString(instance.port()).equals(settings.getProperty("server-port"))
                || !"true".equals(settings.getProperty("online-mode"))
                || !"false".equals(settings.getProperty("enable-rcon"))
                || !"false".equals(settings.getProperty("enable-query"))
                || !"false".equals(settings.getProperty("management-server-enabled", "false"))) {
            throw new IOException("Server port, loopback binding, authentication or remote management settings were changed");
        }
        try (var socket = new ServerSocket()) {
            socket.bind(new InetSocketAddress(address, instance.port()));
        } catch (BindException e) {
            throw new IOException("Game port is in use: " + instance.port(), e);
        }
        if (java.lang.management.ManagementFactory.getOperatingSystemMXBean() instanceof com.sun.management.OperatingSystemMXBean os
                && os.getFreeMemorySize() < (long) instance.memoryMiB() * 1024 * 1024) {
            throw new IOException("Available RAM is below the configured maximum heap");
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
            return SakuraSession.Game.UNAVAILABLE;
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
                    var status = MinecraftStatus.query(gameAddress, instance.port());
                    yield Map.of("state", "RUNNING", "game", status, "address", gameAddress + ":" + instance.port());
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
                    send(command);
                }
                yield "Command sent";
            }
            case "stop" -> {
                synchronized (this) {
                    if (!stopping && process.isAlive()) {
                        stopSakura();
                        send("say [MSL] Server is shutting down.");
                        send("stop");
                        stopping = true;
                    }
                }
                if (!process.waitFor(120, TimeUnit.SECONDS))
                    throw new IOException("Still stopping after 120 seconds. Retry to continue waiting.");
                if (process.exitValue() != 0) throw new IOException("Server exited with code " + process.exitValue());
                yield "Server stopped";
            }
            default -> throw new IOException("Unknown supervisor operation");
        };
    }

    private void send(String command) throws IOException {
        input.write(command);
        input.newLine();
        input.flush();
    }

    static String identity(UUID id) { return "supervisor:" + id; }
}
