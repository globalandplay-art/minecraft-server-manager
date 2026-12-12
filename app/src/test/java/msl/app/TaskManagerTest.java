package msl.app;

import org.junit.jupiter.api.Test;
import org.junit.jupiter.api.io.TempDir;
import msl.core.Data;
import java.io.IOException;
import java.nio.file.*;
import java.util.Set;
import java.util.UUID;
import java.util.concurrent.CountDownLatch;
import java.util.concurrent.TimeUnit;
import java.util.concurrent.atomic.AtomicBoolean;
import static org.junit.jupiter.api.Assertions.*;

class TaskManagerTest {
    @TempDir Path temp;

    @Test void issue3_queuedAndRunningRestoreCancellationReleasesProtectionAccurately() throws Exception {
        var data = new Data(temp.resolve("issue3-restore-lock"));
        UUID id = UUID.randomUUID();
        Path dir = data.instance(id);
        Path server = Files.createDirectories(dir.resolve("server"));
        Path world = Files.createDirectories(server.resolve("world"));
        Files.writeString(world.resolve("level.dat"), "v1");
        Files.writeString(server.resolve("server.properties"), "level-name=world\nserver-ip=127.0.0.1\nserver-port=25565\n");
        Data.write(dir.resolve("instance.json"),
                new Data.Instance(id, "LockSrv", "vanilla", "1.21.1", 21, "java", 25565, 2048));

        var b1 = Backups.create(data, id, "b1", null);
        var b2 = Backups.create(data, id, "b2", null);

        // Scenario 1: Saturate all 3 TaskManager workers, enqueue restore as QUEUED, cancel it -> delete must succeed immediately
        try (var manager = new TaskManager()) {
            var workersBusy = new CountDownLatch(3);
            var releaseWorkers = new CountDownLatch(1);
            for (int i = 0; i < 3; i++) {
                manager.submit("blocker", "Blocker " + i, r -> {
                    workersBusy.countDown();
                    releaseWorkers.await(10, TimeUnit.SECONDS);
                    return "ok";
                });
            }
            assertTrue(workersBusy.await(5, TimeUnit.SECONDS));

            var guard = Backups.acquireRestoreProtection(data, id, b1.file());
            var queuedTask = manager.submit("restore", "恢复备份 LockSrv", reporter -> {
                try {
                    return Backups.restoreWithProtectionHeld(data, id, b1.file(), reporter);
                } finally {
                    guard.close();
                }
            }, guard);
            assertEquals("QUEUED", manager.get(queuedTask.id()).state());

            var cancelled = manager.cancel(queuedTask.id());
            assertEquals("CANCELLED", cancelled.state());

            // Must be deletable immediately without restarting TaskManager/Daemon!
            Backups.delete(data, id, b1.file());
            releaseWorkers.countDown();
        }

        // Scenario 2 & 3: Running cancel keeps protection until cleanup finishes + refcount across 2 tasks on b2
        try (var manager = new TaskManager()) {
            var runningStarted = new CountDownLatch(1);
            var cleanupFinished = new CountDownLatch(1);
            var allowCleanupFinish = new CountDownLatch(1);

            var gRunning = Backups.acquireRestoreProtection(data, id, b2.file());
            var gSecond = Backups.acquireRestoreProtection(data, id, b2.file());

            var runningTask = manager.submit("restore", "恢复运行中", reporter -> {
                runningStarted.countDown();
                try {
                    Thread.sleep(5000);
                } catch (InterruptedException ie) {
                    // Simulate rollback/cleanup work still running after interrupt before rethrowing
                    assertTrue(allowCleanupFinish.await(5, TimeUnit.SECONDS));
                    Thread.currentThread().interrupt();
                    throw ie;
                } finally {
                    cleanupFinished.countDown();
                }
                return "rolled-back";
            }, gRunning);
            assertTrue(runningStarted.await(5, TimeUnit.SECONDS));

            // Wait until running task is RUNNING before cancelling
            for (int i = 0; i < 50; i++) {
                if ("RUNNING".equals(manager.get(runningTask.id()).state())) break;
                Thread.sleep(20);
            }

            var cancellingSnap = manager.cancel(runningTask.id());
            assertEquals("CANCELLING", cancellingSnap.state());

            // While rollback/cleanup has not finished yet, delete must STILL be rejected
            assertThrows(IOException.class, () -> Backups.delete(data, id, b2.file()));

            // Let rollback/cleanup finish -> runningTask releases gRunning, but gSecond STILL protects b2
            allowCleanupFinish.countDown();
            assertTrue(cleanupFinished.await(5, TimeUnit.SECONDS));
            for (int i = 0; i < 50; i++) {
                if ("CANCELLED".equals(manager.get(runningTask.id()).state())) break;
                Thread.sleep(20);
            }
            assertThrows(IOException.class, () -> Backups.delete(data, id, b2.file()),
                    "Second holder must still keep archive protected after first task cancels");

            // Idempotent double-close on gRunning must NOT release gSecond!
            gRunning.close();
            assertThrows(IOException.class, () -> Backups.delete(data, id, b2.file()),
                    "Idempotent guard close must not decrement another holder's refcount");

            // Releasing second holder now allows delete
            gSecond.close();
            Backups.delete(data, id, b2.file());
        }
    }

