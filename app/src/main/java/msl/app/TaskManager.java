package msl.app;

import com.fasterxml.jackson.databind.JsonNode;
import msl.core.Data;
import java.io.IOException;
import java.time.Instant;
import java.util.*;
import java.util.concurrent.*;

final class TaskManager implements AutoCloseable {
    private static final int MAX_TASKS = 50;

    record Snapshot(String id, String type, String title, String state, double progress, String stage,
                    String createdAt, String updatedAt, JsonNode result, String error) {}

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

    private static final class Entry {
        volatile Snapshot snapshot;
        volatile Future<?> future;
        AutoCloseable cleanup;
        boolean started;
        boolean cancelRequested;
        boolean finished;

        Entry(Snapshot snapshot, AutoCloseable cleanup) {
            this.snapshot = snapshot;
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

    private Snapshot submitInternal(String dedupKey, String type, String title, Work work, AutoCloseable cleanup) {
        Entry entry;
        synchronized (submitLock) {
            if (dedupKey != null) {
                var existing = activeByKey.get(dedupKey);
                if (existing != null) {
                    synchronized (existing) {
                        if (Set.of("QUEUED", "RUNNING").contains(existing.snapshot.state()) && !existing.cancelRequested) {
                            closeQuietly(cleanup);
                            return existing.snapshot;
                        }
                    }
                }
            }

            String id = UUID.randomUUID().toString();
            String now = Instant.now().toString();
            var initial = new Snapshot(id, type, title, "QUEUED", 0.0, "排队中…", now, now, null, null);
            entry = new Entry(initial, cleanup);
            tasks.put(id, entry);
            order.addFirst(id);
            if (dedupKey != null) {
                activeByKey.put(dedupKey, entry);
            }
            trimHistory();

            try {
                entry.future = executor.submit(() -> {
                    synchronized (entry) {
                        if (entry.cancelRequested || Thread.currentThread().isInterrupted()) {
                            updateLocked(entry, "CANCELLED", entry.snapshot.progress(), "任务已取消", null, "Cancelled");
                            entry.finished = true;
                            releaseCleanupLocked(entry);
                            if (dedupKey != null) activeByKey.remove(dedupKey, entry);
                            return;
                        }
                        entry.started = true;
                        updateLocked(entry, "RUNNING", 0.02, "准备执行…", null, null);
                    }

                    try {
                        Object outcome = work.run((progress, stage) -> {
                            synchronized (entry) {
                                if (entry.cancelRequested || entry.finished || Thread.currentThread().isInterrupted()) return;
                                if (!"RUNNING".equals(entry.snapshot.state())) return;
                                double clamped = progress < 0 ? -1.0 : Math.max(0.0, Math.min(1.0, progress));
                                updateLocked(entry, "RUNNING", clamped, stage == null ? "" : stage, null, null);
                            }
                        });
                    synchronized (entry) {
                        // Once work returned without throwing InterruptedException, its disk mutation has already committed.
                        // Report SUCCEEDED so UI never claims CANCELLED over a completed on-disk result.
                        JsonNode tree = outcome == null ? null : Data.JSON.valueToTree(outcome);
                        updateLocked(entry, "SUCCEEDED", 1.0, "已完成", tree, null);
                        entry.finished = true;
                    }
                } catch (InterruptedException e) {
                    Thread.currentThread().interrupt();
                    synchronized (entry) {
                        updateLocked(entry, "CANCELLED", entry.snapshot.progress(), "任务已取消", null, "Cancelled");
                        entry.finished = true;
                    }
                } catch (Exception e) {
                    synchronized (entry) {
                        if (entry.cancelRequested || Thread.currentThread().isInterrupted()) {
                            updateLocked(entry, "CANCELLED", entry.snapshot.progress(), "任务已取消", null, "Cancelled");
                        } else {
                            String message = Objects.toString(e.getMessage(), e.getClass().getSimpleName());
                            updateLocked(entry, "FAILED", entry.snapshot.progress(), "失败：" + message, null, message);
                        }
                        entry.finished = true;
                    }
                    } finally {
                        synchronized (entry) {
                            releaseCleanupLocked(entry);
                        }
                        if (dedupKey != null) {
                            activeByKey.remove(dedupKey, entry);
                        }
                        trimHistory();
                    }
                });
            } catch (RuntimeException | Error submitErr) {
                synchronized (entry) {
                    releaseCleanupLocked(entry);
                    updateLocked(entry, "FAILED", 0.0, "提交失败", null, submitErr.getMessage());
                    entry.finished = true;
                }
                if (dedupKey != null) activeByKey.remove(dedupKey, entry);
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
                entry.finished = true;
                releaseCleanupLocked(entry);
            } else if (!"CANCELLING".equals(st)) {
                updateLocked(entry, "CANCELLING", entry.snapshot.progress(), "正在取消…", null, null);
            }
            return entry.snapshot;
        }
    }

    private static void releaseCleanupLocked(Entry entry) {
        AutoCloseable cleanup = entry.cleanup;
        entry.cleanup = null;
        closeQuietly(cleanup);
    }

    private static void closeQuietly(AutoCloseable cleanup) {
        if (cleanup == null) return;
        try {
            cleanup.close();
        } catch (Exception ignored) {}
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

    @Override public void close() {
        executor.shutdownNow();
    }
}
