package msl.core;

import com.fasterxml.jackson.databind.JsonNode;
import java.io.*;
import java.net.*;
import java.net.http.*;
import java.nio.ByteBuffer;
import java.nio.channels.FileChannel;
import java.nio.charset.StandardCharsets;
import java.nio.file.*;
import java.security.*;
import java.time.Duration;
import java.util.ArrayList;
import java.util.HexFormat;
import java.util.List;
import java.util.Locale;
import java.util.Set;
import java.util.concurrent.*;
import java.util.concurrent.atomic.AtomicInteger;
import java.util.concurrent.atomic.AtomicLong;

public final class Downloads {
    private static final long MAX_ARTIFACT_BYTES = 512L * 1024 * 1024;
    private static final long SEGMENTED_THRESHOLD_BYTES = 2L * 1024 * 1024;
    private static final long MIN_SEGMENT_BYTES = 512L * 1024;
    private static final int SEGMENT_WORKERS = 4;
    private static final int MAX_ATTEMPTS = 3;

    private static final AtomicInteger THREAD_SEQ = new AtomicInteger(1);
    private static final ExecutorService DOWNLOAD_POOL = Executors.newFixedThreadPool(SEGMENT_WORKERS, r -> {
        Thread t = new Thread(r, "msl-dl-" + THREAD_SEQ.getAndIncrement());
        t.setDaemon(true);
        return t;
    });

    private static final ConcurrentHashMap<Path, CompletableFuture<Path>> GLOBAL_IN_FLIGHT = new ConcurrentHashMap<>();

    private static final class LeaderCancelledException extends RuntimeException {}
    private final HttpClient client;
    private final Path cache;
    private final String userAgent;

    @FunctionalInterface
    public interface ProgressListener {
        void onProgress(long downloadedBytes, long totalBytes, String detail);
    }

    public Downloads(Path cache) throws IOException {
        this(cache, "MSL/0.2 (https://github.com/globalandplay-art/minecraft-server-manager)");
    }

    Downloads(Path cache, String userAgent) throws IOException {
        this.cache = cache;
        this.userAgent = userAgent;
        Data.privateDirectory(cache);
        client = httpClient();
    }

    static HttpClient httpClient() throws IOException {
        var builder = HttpClient.newBuilder().connectTimeout(Duration.ofSeconds(15));
        String proxy = System.getenv("https_proxy");
        if (proxy == null || proxy.isBlank()) proxy = System.getenv("HTTPS_PROXY");
        if (proxy != null && !proxy.isBlank()) {
            URI uri = URI.create(proxy.contains("://") ? proxy : "http://" + proxy);
            if (uri.getHost() == null || uri.getUserInfo() != null || !"http".equals(uri.getScheme())) {
                throw new IOException("Expected an HTTP proxy endpoint without embedded credentials");
            }
            builder.proxy(ProxySelector.of(new InetSocketAddress(uri.getHost(), uri.getPort() < 0 ? 80 : uri.getPort())));
        }
        return builder.build();
    }

    public JsonNode json(URI uri, Set<String> hosts) throws IOException, InterruptedException {
        return Data.JSON.readTree(textBytes(uri, hosts, 16 * 1024 * 1024));
    }

    public String text(URI uri, Set<String> hosts, int maxBytes) throws IOException, InterruptedException {
        return new String(textBytes(uri, hosts, maxBytes), StandardCharsets.UTF_8);
    }

    private byte[] textBytes(URI uri, Set<String> hosts, int maxBytes) throws IOException, InterruptedException {
        IOException last = null;
        for (int attempt = 1; attempt <= MAX_ATTEMPTS; attempt++) {
            try (var response = openStream(uri, hosts, -1)) {
                var bytes = response.stream().readNBytes(maxBytes + 1);
                if (bytes.length > maxBytes) throw new IOException("Metadata size exceeds limit");
                return bytes;
            } catch (IOException e) {
                last = e;
                if (attempt == MAX_ATTEMPTS || isNonRetryable(e)) throw e;
                Thread.sleep(1000L * attempt);
            }
        }
        throw last;
    }

