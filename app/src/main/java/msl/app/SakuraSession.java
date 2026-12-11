package msl.app;

import msl.core.*;
import java.io.IOException;
import java.util.Arrays;
import java.util.concurrent.TimeUnit;

final class SakuraSession implements AutoCloseable {
    enum Game { STARTING, READY, PROBE_FAILED, UNAVAILABLE }
    interface Readiness { Game get(); }
    interface Launch { Process start() throws Exception; }
    interface Prepare { Launch get() throws Exception; }

    private volatile String state = "WAITING_FOR_GAME";
    private final Thread worker;
    private boolean closed;
    private Process client;

    SakuraSession(Readiness game, Prepare prepare, Runnable cleanup) {
        worker = Thread.ofPlatform().daemon().unstarted(() -> {
            try {
                watch(game, prepare);
            } catch (InterruptedException e) {
                Thread.currentThread().interrupt();
            } catch (Exception e) {
                state = "FAILED";
            } finally {
                try { close(); }
                finally { cleanup.run(); }
            }
        });
        worker.start();
    }

    static SakuraSession open(Data data, Data.Instance instance, String target, char[] key, Readiness game) {
        return new SakuraSession(game, () -> {
            var inventory = NetworkProvider.sakura().inventory(key);
            validate(inventory, target, instance.port());
            var client = SakuraClient.install(data);
            if (Thread.currentThread().isInterrupted()) throw new InterruptedException();
            if (game.get() != Game.READY) throw new IOException("Game readiness lost before client launch");
            var command = new ProcessBuilder(client.toString(), "-n", "--disable_log_color")
                    .directory(data.instance(instance.id()).toFile()).redirectErrorStream(true)
                    .redirectOutput(ProcessBuilder.Redirect.DISCARD);
            command.environment().put("NATFRP_TOKEN", new String(key));
            command.environment().put("NATFRP_TARGET", target);
            return () -> TunnelProcess.launch(data.instance(instance.id()), command);
        }, () -> Arrays.fill(key, '\0'));
    }

    static void validate(NetworkProvider.Inventory inventory, String target, int port) throws IOException {
        boolean valid = inventory.tunnels().stream().anyMatch(tunnel -> tunnel.id().equals(target)
                && tunnel.protocol().equals("tcp") && tunnel.localHost().equals("127.0.0.1") && tunnel.localPort() == port);
        if (!valid) throw new IOException("SakuraFrp tunnel no longer matches the loopback game port");
    }

    private void watch(Readiness game, Prepare prepare) throws Exception {
        Game current;
        while ((current = game.get()) == Game.STARTING) Thread.sleep(500);
        if (current != Game.READY) return;
        for (int attempt = 0; attempt < 3; attempt++) {
            state = "STARTING_CLIENT";
            var launch = prepare.get();
            Process started;
            synchronized (this) {
                if (closed || game.get() != Game.READY) return;
                started = launch.start();
                client = started;
                state = "CLIENT_RUNNING";
            }
            int consecutiveProbeFailures = 0;
            while (!started.waitFor(500, TimeUnit.MILLISECONDS)) {
                Game polled = game.get();
                if (polled == Game.READY) {
                    consecutiveProbeFailures = 0;
                } else if (polled == Game.PROBE_FAILED) {
                    if (++consecutiveProbeFailures >= 3) return;
                } else {
                    return;
                }
            }
            if (game.get() != Game.READY) return;
            state = "RETRY_WAIT";
            if (attempt < 2) Thread.sleep(1000L << attempt);
        }
        state = "FAILED";
    }

    String state() { return state; }

    @Override public synchronized void close() {
        closed = true;
        if (Thread.currentThread() != worker) worker.interrupt();
        if (client != null) terminate(client);
        if (!state.equals("FAILED")) state = "STOPPED";
    }

    private static void terminate(Process process) {
        if (!process.isAlive()) return;
        process.destroy();
        try {
            if (!process.waitFor(3, TimeUnit.SECONDS)) process.destroyForcibly();
        } catch (InterruptedException e) {
            process.destroyForcibly();
            Thread.currentThread().interrupt();
        }
    }
}
