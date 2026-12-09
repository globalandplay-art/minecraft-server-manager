package msl.app.ui;

import com.fasterxml.jackson.databind.JsonNode;
import javafx.application.Platform;
import msl.core.Data;
import java.util.List;
import java.util.Objects;
import java.util.concurrent.*;
import java.util.function.Consumer;

public final class DaemonClient implements AutoCloseable {
    @FunctionalInterface
    public interface RpcInvoker {
        JsonNode call(Data data, List<String> args) throws Exception;
    }

    private final Data data;
    private final RpcInvoker invoker;
    private final ExecutorService executor = Executors.newFixedThreadPool(4, Thread.ofPlatform().daemon().factory());

    public DaemonClient(Data data, RpcInvoker invoker) {
        this.data = data;
        this.invoker = invoker;
    }

    public Data data() { return data; }

    public void call(List<String> args, Consumer<JsonNode> onSuccess, Consumer<String> onError) {
        executor.execute(() -> {
            try {
                JsonNode res = invoker.call(data, args);
                Platform.runLater(() -> { if (onSuccess != null) onSuccess.accept(res); });
            } catch (Exception e) {
                String msg = Objects.toString(e.getMessage(), e.getClass().getSimpleName());
                Platform.runLater(() -> { if (onError != null) onError.accept(msg); });
            }
        });
    }

    public <T> void runAsync(Callable<T> work, Consumer<T> onSuccess, Consumer<String> onError) {
        executor.execute(() -> {
            try {
                T res = work.call();
                Platform.runLater(() -> { if (onSuccess != null) onSuccess.accept(res); });
            } catch (Exception e) {
                String msg = Objects.toString(e.getMessage(), e.getClass().getSimpleName());
                Platform.runLater(() -> { if (onError != null) onError.accept(msg); });
            }
        });
    }

    @Override public void close() {
        executor.shutdownNow();
    }
}
