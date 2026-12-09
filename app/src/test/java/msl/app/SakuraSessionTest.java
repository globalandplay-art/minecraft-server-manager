package msl.app;

import java.io.*;
import java.util.List;
import java.util.concurrent.*;
import java.util.concurrent.atomic.AtomicReference;
import msl.core.NetworkProvider;
import org.junit.jupiter.api.Test;
import static org.junit.jupiter.api.Assertions.*;

class SakuraSessionTest {
    @Test void waitsForReadinessAndClosesOwnedProcess() throws Exception {
        var game = new AtomicReference<>(SakuraSession.Game.STARTING);
        var launched = new CountDownLatch(1);
        var cleaned = new CountDownLatch(1);
        var child = new Child();
        try (var session = new SakuraSession(game::get, () -> () -> {
            launched.countDown();
            return child;
        }, cleaned::countDown)) {
            assertFalse(launched.await(150, TimeUnit.MILLISECONDS));
            game.set(SakuraSession.Game.READY);
            assertTrue(launched.await(3, TimeUnit.SECONDS));
            game.set(SakuraSession.Game.UNAVAILABLE);
            assertTrue(cleaned.await(3, TimeUnit.SECONDS));
            assertFalse(child.isAlive());
            assertEquals("STOPPED", session.state());
        }
    }

    @Test void cancellationDuringPreparationPreventsLaunch() throws Exception {
        var preparing = new CountDownLatch(1);
        var release = new CountDownLatch(1);
        var cleaned = new CountDownLatch(1);
        var starts = new java.util.concurrent.atomic.AtomicInteger();
        try (var session = new SakuraSession(() -> SakuraSession.Game.READY, () -> {
            preparing.countDown();
            try { release.await(); }
            catch (InterruptedException ignored) { Thread.currentThread().interrupt(); }
            return () -> {
                starts.incrementAndGet();
                return new Child();
            };
        }, cleaned::countDown)) {
            assertTrue(preparing.await(3, TimeUnit.SECONDS));
            session.close();
            release.countDown();
            assertTrue(cleaned.await(3, TimeUnit.SECONDS));
            assertEquals(0, starts.get());
        }
    }

    @Test void rejectsChangedPortAndOtherTunnel() throws Exception {
        var tunnel = new NetworkProvider.Tunnel("12", "test", "2", "tcp", "127.0.0.1", 25565, "1234", false);
        var inventory = new NetworkProvider.Inventory(List.of(), List.of(tunnel));
        SakuraSession.validate(inventory, "12", 25565);
        assertThrows(IOException.class, () -> SakuraSession.validate(inventory, "12", 25566));
        assertThrows(IOException.class, () -> SakuraSession.validate(inventory, "13", 25565));
    }

    private static final class Child extends Process {
        private final CountDownLatch exited = new CountDownLatch(1);
        @Override public OutputStream getOutputStream() { return OutputStream.nullOutputStream(); }
        @Override public InputStream getInputStream() { return InputStream.nullInputStream(); }
        @Override public InputStream getErrorStream() { return InputStream.nullInputStream(); }
        @Override public int waitFor() throws InterruptedException { exited.await(); return 0; }
        @Override public boolean waitFor(long timeout, TimeUnit unit) throws InterruptedException {
            return exited.await(timeout, unit);
        }
        @Override public boolean isAlive() { return exited.getCount() > 0; }
        @Override public int exitValue() { if (isAlive()) throw new IllegalThreadStateException(); return 0; }
        @Override public void destroy() { exited.countDown(); }
    }
}
