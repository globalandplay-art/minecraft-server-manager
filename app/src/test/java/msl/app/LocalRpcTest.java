package msl.app;

import org.junit.jupiter.api.Test;
import org.junit.jupiter.api.io.TempDir;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.nio.file.Path;
import java.util.ArrayList;
import java.util.List;
import java.util.concurrent.atomic.AtomicInteger;
import static org.junit.jupiter.api.Assertions.*;

class LocalRpcTest {
    @TempDir Path temp;

    @Test void stripsUtf8BomFromDataDirPointerAndCliArgs() throws Exception {
        Path pointer = temp.resolve("data-dir.txt");
        byte[] bomBytes = new byte[]{(byte) 0xEF, (byte) 0xBB, (byte) 0xBF};
        byte[] pathBytes = "D:\\MSL\\MSL-Data\r\n".getBytes(StandardCharsets.UTF_8);
        byte[] all = new byte[bomBytes.length + pathBytes.length];
        System.arraycopy(bomBytes, 0, all, 0, bomBytes.length);
        System.arraycopy(pathBytes, 0, all, bomBytes.length, pathBytes.length);
        Files.write(pointer, all);

        assertEquals(Path.of("D:\\MSL\\MSL-Data"), Main.parsePointerDataDirectory(pointer));
        var args = new ArrayList<>(List.of("--data", "\uFEFFD:\\Custom\\Data", "list"));
        assertEquals(Path.of("D:\\Custom\\Data"), Main.resolveDataDirectory(args));
        assertEquals(List.of("list"), args);
    }

    @Test void requiresMatchingKeyAndIdentity() throws Exception {
        var calls = new AtomicInteger();
        try (var rpc = new LocalRpc("test", args -> calls.incrementAndGet())) {
            var path = temp.resolve("control");
            rpc.publish(path);
            var endpoint = LocalRpc.readEndpoint(path, "test");
            assertThrows(java.io.IOException.class, () -> LocalRpc.readEndpoint(path, "other"));
            var wrong = new LocalRpc.Endpoint(endpoint.identity(), endpoint.port(), "bad-key", endpoint.pid(), endpoint.started());
            assertThrows(LocalRpc.CommandException.class, () -> LocalRpc.call(wrong, List.of("ping"), 2000));
            assertEquals(0, calls.get());
            assertEquals(1, LocalRpc.call(endpoint, List.of("ping"), 2000).asInt());
        }
    }
}
