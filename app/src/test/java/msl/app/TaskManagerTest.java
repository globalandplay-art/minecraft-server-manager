package msl.app;

import org.junit.jupiter.api.Test;
import java.util.concurrent.CountDownLatch;
import java.util.concurrent.TimeUnit;
import static org.junit.jupiter.api.Assertions.*;

class TaskManagerTest {
    @Test void tracksAsyncTaskLifecycleAndCancellation() throws Exception {
        try (var manager = new TaskManager()) {
            var started = manager.submit("test", "Quick job", reporter -> {
                reporter.update(0.5, "Halfway");
                return "done-value";
            });
            long deadline = System.nanoTime() + TimeUnit.SECONDS.toNanos(5);
            TaskManager.Snapshot current;
            do {
                current = manager.get(started.id());
                if ("SUCCEEDED".equals(current.state())) break;
                Thread.sleep(20);
            } while (System.nanoTime() < deadline);
            assertEquals("SUCCEEDED", current.state());
            assertEquals(1.0, current.progress());
            assertEquals("done-value", current.result().asText());

            var latch = new CountDownLatch(1);
            var cancellable = manager.submit("test", "Slow job", reporter -> {
                latch.countDown();
                Thread.sleep(10_000);
                return "never";
            });
            assertTrue(latch.await(3, TimeUnit.SECONDS));
            manager.cancel(cancellable.id());
            assertEquals("CANCELLED", manager.get(cancellable.id()).state());
        }
    }
}