    @Test void p2_trimHistorySkipsActiveTasksAndBoundsTerminalHistory() throws Exception {
        try (var manager = new TaskManager()) {
            var activeStarted = new CountDownLatch(1);
            var releaseActive = new CountDownLatch(1);
            var activeTask = manager.submit("SLEEP", "Longest running task", reporter -> {
                activeStarted.countDown();
                releaseActive.await(15, TimeUnit.SECONDS);
                return "done";
            });
            assertTrue(activeStarted.await(5, TimeUnit.SECONDS));

            // Submit and wait for 60 subsequent short tasks to finish while oldest task keeps running
            for (int i = 0; i < 60; i++) {
                final int idx = i;
                var shortTask = manager.submit("SHORT", "Short task #" + idx, reporter -> idx);
                for (int w = 0; w < 200; w++) {
                    if ("SUCCEEDED".equals(manager.get(shortTask.id()).state())) break;
                    Thread.sleep(10);
                }
                assertEquals("SUCCEEDED", manager.get(shortTask.id()).state());
            }

            try {
                var visible = manager.list();
                boolean activeVisible = visible.stream().anyMatch(s -> s.id().equals(activeTask.id()));
                long terminalCount = visible.stream()
                        .filter(s -> Set.of("SUCCEEDED", "FAILED", "CANCELLED").contains(s.state()))
                        .count();
                assertTrue(activeVisible, "Long-running active task must always remain visible");
                assertTrue(terminalCount <= 50, "Terminal history must respect MAX_TASKS (50), got terminal=" + terminalCount + ", total=" + visible.size());
                assertTrue(visible.size() <= 50, "Task list size should not grow unbounded to 61, got " + visible.size());
            } finally {
                releaseActive.countDown();
            }
        }
    }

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

    @Test void p1_unifiedRpcTimeoutsCoverForgeNeoForgeAndLongOperations() {
        int twentyMin = 20 * 60_000;
        int thirtyMin = 30 * 60_000;
        for (String cmd : Set.of("install", "install-fabric", "install-paper", "install-forge", "install-neoforge",
                "import-copy", "import-mrpack", "switch-version", "backup-create", "backup-restore",
                "resources-install", "resources-update")) {
            assertEquals(twentyMin, Main.rpcTimeoutMs(cmd), "Expected 20min RPC timeout for " + cmd);
        }
        for (String cmd : Set.of("shutdown", "start-all", "stop-all")) {
            assertEquals(thirtyMin, Main.rpcTimeoutMs(cmd), "Expected 30min RPC timeout for " + cmd);
        }
        assertEquals(150_000, Main.rpcTimeoutMs("stop"));
        assertEquals(150_000, Main.rpcTimeoutMs("restart"));
        assertEquals(60_000, Main.rpcTimeoutMs("list"));
        assertEquals(60_000, Main.rpcTimeoutMs("status"));
    }

