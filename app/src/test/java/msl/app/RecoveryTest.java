package msl.app;

import msl.core.Data;
import org.junit.jupiter.api.Test;
import org.junit.jupiter.api.io.TempDir;
import java.io.IOException;
import java.nio.file.*;
import java.time.Instant;
import java.util.Map;
import java.util.UUID;
import static org.junit.jupiter.api.Assertions.*;

class RecoveryTest {
    @TempDir Path temporary;

    @Test void onlyClearsConfirmedStaleLaunch() throws Exception {
        var data = new Data(temporary.resolve("data"));
        UUID id = UUID.randomUUID();
        Path dir = data.instance(id);
        Path server = Files.createDirectories(dir.resolve("server")).toRealPath();
        Data.write(dir.resolve("instance.json"), new Data.Instance(id, "Test", "vanilla", "1", 21, "java", 25565, 1024));
        var process = ProcessHandle.current();
        var start = process.info().startInstant().orElseThrow();
        var marker = dir.resolve("active.json");
        Data.write(marker, Map.of("instance", id, "server", server.toString(), "stage", "launching"));
        assertThrows(IOException.class, () -> Recovery.recover(data, id));
        assertTrue(Files.exists(marker));
        Data.write(marker, Map.of("instance", id, "server", server.toString(), "pid", process.pid(), "started", start.toString()));
        assertThrows(IOException.class, () -> Recovery.recover(data, id));
        assertTrue(Files.exists(marker));
        Data.write(marker, Map.of("instance", id, "server", server.toString(), "pid", process.pid(), "started", Instant.EPOCH.toString()));
        assertTrue(Recovery.recover(data, id).contains("recovered"));
        assertFalse(Files.exists(marker));
        assertTrue(Files.exists(dir.resolve("exit.json")));
    }
}