    public Path fetch(Artifact artifact, Set<String> hosts) throws IOException, InterruptedException {
        return fetch(artifact, hosts, null);
    }

    @FunctionalInterface
    interface FetchWork {
        Path run(Path destination) throws IOException, InterruptedException;
    }

    public Path fetch(Artifact artifact, Set<String> hosts, ProgressListener progress)
            throws IOException, InterruptedException {
        return fetchDeduplicated(artifact, progress, file -> fetchInternal(artifact, hosts, file, progress));
    }

    Path fetchDeduplicated(Artifact artifact, ProgressListener progress, FetchWork work)
            throws IOException, InterruptedException {
        Path file = cache.toAbsolutePath().normalize().resolve(artifact.hash());
        while (true) {
            if (Files.exists(file, LinkOption.NOFOLLOW_LINKS) && matches(file, artifact)) {
                if (progress != null) progress.onProgress(Files.size(file), Files.size(file), "已命中本地缓存");
                return file;
            }

            // Deduplicate concurrent fetches across all Downloads instances targeting the same cache + digest
            // so .part files are never truncated, overwritten, or moved by two simultaneous tasks.
            var mine = new CompletableFuture<Path>();
            CompletableFuture<Path> existingFuture = GLOBAL_IN_FLIGHT.putIfAbsent(file, mine);
            if (existingFuture != null) {
                if (progress != null) progress.onProgress(-1, artifact.size(), "正在等待同文件下载完成…");
                try {
                    Path shared = existingFuture.get();
                    if (progress != null && Files.exists(shared, LinkOption.NOFOLLOW_LINKS)) {
                        long sz = Files.size(shared);
                        progress.onProgress(sz, sz, "已完成下载");
                    }
                    return shared;
                } catch (ExecutionException e) {
                    if (e.getCause() instanceof LeaderCancelledException) {
                        if (Thread.currentThread().isInterrupted()) throw new InterruptedException();
                        continue;
                    }
                    if (e.getCause() instanceof IOException io) throw io;
                    if (e.getCause() instanceof InterruptedException ie) throw ie;
                    throw new IOException("Parallel download failed", e.getCause());
                }
            }

            try {
                Path result = work.run(file);
                GLOBAL_IN_FLIGHT.remove(file, mine);
                mine.complete(result);
                return result;
            } catch (InterruptedException e) {
                GLOBAL_IN_FLIGHT.remove(file, mine);
                mine.completeExceptionally(new LeaderCancelledException());
                throw e;
            } catch (IOException | RuntimeException | Error e) {
                GLOBAL_IN_FLIGHT.remove(file, mine);
                mine.completeExceptionally(e);
                throw e;
            } finally {
                GLOBAL_IN_FLIGHT.remove(file, mine);
            }
        }
    }

    private Path fetchInternal(Artifact artifact, Set<String> hosts, Path file, ProgressListener progress)
            throws IOException, InterruptedException {
        Path part = cache.resolve(".part-" + artifact.hash());
        IOException lastError = null;
        for (int attempt = 1; attempt <= MAX_ATTEMPTS; attempt++) {
            try {
                long existing = Files.isRegularFile(part, LinkOption.NOFOLLOW_LINKS) ? Files.size(part) : 0L;
                if (artifact.size() > 0 && existing > artifact.size()) {
                    Files.deleteIfExists(part);
                    existing = 0L;
                }
                if (existing == 0L && artifact.size() >= SEGMENTED_THRESHOLD_BYTES) {
                    downloadSegmentedOrSingle(artifact, hosts, part, progress);
                } else if (existing == 0L || artifact.size() <= 0 || existing < artifact.size()) {
                    downloadPart(artifact, hosts, part, existing, progress);
                }
                if (!matches(part, artifact)) {
                    Files.deleteIfExists(part);
                    throw new IOException("Artifact failed size or digest verification");
                }
                return Files.move(part, file, StandardCopyOption.ATOMIC_MOVE, StandardCopyOption.REPLACE_EXISTING);
            } catch (IOException e) {
                lastError = e;
                if (attempt == MAX_ATTEMPTS || isNonRetryable(e)) throw e;
                if (progress != null) progress.onProgress(
                        Files.isRegularFile(part, LinkOption.NOFOLLOW_LINKS) ? Files.size(part) : 0L,
                        artifact.size(), "连接中断，准备第 " + (attempt + 1) + " 次重试…");
                Thread.sleep(1000L << (attempt - 1));
            }
        }
        throw lastError;
    }

