package msl.app;

import java.nio.file.*;
import java.util.UUID;
import java.util.concurrent.TimeUnit;
import msl.core.Data;
import org.junit.jupiter.api.Test;
import org.junit.jupiter.api.condition.EnabledOnOs;
import org.junit.jupiter.api.condition.OS;
import org.junit.jupiter.api.io.TempDir;
import static org.junit.jupiter.api.Assertions.*;

@EnabledOnOs(OS.LINUX)
class TunnelProcessTest {
    @TempDir Path temporary;

    @Test void recoversOnlyVerifiedOwnedProcess() throws Exception {
        var data = new Data(temporary.resolve("data"));
        UUID id = UUID.randomUUID();
        Path dir = Files.createDirectory(data.instance(id));
        Path clients = Files.createDirectory(data.root.resolve("clients"));
        Path binary = Files.copy(Path.of("/bin/sleep"), clients.resolve("test-frpc"),
                StandardCopyOption.COPY_ATTRIBUTES);
        Process unrelated = new ProcessBuilder("/bin/sleep", "30").start();
        Process child = null;
        try {
            Path file = dir.resolve("tunnel-process.json");
            Data.write(file, new TunnelProcess.Marker(id.toString(), binary.toString(), unrelated.pid(),
                    unrelated.info().startInstant().orElseThrow().toString()));
            assertThrows(java.io.IOException.class, () -> TunnelProcess.recover(dir));
            assertTrue(unrelated.isAlive());
            Files.delete(file);
            child = TunnelProcess.launch(dir, new ProcessBuilder(binary.toString(), "30"));
            assertTrue(Files.isRegularFile(file));
            assertTrue(child.isAlive());
            TunnelProcess.recoverIfUnowned(dir);
            assertTrue(child.waitFor(5, TimeUnit.SECONDS));
            assertFalse(Files.exists(file));
        } finally {
            if (child != null) child.destroyForcibly();
            unrelated.destroyForcibly();
        }
    }
}