    @Test void p1_submitUniqueWithCleanupClosesDuplicateGuardImmediately() throws Exception {
        try (var manager = new TaskManager()) {
            var gate = new CountDownLatch(1);
            var firstClosed = new AtomicBoolean(false);
            var secondClosed = new AtomicBoolean(false);
            var t1 = manager.submitUnique("restore:dup", "restore", "First", r -> {
                gate.await(5, TimeUnit.SECONDS);
                return "ok";
            }, () -> firstClosed.set(true));
            var t2 = manager.submitUnique("restore:dup", "restore", "Second", r -> "dup",
                    () -> secondClosed.set(true));
            assertEquals(t1.id(), t2.id());
            assertTrue(secondClosed.get(), "Duplicate submission cleanup must be released immediately");
            assertFalse(firstClosed.get(), "Active task cleanup must remain held while running");
            gate.countDown();
            long deadline = System.nanoTime() + TimeUnit.SECONDS.toNanos(5);
            while (!"SUCCEEDED".equals(manager.get(t1.id()).state()) && System.nanoTime() < deadline) {
                Thread.sleep(15);
            }
            assertTrue(firstClosed.get());
        }
    }

    @Test void hardened_dedupHoldsDuringCancellingAndRollbackUntilCleanupFinishes() throws Exception {
        try (var manager = new TaskManager()) {
            var started = new CountDownLatch(1);
            var rollingBack = new CountDownLatch(1);
            var allowRollbackFinish = new CountDownLatch(1);
            var firstCleanupDone = new AtomicBoolean(false);
            var secondStarted = new AtomicBoolean(false);

            var first = manager.submitUnique("inst:A:restore", "restore", "Restore 1", r -> {
                started.countDown();
                try {
                    Thread.sleep(30_000);
                } catch (InterruptedException e) {
                    rollingBack.countDown();
                    assertTrue(allowRollbackFinish.await(5, TimeUnit.SECONDS));
                    Thread.currentThread().interrupt();
                    throw e;
                }
                return "done";
            }, () -> firstCleanupDone.set(true));

            assertTrue(started.await(3, TimeUnit.SECONDS));
            var cancelling = manager.cancel(first.id());
            assertEquals("CANCELLING", cancelling.state());
            assertTrue(rollingBack.await(3, TimeUnit.SECONDS));

            // While task A is in CANCELLING / rollback, duplicate submissions MUST NOT start a second worker
            var duplicate = manager.submitUnique("inst:A:restore", "restore", "Restore 2", r -> {
                secondStarted.set(true);
                return "dup";
            });
            assertEquals(first.id(), duplicate.id());
            assertFalse(secondStarted.get());

            // Different instance key MUST still execute in parallel without blocking
            var otherDone = new CountDownLatch(1);
            var other = manager.submitUnique("inst:B:restore", "restore", "Restore B", r -> {
                otherDone.countDown();
                return "other-ok";
            });
            assertNotEquals(first.id(), other.id());
            assertTrue(otherDone.await(3, TimeUnit.SECONDS));

            // Finish rollback & cleanup -> now resubmission is allowed cleanly
            allowRollbackFinish.countDown();
            long deadline = System.nanoTime() + TimeUnit.SECONDS.toNanos(5);
            while ((!"CANCELLED".equals(manager.get(first.id()).state()) || !firstCleanupDone.get())
                    && System.nanoTime() < deadline) {
                Thread.sleep(15);
            }
            assertTrue(firstCleanupDone.get());

            var thirdRan = new CountDownLatch(1);
            var third = manager.submitUnique("inst:A:restore", "restore", "Restore 3", r -> {
                thirdRan.countDown();
                return "restarted";
            });
            assertNotEquals(first.id(), third.id());
            assertTrue(thirdRan.await(3, TimeUnit.SECONDS));
        }
    }

