package msl.app;

import msl.core.Data;
import java.io.IOException;
import java.nio.file.*;
import java.nio.channels.FileChannel;
import java.time.Instant;
import java.util.concurrent.TimeUnit;

final class TunnelProcess {
    private static final String FILE = "tunnel-process.json";

    record Marker(String instance, String executable, long pid, String started) {}

    private TunnelProcess() {}

    static Process launch(Path dir, ProcessBuilder command) throws IOException {
        recover(dir);
        Path file = dir.resolve(FILE);
        String executable = Path.of(command.command().getFirst()).toRealPath().toString();
        String instance = dir.getFileName().toString();
        Data.write(file, new Marker(instance, executable, 0, null));
        Process process;
        try {
            process = command.start();
        } catch (IOException failure) {
            Files.deleteIfExists(file);
            throw failure;
        }
        try {
            String started = process.info().startInstant().map(Instant::toString)
                    .orElseThrow(() -> new IOException("Cannot record the tunnel process start time"));
            Data.write(file, new Marker(instance, executable, process.pid(), started));
            return process;
        } catch (IOException failure) {
            process.destroyForcibly();
            try {
                if (process.waitFor(5, TimeUnit.SECONDS)) Files.deleteIfExists(file);
            } catch (InterruptedException e) {
                Thread.currentThread().interrupt();
            }
            throw failure;
        }
    }

    static void recoverIfUnowned(Path dir) throws IOException {
        if (!Files.exists(dir.resolve(FILE), LinkOption.NOFOLLOW_LINKS)) return;
        try (var channel = FileChannel.open(dir.resolve("supervisor.lock"), StandardOpenOption.CREATE,
                StandardOpenOption.WRITE, LinkOption.NOFOLLOW_LINKS); var lock = channel.tryLock()) {
            if (lock != null) recover(dir);
        }
    }

    // The supervisor lock must be held by the caller.
    static void recover(Path dir) throws IOException {
        Path file = dir.resolve(FILE);
        if (!Files.exists(file, LinkOption.NOFOLLOW_LINKS)) return;
        Marker marker = Data.read(file, Marker.class);
        if (!dir.getFileName().toString().equals(marker.instance()) || marker.pid() <= 0 || marker.started() == null)
            throw new IOException("Tunnel launch identity is incomplete; inspect before restarting");
        Instant started;
        try { started = Instant.parse(marker.started()); }
        catch (java.time.format.DateTimeParseException e) { throw new IOException("Invalid tunnel process start time", e); }
        var process = ProcessHandle.of(marker.pid()).orElse(null);
        if (process != null && running(process)) {
            var info = process.info();
            var observed = info.startInstant().orElseThrow(() -> new IOException("Cannot verify tunnel process start time"));
            if (observed.equals(started)) {
                Path program = Path.of(info.command().orElseThrow(() -> new IOException("Cannot verify tunnel executable")));
                Path expected = Path.of(marker.executable());
                Path clients = dir.getParent().getParent().resolve("clients").toRealPath();
                if (!expected.toRealPath().startsWith(clients) || !Files.isSameFile(expected, program))
                    throw new IOException("Unexpected tunnel process executable; no signal sent");
                process.destroy();
                if (!awaitExit(process)) {
                    var current = process.info().startInstant()
                            .orElseThrow(() -> new IOException("Cannot reconfirm tunnel process before escalation"));
                    if (current.equals(started)) {
                        process.destroyForcibly();
                        if (!awaitExit(process)) throw new IOException("Tunnel termination is unconfirmed");
                    }
                }
            }
        }
        Files.deleteIfExists(file);
    }

    private static boolean running(ProcessHandle process) {
        return process.isAlive() && !Recovery.isLinuxZombie(process.pid());
    }

    private static boolean awaitExit(ProcessHandle process) throws IOException {
        long until = System.nanoTime() + TimeUnit.SECONDS.toNanos(3);
        try {
            while (running(process) && System.nanoTime() < until) Thread.sleep(50);
            return !running(process);
        } catch (InterruptedException e) {
            Thread.currentThread().interrupt();
            throw new IOException("Interrupted while stopping tunnel", e);
        }
    }
}