    void downloadSegmentedOrSingle(Artifact artifact, Set<String> hosts, Path part, ProgressListener progress)
            throws IOException, InterruptedException {
        long size = artifact.size();
        int chunks = (int) Math.min(SEGMENT_WORKERS, Math.max(1, (size + MIN_SEGMENT_BYTES - 1) / MIN_SEGMENT_BYTES));
        if (chunks <= 1) {
            downloadPart(artifact, hosts, part, 0L, progress);
            return;
        }

        long slice = size / chunks;
        long firstEnd = slice - 1;
        try (var firstResp = openStreamRange(artifact.uri(), hosts, 0L, firstEnd)) {
            if (!firstResp.partial()) {
                // Server ignored Range and returned 200 full body; write sequentially using this open stream.
                writeFullStream(firstResp, artifact, part, 0L, false, progress);
                return;
            }

            try (var prealloc = FileChannel.open(part, StandardOpenOption.CREATE, StandardOpenOption.WRITE,
                    StandardOpenOption.TRUNCATE_EXISTING)) {
                prealloc.truncate(size);
            }

            var transferred = new AtomicLong(0);
            var lastReportNs = new AtomicLong(0);
            var abortLock = new Object();
            boolean[] aborted = {false};
            var activeWorkers = new Phaser(1);
            Set<Closeable> openStreams = ConcurrentHashMap.newKeySet();

            List<Callable<Void>> workers = new ArrayList<>(chunks - 1);
            for (int i = 1; i < chunks; i++) {
                final long start = i * slice;
                final long end = (i == chunks - 1) ? (size - 1) : ((i + 1) * slice - 1);
                workers.add(() -> {
                    synchronized (abortLock) {
                        if (aborted[0] || Thread.currentThread().isInterrupted()) return null;
                        activeWorkers.register();
                    }
                    try {
                        try (var resp = openStreamRange(artifact.uri(), hosts, start, end)) {
                            openStreams.add(resp);
                            try {
                                synchronized (abortLock) {
                                    if (aborted[0] || Thread.currentThread().isInterrupted()) return null;
                                }
                                if (!resp.partial()) {
                                    throw new IOException("Expected 206 Partial Content for range " + start + "-" + end);
                                }
                                writeSliceToFile(resp.stream(), part, start, end - start + 1, size, transferred, lastReportNs, progress);
                            } finally {
                                openStreams.remove(resp);
                            }
                        }
                        return null;
                    } finally {
                        activeWorkers.arriveAndDeregister();
                    }
                });
            }

            List<Future<Void>> futures = new ArrayList<>(workers.size());
            for (Callable<Void> task : workers) {
                futures.add(DOWNLOAD_POOL.submit(task));
            }

            try {
                writeSliceToFile(firstResp.stream(), part, 0L, firstEnd + 1, size, transferred, lastReportNs, progress);
                for (Future<Void> f : futures) {
                    try {
                        f.get();
                    } catch (ExecutionException e) {
                        if (e.getCause() instanceof IOException io) throw io;
                        if (e.getCause() instanceof InterruptedException ie) throw ie;
                        throw new IOException("Segmented range download failed", e.getCause());
                    }
                }
            } catch (IOException | InterruptedException | RuntimeException | Error e) {
                synchronized (abortLock) {
                    aborted[0] = true;
                }
                for (Future<Void> f : futures) f.cancel(true);
                for (Closeable stream : openStreams) {
                    try { stream.close(); } catch (IOException ignored) {}
                }
                try { firstResp.close(); } catch (IOException ignored) {}
                boolean wasInterrupted = Thread.interrupted();
                try {
                    activeWorkers.arriveAndAwaitAdvance();
                } finally {
                    if (wasInterrupted) Thread.currentThread().interrupt();
                }
                deleteQuietly(part);
                throw e;
            }

            if (transferred.get() != size) {
                deleteQuietly(part);
                throw new IOException("Incomplete parallel download: expected " + size + " bytes, got " + transferred.get());
            }
        }
    }

