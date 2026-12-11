package msl.core;

import org.junit.jupiter.api.Test;
import org.junit.jupiter.api.io.TempDir;
import java.io.ByteArrayInputStream;
import java.net.URI;
import java.nio.channels.FileChannel;
import java.nio.file.*;
import java.security.MessageDigest;
import java.util.*;
import java.util.concurrent.*;
import java.util.concurrent.atomic.AtomicBoolean;
import java.util.concurrent.atomic.AtomicInteger;
import java.util.concurrent.atomic.AtomicLong;
import static org.junit.jupiter.api.Assertions.*;

class DownloadsTest {
    @TempDir Path temp;

    @Test void parallelSlicesAssembleExactBytesAndMatchDigest() throws Exception {
        int totalSize = 2_400_000;
        byte[] expected = new byte[totalSize];
        new Random(42).nextBytes(expected);
        String sha256 = HexFormat.of().formatHex(MessageDigest.getInstance("SHA-256").digest(expected));

        Path part = temp.resolve("sample.part");
        try (var prealloc = FileChannel.open(part, StandardOpenOption.CREATE, StandardOpenOption.WRITE,
                StandardOpenOption.TRUNCATE_EXISTING)) {
            prealloc.truncate(totalSize);
        }

        int chunks = 4;
        long slice = totalSize / chunks;
        var transferred = new AtomicLong(0);
        var lastNs = new AtomicLong(0);
        ExecutorService pool = Executors.newFixedThreadPool(chunks);
        try {
            List<Future<Void>> futures = new ArrayList<>();
            for (int i = 0; i < chunks; i++) {
                final long start = i * slice;
                final long end = (i == chunks - 1) ? (totalSize - 1) : ((i + 1) * slice - 1);
                final int len = (int) (end - start + 1);
                byte[] chunkBytes = Arrays.copyOfRange(expected, (int) start, (int) end + 1);
                futures.add(pool.submit(() -> {
                    Downloads.writeSliceToFile(
                            new ByteArrayInputStream(chunkBytes),
                            part, start, len, totalSize, transferred, lastNs, null);
                    return null;
                }));
            }
            for (var f : futures) f.get();
        } finally {
            pool.shutdown();
        }

        assertEquals(totalSize, transferred.get());
        var downloads = new Downloads(temp.resolve("cache"));
        var artifact = new Downloads.Artifact(URI.create("https://cdn.modrinth.com/test.jar"), totalSize, sha256);
        assertTrue(downloads.matches(part, artifact));
    }