    @Test void hardened_gracefulShutdownWaitsForRollbackCleansQueuedAndHandlesTimeout() throws Exception {
        // 1. Graceful shutdown waits for running rollback and cleans queued tasks exactly once
        var manager = new TaskManager();
        var workersRunning = new CountDownLatch(3);
        var rollingBack = new CountDownLatch(3);
        var releaseRollback = new CountDownLatch(1);
        var queuedRan = new AtomicBoolean(false);
        var queuedCleanupCount = new java.util.concurrent.atomic.AtomicInteger(0);

        for (int i = 0; i < 3; i++) {
            manager.submit("block", "Worker " + i, r -> {
                workersRunning.countDown();
                try {
                    Thread.sleep(30_000);
                } catch (InterruptedException e) {
                    rollingBack.countDown();
                    releaseRollback.await(5, TimeUnit.SECONDS);
                    Thread.currentThread().interrupt();
                    throw e;
                }
                return "ok";
            });
        }
        assertTrue(workersRunning.await(3, TimeUnit.SECONDS));

        var queued = manager.submitUnique("queued:op", "test", "Queued op", r -> {
            queuedRan.set(true);
            return "bad";
        }, queuedCleanupCount::incrementAndGet);
        assertEquals("QUEUED", manager.get(queued.id()).state());

        var shutdownFuture = java.util.concurrent.CompletableFuture.supplyAsync(
                () -> manager.shutdownGracefully(java.time.Duration.ofSeconds(5)));

        assertTrue(rollingBack.await(3, TimeUnit.SECONDS));
        // Shutdown must reject new task submissions immediately
        assertThrows(java.util.concurrent.RejectedExecutionException.class,
                () -> manager.submit("test", "Rejected", r -> "no"));
        // Queued task must already be cancelled & cleaned up once without running
        assertFalse(queuedRan.get());
        assertEquals("CANCELLED", manager.get(queued.id()).state());
        assertEquals(1, queuedCleanupCount.get());
        // Shutdown must STILL be waiting because rollback hasn't finished yet
        Thread.sleep(80);
        assertFalse(shutdownFuture.isDone(), "shutdownGracefully must wait while rollback is open");

        releaseRollback.countDown();
        var res = shutdownFuture.get(5, TimeUnit.SECONDS);
        assertTrue(res.completed());
        assertTrue(res.pendingTasks().isEmpty());
        // Repeated close/shutdown must be idempotent and keep cleanup count = 1
        var res2 = manager.shutdownGracefully(java.time.Duration.ofSeconds(1));
        assertTrue(res2.completed());
        assertEquals(1, queuedCleanupCount.get());

        // 2. Shutdown timeout explicitly reports pending task without claiming completion
        var slowMgr = new TaskManager();
        var slowStarted = new CountDownLatch(1);
        var slowRelease = new CountDownLatch(1);
        try {
            slowMgr.submit("slow", "Uninterruptible step", r -> {
                slowStarted.countDown();
                while (slowRelease.getCount() > 0) {
                    try { slowRelease.await(2, TimeUnit.SECONDS); }
                    catch (InterruptedException ignored) {}
                }
                return "done";
            });
            assertTrue(slowStarted.await(3, TimeUnit.SECONDS));
            var timeoutRes = slowMgr.shutdownGracefully(java.time.Duration.ofMillis(120));
            assertFalse(timeoutRes.completed());
            assertEquals(1, timeoutRes.pendingTasks().size());
        } finally {
            slowRelease.countDown();
            slowMgr.close();
        }
    }

    @Test void hardened_assertionErrorTransitionsToFailedAndReleasesCleanupAndDedup() throws Exception {
        try (var manager = new TaskManager()) {
            var cleanupLatch = new CountDownLatch(1);
            var task = manager.submitUnique("err:key", "test", "Error job", r -> {
                throw new AssertionError("synthetic failure");
            }, () -> {
                cleanupLatch.countDown();
                throw new RuntimeException("cleanup boom");
            });

            assertTrue(cleanupLatch.await(3, TimeUnit.SECONDS));
            long deadline = System.nanoTime() + TimeUnit.SECONDS.toNanos(5);
            while ("RUNNING".equals(manager.get(task.id()).state()) || "QUEUED".equals(manager.get(task.id()).state())) {
                if (System.nanoTime() >= deadline) break;
                Thread.sleep(15);
            }
            var snap = manager.get(task.id());
            assertEquals("FAILED", snap.state());
            assertTrue(snap.error().contains("AssertionError"));
            assertTrue(snap.error().contains("cleanup boom"));

            // Dedup key must be released so subsequent submission runs normally
            var nextRan = new CountDownLatch(1);
            var next = manager.submitUnique("err:key", "test", "Recovered job", r -> {
                nextRan.countDown();
                return "ok";
            });
            assertNotEquals(task.id(), next.id());
            assertTrue(nextRan.await(3, TimeUnit.SECONDS));
        }
    }
}
