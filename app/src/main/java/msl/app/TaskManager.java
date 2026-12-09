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
    private final Deque<String> order = new ConcurrentLinkedDeque<>();

    private static final class Entry {
        volatile Snapshot snapshot;
        volatile Future<?> future;

        Entry(Snapshot snapshot) { this.snapshot = snapshot; }
    }

    Snapshot submit(String type, String title, Work work) {
        String id = UUID.randomUUID().toString();
        String now = Instant.now().toString();
        var initial = new Snapshot(id, type, title, "QUEUED", 0.0, "排队中…", now, now, null, null);
        var entry = new Entry(initial);
        tasks.put(id, entry);
        order.addFirst(id);
        trimHistory();
        entry.future = executor.submit(() -> {
            update(entry, "RUNNING", 0.02, "准备执行…", null, null);
            try {
                Object outcome = work.run((progress, stage) -> {
                    if (Thread.currentThread().isInterrupted()) return;
                    double clamped = progress < 0 ? -1.0 : Math.max(0.0, Math.min(1.0, progress));
                    update(entry, "RUNNING", clamped, stage == null ? "" : stage, null, null);
                });
                if (Thread.currentThread().isInterrupted()) {
                    update(entry, "CANCELLED", entry.snapshot.progress(), "任务已取消", null, "Cancelled");
                    return;
                }
                JsonNode tree = outcome == null ? null : Data.JSON.valueToTree(outcome);
                update(entry, "SUCCEEDED", 1.0, "已完成", tree, null);
            } catch (InterruptedException e) {
                Thread.currentThread().interrupt();
                update(entry, "CANCELLED", entry.snapshot.progress(), "任务已取消", null, "Cancelled");
            } catch (Exception e) {
                String message = Objects.toString(e.getMessage(), e.getClass().getSimpleName());
                update(entry, "FAILED", entry.snapshot.progress(), "失败：" + message, null, message);
            }
        });
        return entry.snapshot;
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
        var future = entry.future;
        if (future != null && !future.isDone()) {
            future.cancel(true);
            update(entry, "CANCELLED", entry.snapshot.progress(), "正在取消…", null, "Cancelled");
        }
        return entry.snapshot;
    }

    private void update(Entry entry, String state, double progress, String stage, JsonNode result, String error) {
        var prev = entry.snapshot;
        entry.snapshot = new Snapshot(prev.id(), prev.type(), prev.title(), state, progress, stage,
                prev.createdAt(), Instant.now().toString(), result, error);
    }

    private void trimHistory() {
        while (order.size() > MAX_TASKS) {
            String oldest = order.peekLast();
            if (oldest == null) break;
            var entry = tasks.get(oldest);
            if (entry != null && Set.of("QUEUED", "RUNNING").contains(entry.snapshot.state())) break;
            order.pollLast();
            tasks.remove(oldest);
        }
    }

    @Override public void close() {
        executor.shutdownNow();
    }
}