    private static void deleteQuietly(Path path) {
        try {
            Files.deleteIfExists(path);
        } catch (IOException ignored) {
            // Preserve the original download failure rather than masking it with cleanup errors.
        }
    }

    static void writeSliceToFile(InputStream in, Path part, long startOffset, long expectedBytes,
                                 long totalBytes, AtomicLong transferred, AtomicLong lastReportNs,
                                 ProgressListener progress) throws IOException, InterruptedException {
        try (var channel = FileChannel.open(part, StandardOpenOption.WRITE)) {
            byte[] buffer = new byte[64 * 1024];
            long written = 0;
            while (written < expectedBytes) {
                if (Thread.currentThread().isInterrupted()) throw new InterruptedException();
                int toRead = (int) Math.min(buffer.length, expectedBytes - written);
                int n = in.read(buffer, 0, toRead);
                if (n == -1) break;
                var bb = ByteBuffer.wrap(buffer, 0, n);
                long pos = startOffset + written;
                while (bb.hasRemaining()) {
                    int w = channel.write(bb, pos);
                    pos += w;
                }
                written += n;
                long totalNow = transferred.addAndGet(n);
                if (progress != null) {
                    long now = System.nanoTime();
                    long prev = lastReportNs.get();
                    if (totalNow == totalBytes || (now - prev > 150_000_000L && lastReportNs.compareAndSet(prev, now))) {
                        progress.onProgress(totalNow, totalBytes, "多线程并发下载中");
                    }
                }
            }
            if (written != expectedBytes) {
                throw new IOException("Incomplete range slice at offset " + startOffset + ": " + written + "/" + expectedBytes);
            }
        }
    }

    private void downloadPart(Artifact artifact, Set<String> hosts, Path part, long resumeFrom,
                              ProgressListener progress) throws IOException, InterruptedException {
        try (var response = openStream(artifact.uri(), hosts, resumeFrom)) {
            writeFullStream(response, artifact, part, resumeFrom, resumeFrom > 0 && response.partial(), progress);
        }
    }

    private static void writeFullStream(StreamResponse response, Artifact artifact, Path part, long resumeFrom,
                                        boolean append, ProgressListener progress) throws IOException, InterruptedException {
        long maxAllowed = artifact.size() > 0 ? artifact.size() : MAX_ARTIFACT_BYTES;
        long count = append ? resumeFrom : 0L;
        long total = artifact.size() > 0 ? artifact.size()
                : (response.contentLength() > 0 ? count + response.contentLength() : -1L);
        OpenOption[] options = append
                ? new OpenOption[]{StandardOpenOption.CREATE, StandardOpenOption.WRITE, StandardOpenOption.APPEND}
                : new OpenOption[]{StandardOpenOption.CREATE, StandardOpenOption.WRITE, StandardOpenOption.TRUNCATE_EXISTING};
        try (var out = Files.newOutputStream(part, options)) {
            byte[] buffer = new byte[64 * 1024];
            long lastReport = 0;
            for (int n; (n = response.stream().read(buffer)) != -1;) {
                if (Thread.currentThread().isInterrupted()) throw new InterruptedException();
                count += n;
                if (count > maxAllowed) throw new IOException("Artifact exceeds declared size");
                out.write(buffer, 0, n);
                long now = System.nanoTime();
                if (progress != null && (now - lastReport > 150_000_000L || (total > 0 && count == total))) {
                    progress.onProgress(count, total, append ? "断点续传中" : "下载中");
                    lastReport = now;
                }
            }
        }
        if (artifact.size() > 0 && count != artifact.size()) {
            throw new IOException("Incomplete download: expected " + artifact.size() + " bytes, got " + count);
        }
    }