    @Test void p1_sharedDownloadCancelIsolationAndHandleRelease(@TempDir Path temp) throws Exception {
        byte[] payload = "shared-download-isolation-payload-0123456789".getBytes();
        String expectedSha = HexFormat.of().formatHex(MessageDigest.getInstance("SHA-256").digest(payload));
        Path cacheA = temp.resolve("cache-a");
        Path cacheB = temp.resolve("cache-b");

        // 1. Waiter cancelled: leader still completes cleanly
        {
            Path sharedCache = temp.resolve("cache-1");
            var dA = new Downloads(sharedCache);
            var dB = new Downloads(sharedCache);
            var artifact = new Downloads.Artifact(URI.create("https://example.invalid/waiter-cancel-" + UUID.randomUUID()),
                    payload.length, expectedSha);
            var leaderInside = new CountDownLatch(1);
            var allowLeaderFinish = new CountDownLatch(1);
            var waiterFailed = new AtomicBoolean(false);

            Thread tA = new Thread(() -> {
                try {
                    dA.fetchDeduplicated(artifact, null, dest -> {
                        leaderInside.countDown();
                        if (!allowLeaderFinish.await(5, TimeUnit.SECONDS)) throw new AssertionError("Timeout");
                        Files.write(dest, payload);
                        return dest;
                    });
                } catch (Throwable ignored) {}
            });
            tA.start();
            assertTrue(leaderInside.await(5, TimeUnit.SECONDS));

            Thread tB = new Thread(() -> {
                try {
                    dB.fetchDeduplicated(artifact, null, dest -> { throw new AssertionError("Waiter must not run work"); });
                } catch (InterruptedException e) {
                    waiterFailed.set(true);
                } catch (Throwable ignored) {}
            });
            tB.start();
            Thread.sleep(80);
            tB.interrupt();
            tB.join(3000);
            assertTrue(waiterFailed.get(), "Cancelled waiter must throw InterruptedException");

            allowLeaderFinish.countDown();
            tA.join(3000);
            assertTrue(Files.isRegularFile(sharedCache.resolve(expectedSha)), "Leader must complete after waiter cancelled");
        }

        // 2. Leader cancelled while waiter still active: waiter takes over and succeeds
        {
            Path sharedCache = temp.resolve("cache-2");
            var dA = new Downloads(sharedCache);
            var dB = new Downloads(sharedCache);
            var artifact = new Downloads.Artifact(URI.create("https://example.invalid/leader-cancel-" + UUID.randomUUID()),
                    payload.length, expectedSha);
            var leaderInside = new CountDownLatch(1);
            var attempts = new AtomicInteger(0);
            var leaderInterrupted = new AtomicBoolean(false);
            var waiterResult = new java.util.concurrent.atomic.AtomicReference<Path>();
            var waiterError = new java.util.concurrent.atomic.AtomicReference<Throwable>();

            Downloads.FetchWork work = dest -> {
                int attempt = attempts.incrementAndGet();
                if (attempt == 1) {
                    leaderInside.countDown();
                    Thread.sleep(5000);
                }
                Files.write(dest, payload);
                return dest;
            };

            Thread tA = new Thread(() -> {
                try {
                    dA.fetchDeduplicated(artifact, null, work);
                } catch (InterruptedException e) {
                    leaderInterrupted.set(true);
                } catch (Throwable t) {
                    waiterError.compareAndSet(null, t);
                }
            });
            tA.start();
            assertTrue(leaderInside.await(5, TimeUnit.SECONDS));

            Thread tB = new Thread(() -> {
                try {
                    waiterResult.set(dB.fetchDeduplicated(artifact, null, work));
                } catch (Throwable t) {
                    waiterError.set(t);
                }
            });
            tB.start();
            Thread.sleep(100);
            tA.interrupt();
            tA.join(3000);
            tB.join(5000);

            assertTrue(leaderInterrupted.get(), "Cancelled leader must receive InterruptedException");
            assertNull(waiterError.get(), "Waiter must survive leader cancellation and take over");
            assertNotNull(waiterResult.get(), "Waiter must finish download cleanly");
            assertArrayEquals(payload, Files.readAllBytes(waiterResult.get()));
        }

        // 3. Both leader & waiter cancelled: all file handles released so cache/parts delete cleanly
        {
            Path sharedCache = temp.resolve("cache-3");
            var dA = new Downloads(sharedCache);
            var dB = new Downloads(sharedCache);
            var artifact = new Downloads.Artifact(URI.create("https://example.invalid/both-cancel-" + UUID.randomUUID()),
                    payload.length, expectedSha);
            var leaderOpenedHandle = new CountDownLatch(1);
            var aDone = new AtomicBoolean(false);
            var bDone = new AtomicBoolean(false);

            Thread tA = new Thread(() -> {
                try {
                    dA.fetchDeduplicated(artifact, null, dest -> {
                        try (var ch = FileChannel.open(dest.resolveSibling(".part-handle-test"),
                                StandardOpenOption.CREATE, StandardOpenOption.WRITE)) {
                            leaderOpenedHandle.countDown();
                            Thread.sleep(5000);
                        }
                        return dest;
                    });
                } catch (InterruptedException e) {
                    aDone.set(true);
                } catch (Throwable ignored) {}
            });
            tA.start();
            assertTrue(leaderOpenedHandle.await(5, TimeUnit.SECONDS));

            Thread tB = new Thread(() -> {
                try {
                    dB.fetchDeduplicated(artifact, null, dest -> {
                        Files.write(dest, payload);
                        return dest;
                    });
                } catch (InterruptedException e) {
                    bDone.set(true);
                } catch (Throwable ignored) {}
            });
            tB.start();
            Thread.sleep(80);
            tA.interrupt();
            tB.interrupt();
            tA.join(3000);
            tB.join(3000);

            assertTrue(aDone.get() && bDone.get());
            Path partFile = sharedCache.resolve(".part-handle-test");
            if (Files.exists(partFile)) Files.delete(partFile);
        }
    }

    @Test void deduplicatesConcurrentFetchesAcrossDistinctDownloadsInstances() throws Exception {
        byte[] data = "concurrent-sakura-binary".getBytes();
        String sha256 = HexFormat.of().formatHex(MessageDigest.getInstance("SHA-256").digest(data));
        var artifact = new Downloads.Artifact(URI.create("https://nya.globalslb.net/client.exe"), data.length, sha256);

        Path sharedCache = temp.resolve("shared-cache");
        var d1 = new Downloads(sharedCache);
        var d2 = new Downloads(sharedCache);
        var entered = new CountDownLatch(1);
        var proceed = new CountDownLatch(1);
        var invocations = new java.util.concurrent.atomic.AtomicInteger();

        ExecutorService pool = Executors.newFixedThreadPool(2);
        try {
            Future<Path> f1 = pool.submit(() -> d1.fetchDeduplicated(artifact, null, dest -> {
                invocations.incrementAndGet();
                entered.countDown();
                assertTrue(proceed.await(3, TimeUnit.SECONDS));
                Files.write(dest, data);
                return dest;
            }));
            assertTrue(entered.await(3, TimeUnit.SECONDS));
            Future<Path> f2 = pool.submit(() -> d2.fetchDeduplicated(artifact, null, dest -> {
                invocations.incrementAndGet();
                Files.write(dest, data);
                return dest;
            }));
            Thread.sleep(50);
            proceed.countDown();
            assertEquals(f1.get(3, TimeUnit.SECONDS), f2.get(3, TimeUnit.SECONDS));
            assertEquals(1, invocations.get());
        } finally {
            pool.shutdown();
        }
    }
}
