package msl.app;

import org.junit.jupiter.api.Test;
import org.junit.jupiter.api.io.TempDir;
import java.nio.file.Path;
import java.util.List;
import java.util.concurrent.atomic.AtomicInteger;
import static org.junit.jupiter.api.Assertions.*;

class LocalRpcTest {
    @TempDir Path temp;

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
