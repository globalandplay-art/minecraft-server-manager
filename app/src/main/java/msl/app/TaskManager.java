package msl.app;

import com.fasterxml.jackson.databind.JsonNode;
import msl.core.Data;
import java.io.IOException;
import java.time.Instant;
import java.util.*;
import java.util.concurrent.*;

final class TaskManager implements AutoCloseable {
    private static final int MAX_TASKS = 50;
    private static final long DEFAULT_CLOSE_TIMEOUT_MS = 10_000L;

    record Snapshot(String id, String type, String title, String state, double progress, String stage,
                    String createdAt, String updatedAt, JsonNode result, String error) {}

    record ShutdownResult(boolean completed, List<Snapshot> pendingTasks) {}

    @FunctionalInterface
    interface Reporter {
        void update(double progress, String stage);
    }

    @FunctionalInterface
    interface Work {
        Object run(Reporter reporter) throws Exception;
    }

    private final ExecutorService executor = Executors.newFixedThreadPool(3, Thread.ofPlatform().daemon().factory());
    private final Map<String, Entry> tasks = new ConcurrentHashMap<>();
    private final Map<String, Entry> activeByKey = new ConcurrentHashMap<>();
    private final Object submitLock = new Object();
    private final Deque<String> order = new ConcurrentLinkedDeque<>();
    private volatile boolean shuttingDown;

    private static final class Entry {
        volatile Snapshot snapshot;
        volatile Future<?> future;
        final String dedupKey;
        AutoCloseable cleanup;
        boolean started;
        boolean cancelRequested;
        boolean finished;

        Entry(Snapshot snapshot, String dedupKey, AutoCloseable cleanup) {
            this.snapshot = snapshot;
            this.dedupKey = dedupKey;
            this.cleanup = cleanup;
        }
    }

    Snapshot submit(String type, String title, Work work) {
        return submitInternal(null, type, title, work, null);
    }

    Snapshot submit(String type, String title, Work work, AutoCloseable cleanup) {
        return submitInternal(null, type, title, work, cleanup);
    }

    Snapshot submitUnique(String dedupKey, String type, String title, Work work) {
        return submitInternal(dedupKey, type, title, work, null);
    }

    Snapshot submitUnique(String dedupKey, String type, String title, Work work, AutoCloseable cleanup) {
        return submitInternal(dedupKey, type, title, work, cleanup);
    }