    public boolean matches(Path file, Artifact artifact) throws IOException {
        if (!Files.isRegularFile(file, LinkOption.NOFOLLOW_LINKS)) return false;
        long size = Files.size(file);
        if (size <= 0 || size > MAX_ARTIFACT_BYTES) return false;
        if (artifact.size() > 0 && size != artifact.size()) return false;
        var digest = digest(artifact);
        try (var input = new DigestInputStream(Files.newInputStream(file), digest)) {
            input.transferTo(OutputStream.nullOutputStream());
        }
        return artifact.hash().equals(HexFormat.of().formatHex(digest.digest()));
    }

    private static MessageDigest digest(Artifact artifact) {
        try {
            return MessageDigest.getInstance(switch (artifact.hash().length()) {
                case 40 -> "SHA-1";
                case 128 -> "SHA-512";
                default -> "SHA-256";
            });
        } catch (NoSuchAlgorithmException e) {
            throw new IllegalStateException(e);
        }
    }

    private record StreamResponse(InputStream stream, boolean partial, long contentLength) implements Closeable {
        @Override public void close() throws IOException { stream.close(); }
    }

    private StreamResponse openStream(URI uri, Set<String> hosts, long resumeFrom) throws IOException, InterruptedException {
        return openStreamRange(uri, hosts, resumeFrom, -1L);
    }

    private StreamResponse openStreamRange(URI uri, Set<String> hosts, long rangeStart, long rangeEnd)
            throws IOException, InterruptedException {
        for (int redirects = 0; redirects <= 5; redirects++) {
            if (!"https".equals(uri.getScheme()) || uri.getHost() == null || !hosts.contains(uri.getHost())
                    || uri.getUserInfo() != null || (uri.getPort() != -1 && uri.getPort() != 443)) {
                throw new IOException("Unapproved artifact host: " + uri.getHost());
            }
            var builder = HttpRequest.newBuilder(uri).timeout(Duration.ofSeconds(30))
                    .header("User-Agent", userAgent).GET();
            if (rangeStart >= 0 && rangeEnd >= rangeStart) {
                builder.header("Range", "bytes=" + rangeStart + "-" + rangeEnd);
            } else if (rangeStart > 0) {
                builder.header("Range", "bytes=" + rangeStart + "-");
            }
            var response = client.send(builder.build(), HttpResponse.BodyHandlers.ofInputStream());
            int status = response.statusCode();
            if (status == 200 || status == 206) {
                long length = response.headers().firstValueAsLong("Content-Length").orElse(-1L);
                return new StreamResponse(response.body(), status == 206, length);
            }
            response.body().close();
            if (status == 416 && rangeStart > 0) {
                // Range not satisfiable; retry without range
                rangeStart = -1;
                rangeEnd = -1;
                continue;
            }
            if (Set.of(301, 302, 303, 307, 308).contains(status)) {
                uri = uri.resolve(response.headers().firstValue("Location").orElseThrow());
            } else {
                throw new IOException("HTTP " + status + " from " + uri.getHost());
            }
        }
        throw new IOException("Too many redirects");
    }

    private static boolean isNonRetryable(IOException e) {
        String message = e.getMessage();
        return message != null && (message.startsWith("Unapproved artifact host")
                || message.startsWith("HTTP 400") || message.startsWith("HTTP 401")
                || message.startsWith("HTTP 403") || message.startsWith("HTTP 404")
                || message.startsWith("Metadata size exceeds limit")
                || message.startsWith("Artifact exceeds declared size"));
    }

    public record Artifact(URI uri, long size, String hash) {
        public Artifact {
            hash = hash == null ? "" : hash.trim().toLowerCase(Locale.ROOT);
            if ((size != -1 && (size <= 0 || size > MAX_ARTIFACT_BYTES))
                    || !hash.matches("[a-f0-9]{40}|[a-f0-9]{64}|[a-f0-9]{128}")) {
                throw new IllegalArgumentException("Invalid artifact size or digest");
            }
        }
    }
}
