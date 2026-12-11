package msl.app;

import org.junit.jupiter.api.Test;
import java.util.Set;
import java.util.concurrent.CountDownLatch;
import java.util.concurrent.TimeUnit;
import java.util.concurrent.atomic.AtomicBoolean;
import static org.junit.jupiter.api.Assertions.*;

class TaskManagerTest {
    @Test void p1_completedWorkOnDiskReportsSucceededEvenIfCancelRequestedLate() throws Exception {
        try (var manager = new TaskManager()) {
            var insideWork = new CountDownLatch(1);
            var allowReturn = new AtomicBoolean(false);
            var snap = manager.submit("INSTALL", "Late Cancel", reporter -> {
                insideWork.countDown();
                while (!allowReturn.get()) {
                    Thread.onSpinWait();
                }
                return java.util.Map.of("committed", true);
            });
            assertTrue(insideWork.await(5, TimeUnit.SECONDS));
            manager.cancel(snap.id()); // Marks CANCELLING and sets interrupt flag right as commit completes
            allowReturn.set(true);

            TaskManager.Snapshot done = null;
            for (int i = 0; i < 60; i++) {
                done = manager.get(snap.id());
                if (Set.of("SUCCEEDED", "FAILED", "CANCELLED").contains(done.state())) break;
                Thread.sleep(25);
            }
            assertNotNull(done);
            assertEquals("SUCCEEDED", done.state(), "Completed disk commit must report SUCCEEDED rather than CANCELLED");
        }
    }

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
            var afterCancel = manager.cancel(cancellable.id());
            assertTrue(Set.of("CANCELLING", "CANCELLED").contains(afterCancel.state()));

            long cancelDeadline = System.nanoTime() + TimeUnit.SECONDS.toNanos(5);
            TaskManager.Snapshot settled;
            do {
                settled = manager.get(cancellable.id());
                if ("CANCELLED".equals(settled.state())) break;
                Thread.sleep(15);
            } while (System.nanoTime() < cancelDeadline);
            assertEquals("CANCELLED", settled.state());

            // Verify CANCELLING blocks late reporter progress and late IOException from reverting to RUNNING/FAILED
            var startedLatch = new CountDownLatch(1);
            var releaseCleanup = new CountDownLatch(1);
            var lateReporter = new TaskManager.Reporter[1];
            var unwindJob = manager.submit("test", "Cleanup job", reporter -> {
                lateReporter[0] = reporter;
                startedLatch.countDown();
                try {
                    Thread.sleep(10_000);
                } catch (InterruptedException ignored) {
                    releaseCleanup.await(3, TimeUnit.SECONDS);
                    reporter.update(0.95, "late progress should be ignored");
                    throw new java.io.IOException("Cleanup stream error");
                }
                return "unexpected";
            });
            assertTrue(startedLatch.await(3, TimeUnit.SECONDS));
            var cancellingSnap = manager.cancel(unwindJob.id());
            assertEquals("CANCELLING", cancellingSnap.state());
            releaseCleanup.countDown();

            long unwindDeadline = System.nanoTime() + TimeUnit.SECONDS.toNanos(5);
            TaskManager.Snapshot finalSnap;
            do {
                finalSnap = manager.get(unwindJob.id());
                if ("CANCELLED".equals(finalSnap.state()) || "FAILED".equals(finalSnap.state()) || "SUCCEEDED".equals(finalSnap.state())) break;
                Thread.sleep(15);
            } while (System.nanoTime() < unwindDeadline);
            assertEquals("CANCELLED", finalSnap.state());
            lateReporter[0].update(0.99, "after completion");
            assertEquals("CANCELLED", manager.get(unwindJob.id()).state());

            // Verify submitUnique merges duplicate concurrent submissions for the same key
            var gate = new CountDownLatch(1);
            var dedupCount = new java.util.concurrent.atomic.AtomicInteger();
            var t1 = manager.submitUnique("sakura-test", "client", "Deploy", r -> {
                dedupCount.incrementAndGet();
                gate.await(3, TimeUnit.SECONDS);
                return "ok";
            });
            var t2 = manager.submitUnique("sakura-test", "client", "Deploy", r -> {
                dedupCount.incrementAndGet();
                return "ok2";
            });
            assertEquals(t1.id(), t2.id());
            gate.countDown();
            long dedupDeadline = System.nanoTime() + TimeUnit.SECONDS.toNanos(5);
            while (!"SUCCEEDED".equals(manager.get(t1.id()).state()) && System.nanoTime() < dedupDeadline) {
                Thread.sleep(15);
            }
            assertEquals(1, dedupCount.get());
        }
    }
}