    private Snapshot submitInternal(String dedupKey, String type, String title, Work work, AutoCloseable cleanup) {
        Entry entry;
        synchronized (submitLock) {
            if (shuttingDown) {
                closeQuietly(cleanup);
                throw new RejectedExecutionException("TaskManager is shutting down");
            }
            if (dedupKey != null) {
                var existing = activeByKey.get(dedupKey);
                if (existing != null) {
                    synchronized (existing) {
                        if (!existing.finished) {
                            closeQuietly(cleanup);
                            return existing.snapshot;
                        }
                    }
                }
            }

            String id = UUID.randomUUID().toString();
            String now = Instant.now().toString();
            var initial = new Snapshot(id, type, title, "QUEUED", 0.0, "排队中…", now, now, null, null);
            entry = new Entry(initial, dedupKey, cleanup);
            tasks.put(id, entry);
            order.addFirst(id);
            if (dedupKey != null) {
                activeByKey.put(dedupKey, entry);
            }
            trimHistory();

            try {
                entry.future = executor.submit(() -> {
                    synchronized (entry) {
                        if (entry.finished) {
                            return;
                        }
                        if (entry.cancelRequested || Thread.currentThread().isInterrupted()) {
                            updateLocked(entry, "CANCELLED", entry.snapshot.progress(), "任务已取消", null, "Cancelled");
                            releaseCleanupLocked(entry);
                            entry.finished = true;
                            if (dedupKey != null) activeByKey.remove(dedupKey, entry);
                            entry.notifyAll();
                            return;
                        }
                        entry.started = true;
                        updateLocked(entry, "RUNNING", 0.02, "准备执行…", null, null);
                    }

                    VirtualMachineError fatalError = null;
                    String finalState = "FAILED";
                    double finalProgress = 0.0;
                    String finalStage = "";
                    JsonNode finalResult = null;
                    String finalError = null;
                    try {
                        Object outcome = work.run((progress, stage) -> {
                            synchronized (entry) {
                                if (entry.cancelRequested || entry.finished || Thread.currentThread().isInterrupted()) return;
                                if (!"RUNNING".equals(entry.snapshot.state())) return;
                                double clamped = progress < 0 ? -1.0 : Math.max(0.0, Math.min(1.0, progress));
                                updateLocked(entry, "RUNNING", clamped, stage == null ? "" : stage, null, null);
                            }
                        });
                        // Once work returned without throwing InterruptedException, its disk mutation has already committed.
                        finalResult = outcome == null ? null : Data.JSON.valueToTree(outcome);
                        finalState = "SUCCEEDED";
                        finalProgress = 1.0;
                        finalStage = "已完成";
                    } catch (InterruptedException e) {
                        Thread.currentThread().interrupt();
                        finalState = "CANCELLED";
                        synchronized (entry) {
                            finalProgress = entry.snapshot.progress();
                        }
                        finalStage = "任务已取消";
                        finalError = "Cancelled";
                    } catch (VirtualMachineError vme) {
                        fatalError = vme;
                        finalState = "FAILED";
                        synchronized (entry) {
                            finalProgress = entry.snapshot.progress();
                        }
                        String message = Objects.toString(vme.getMessage(), vme.getClass().getSimpleName());
                        finalStage = "严重错误：" + message;
                        finalError = vme.getClass().getSimpleName() + ": " + message;
                    } catch (Throwable t) {
                        synchronized (entry) {
                            finalProgress = entry.snapshot.progress();
                            if (entry.cancelRequested || Thread.currentThread().isInterrupted()) {
                                finalState = "CANCELLED";
                                finalStage = "任务已取消";
                                finalError = "Cancelled";
                            } else {
                                finalState = "FAILED";
                                String detail = t.getMessage();
                                String message = (detail == null || detail.isBlank())
                                        ? t.getClass().getSimpleName()
                                        : t.getClass().getSimpleName() + ": " + detail;
                                finalStage = "失败：" + message;
                                finalError = message;
                            }
                        }
                    } finally {
                        synchronized (entry) {
                            String cleanupErr = releaseCleanupLocked(entry);
                            if (cleanupErr != null && !"SUCCEEDED".equals(finalState)) {
                                finalError = (finalError == null || finalError.isBlank())
                                        ? "清理失败：" + cleanupErr
                                        : finalError + "；清理失败：" + cleanupErr;
                            }
                            updateLocked(entry, finalState, finalProgress, finalStage, finalResult, finalError);
                            entry.finished = true;
                            if (dedupKey != null) {
                                activeByKey.remove(dedupKey, entry);
                            }
                            entry.notifyAll();
                        }
                        trimHistory();
                    }
                    if (fatalError != null) {
                        throw fatalError;
                    }
                });
            } catch (RuntimeException | Error submitErr) {
                synchronized (entry) {
                    releaseCleanupLocked(entry);
                    updateLocked(entry, "FAILED", 0.0, "提交失败", null, submitErr.getMessage());
                    entry.finished = true;
                    if (dedupKey != null) activeByKey.remove(dedupKey, entry);
                    entry.notifyAll();
                }
                throw submitErr;
            }
            return entry.snapshot;
        }
    }

    List<Snapshot> list() {
        var result = new ArrayList<Snapshot>();
        for (String id : order) {
            var entry = tasks.get(id);
            if (entry != null) result.add(entry.snapshot);
        }
        return List.copyOf(result);
    }

    Snapshot get(String id) throws IOException {
        var entry = tasks.get(id);
        if (entry == null) throw new IOException("Unknown task: " + id);
        return entry.snapshot;
    }

