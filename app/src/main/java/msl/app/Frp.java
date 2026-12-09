package msl.app;

import msl.core.Data;
import java.io.IOException;
import java.nio.channels.FileChannel;
import java.nio.file.*;
import java.util.*;
import java.util.concurrent.TimeUnit;

final class Frp {
    private Frp() {}

    static void run(Data data, List<String> args) throws Exception {
        if (args.size() != 7) {
            throw new IOException("Usage: frp-run UUID FRPC HOST SERVER_PORT REMOTE_PORT CA_PEM (set MSL_FRP_TOKEN)");
        }
        UUID id = UUID.fromString(args.get(1));
        var instance = data.require(id);
        Path client = Path.of(args.get(2)).toRealPath();
        Path ca = Path.of(args.get(6)).toRealPath();
        String host = args.get(3);
        if (!Files.isRegularFile(client) || !Files.isExecutable(client) || !Files.isRegularFile(ca)
                || !host.matches("[a-zA-Z0-9][a-zA-Z0-9.-]{0,252}"))
            throw new IOException("Provide a trusted frpc executable, server hostname and CA certificate");
        String token = System.getenv("MSL_FRP_TOKEN");
        if (token == null || !token.matches("[A-Za-z0-9_+=.-]{16,256}"))
            throw new IOException("Set MSL_FRP_TOKEN to a 16–256 character token using letters, digits or _+=.-");
        int frpsPort = port(args.get(4));
        int remotePort = port(args.get(5));
        Path dir = data.instance(id);
        try (var channel = FileChannel.open(dir.resolve("frp.lock"), StandardOpenOption.CREATE, StandardOpenOption.WRITE,
                LinkOption.NOFOLLOW_LINKS); var lock = channel.tryLock()) {
            if (lock == null) throw new IOException("An FRP session is already active for this instance");
            requireLocalReady(data, instance);
            Path config = Files.createTempFile(dir, ".frpc-", ".json");
            try {
                Data.write(config, Map.of("serverAddr", host, "serverPort", frpsPort, "loginFailExit", false,
                        "auth", Map.of("method", "token", "token", "{{ .Envs.MSL_FRP_TOKEN }}"),
                        "transport", Map.of("tls", Map.of("enable", true, "trustedCaFile", ca.toString(), "serverName", host)),
                        "proxies", List.of(Map.of("name", "msl-" + id, "type", "tcp", "localIP", "127.0.0.1",
                                "localPort", instance.port(), "remotePort", remotePort))));
                var builder = new ProcessBuilder(client.toString(), "-c", config.toString())
                        .directory(dir.toFile()).redirectOutput(ProcessBuilder.Redirect.INHERIT)
                        .redirectError(ProcessBuilder.Redirect.INHERIT);
                if (host.equalsIgnoreCase("localhost") || host.startsWith("127.") && host.matches("[0-9.]+")) {
                    // frpc reads HTTP_PROXY even when the loopback destination is in NO_PROXY.
                    for (String proxy : List.of("HTTP_PROXY", "http_proxy", "HTTPS_PROXY", "https_proxy"))
                        builder.environment().remove(proxy);
                }
                builder.environment().put("MSL_FRP_TOKEN", token);
                Process process = builder.start();
                Thread cleanup = new Thread(() -> stop(process), "msl-frpc-stop");
                Runtime.getRuntime().addShutdownHook(cleanup);
                try {
                    while (!process.waitFor(2, TimeUnit.SECONDS)) requireLocalReady(data, instance);
                    if (process.exitValue() != 0) throw new IOException("frpc exited with code " + process.exitValue());
                } finally {
                    stop(process);
                    Runtime.getRuntime().removeShutdownHook(cleanup);
                }
            } finally {
                Files.deleteIfExists(config);
            }
        }
    }

    private static void requireLocalReady(Data data, Data.Instance instance) throws IOException {
        var status = LocalRpc.call(data.root.resolve("daemon.control"), Daemon.identity(data),
                List.of("status", instance.id().toString()), 5000);
        if (!"RUNNING".equals(status.path("state").asText())
                || !("127.0.0.1:" + instance.port()).equals(status.path("address").asText()))
            throw new IOException("FRP requires the instance to be ready on its loopback game port");
    }

    private static int port(String text) throws IOException {
        int number = Integer.parseInt(text);
        if (number < 1 || number > 65535) throw new IOException("Invalid FRP port");
        return number;
    }

    private static void stop(Process process) {
        if (!process.isAlive()) return;
        process.destroy();
        try {
            if (!process.waitFor(5, TimeUnit.SECONDS)) process.destroyForcibly();
        } catch (InterruptedException e) {
            Thread.currentThread().interrupt();
        }
    }
}
