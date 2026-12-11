package msl.app;

import msl.core.Data;
import java.io.IOException;
import java.nio.channels.FileChannel;
import java.nio.file.*;
import java.time.Instant;
import java.util.Map;
import java.util.UUID;

final class Recovery {
    private Recovery() {}

    static String recover(Data data, UUID id) throws IOException {
        data.require(id);
        Path dir = data.instance(id);
        try (var channel = FileChannel.open(dir.resolve("supervisor.lock"), StandardOpenOption.CREATE,
                StandardOpenOption.WRITE, LinkOption.NOFOLLOW_LINKS); var lock = channel.tryLock()) {
            if (lock == null) throw new IOException("Supervisor still holds the instance lock");
            TunnelProcess.recover(dir);
            if (Backups.hasPendingRestore(dir)) {
                Backups.reconcilePendingRestore(data, id);
            }
            Path marker = dir.resolve("active.json");
            if (!Files.exists(marker, LinkOption.NOFOLLOW_LINKS)) return "No interrupted launch";
            var state = Data.read(marker, com.fasterxml.jackson.databind.JsonNode.class);
            if (!id.toString().equals(state.path("instance").asText())
                    || !dir.resolve("server").toRealPath().toString().equals(state.path("server").asText())) {
                throw new IOException("Run marker does not match the instance");
            }
            long pid = state.path("pid").asLong();
            Instant started;
            try { started = Instant.parse(state.path("started").asText()); }
            catch (java.time.format.DateTimeParseException e) { throw new IOException("Process creation was never confirmed", e); }
            if (pid <= 0) throw new IOException("Run marker has no valid process ID");
            var child = ProcessHandle.of(pid).filter(ProcessHandle::isAlive);
            if (child.isPresent()) {
                var observed = child.get().info().startInstant();
                if (observed.isEmpty() || observed.get().equals(started)) {
                    if (!isLinuxZombie(pid))
                        throw new IOException("The original server may still be running; recovery will not terminate it");
                }
            }
            Data.write(dir.resolve("exit.json"), Map.of("expected", false, "recovered", true));
            Files.deleteIfExists(dir.resolve("control.json"));
            Files.delete(marker);
            return "Interrupted launch recovered; instance can be started";
        }
    }

    static boolean isLinuxZombie(long pid) {
        if (!System.getProperty("os.name").startsWith("Linux")) return false;
        try {
            String stat = Files.readString(Path.of("/proc", Long.toString(pid), "stat"));
            int endOfName = stat.lastIndexOf(')');
            return endOfName >= 0 && stat.startsWith(" Z ", endOfName + 1);
        } catch (IOException e) {
            return false;
        }
    }
}