    Snapshot cancel(String id) throws IOException {
        var entry = tasks.get(id);
        if (entry == null) throw new IOException("Unknown task: " + id);
        synchronized (entry) {
            String st = entry.snapshot.state();
            if (Set.of("SUCCEEDED", "FAILED", "CANCELLED").contains(st) || entry.finished) {
                return entry.snapshot;
            }
            entry.cancelRequested = true;
            var future = entry.future;
            if (future != null) {
                future.cancel(true);
            }
            if (!entry.started) {
                updateLocked(entry, "CANCELLED", entry.snapshot.progress(), "任务已取消", null, "Cancelled");
                releaseCleanupLocked(entry);
                entry.finished = true;
                if (entry.dedupKey != null) activeByKey.remove(entry.dedupKey, entry);
                entry.notifyAll();
            } else if (!"CANCELLING".equals(st)) {
                updateLocked(entry, "CANCELLING", entry.snapshot.progress(), "正在取消…", null, null);
            }
            return entry.snapshot;
        }
    }

    private static String releaseCleanupLocked(Entry entry) {
        AutoCloseable cleanup = entry.cleanup;
        entry.cleanup = null;
        return closeQuietly(cleanup);
    }

    private static String closeQuietly(AutoCloseable cleanup) {
        if (cleanup == null) return null;
        try {
            cleanup.close();
            return null;
        } catch (Exception e) {
            return Objects.toString(e.getMessage(), e.getClass().getSimpleName());
        }
    }

    private void updateLocked(Entry entry, String state, double progress, String stage, JsonNode result, String error) {
        var prev = entry.snapshot;
        entry.snapshot = new Snapshot(prev.id(), prev.type(), prev.title(), state, progress, stage,
                prev.createdAt(), Instant.now().toString(), result, error);
    }

    private void trimHistory() {
        synchronized (order) {
            var it = order.descendingIterator();
            while (order.size() > MAX_TASKS && it.hasNext()) {
                String candidate = it.next();
                var entry = tasks.get(candidate);
                boolean active = entry != null
                        && Set.of("QUEUED", "RUNNING", "CANCELLING").contains(entry.snapshot.state());
                if (active) continue;
                it.remove();
                tasks.remove(candidate);
            }
        }
    }

    ShutdownResult shutdownGracefully(java.time.Duration timeout) {
        List<Entry> activeEntries = new ArrayList<>();
        synchronized (submitLock) {
            shuttingDown = true;
            for (var entry : tasks.values()) {
                synchronized (entry) {
                    if (entry.finished) continue;
                    entry.cancelRequested = true;
                    var future = entry.future;
                    if (!entry.started) {
                        if (future != null) future.cancel(false);
                        updateLocked(entry, "CANCELLED", entry.snapshot.progress(), "因关闭而取消", null, "Cancelled on shutdown");
                        releaseCleanupLocked(entry);
                        entry.finished = true;
                        if (entry.dedupKey != null) activeByKey.remove(entry.dedupKey, entry);
                        entry.notifyAll();
                    } else {
                        if (future != null) future.cancel(true);
                        if ("RUNNING".equals(entry.snapshot.state())) {
                            updateLocked(entry, "CANCELLING", entry.snapshot.progress(), "正在取消并回滚…", null, null);
                        }
                        activeEntries.add(entry);
                    }
                }
            }
            executor.shutdown();
        }

        long waitMs = Math.max(1L, timeout.toMillis());
        long deadlineNanos = System.nanoTime() + TimeUnit.MILLISECONDS.toNanos(waitMs);
        boolean terminated = false;
        boolean interrupted = false;
        try {
            long rem = deadlineNanos - System.nanoTime();
            if (rem > 0) {
                terminated = executor.awaitTermination(rem, TimeUnit.NANOSECONDS);
            } else {
                terminated = executor.isTerminated();
            }
        } catch (InterruptedException e) {
            interrupted = true;
        }
        if (interrupted) {
            Thread.currentThread().interrupt();
        }

        var pending = new ArrayList<Snapshot>();
        for (var entry : activeEntries) {
            synchronized (entry) {
                if (!entry.finished) {
                    pending.add(entry.snapshot);
                }
            }
        }
        boolean completed = terminated && pending.isEmpty();
        return new ShutdownResult(completed, List.copyOf(pending));
    }

    @Override public void close() {
        shutdownGracefully(java.time.Duration.ofMillis(DEFAULT_CLOSE_TIMEOUT_MS));
    }
}
