package msl.core;

import com.fasterxml.jackson.databind.JsonNode;
import java.io.*;
import java.net.*;
import java.net.http.*;
import java.nio.charset.StandardCharsets;
import java.nio.file.*;
import java.security.*;
import java.time.Duration;
import java.util.HexFormat;
import java.util.Locale;
import java.util.Set;

public final class Downloads {
    private static final long MAX_ARTIFACT_BYTES = 512L * 1024 * 1024;
    private static final int MAX_ATTEMPTS = 3;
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

    public Path fetch(Artifact artifact, Set<String> hosts, ProgressListener progress)
            throws IOException, InterruptedException {
        Path file = cache.resolve(artifact.hash());
        if (Files.exists(file, LinkOption.NOFOLLOW_LINKS) && matches(file, artifact)) {
            if (progress != null) progress.onProgress(Files.size(file), Files.size(file), "已命中本地缓存");
            return file;
        }
        Path part = cache.resolve(".part-" + artifact.hash());
        IOException lastError = null;
        for (int attempt = 1; attempt <= MAX_ATTEMPTS; attempt++) {
            try {
                long existing = Files.isRegularFile(part, LinkOption.NOFOLLOW_LINKS) ? Files.size(part) : 0L;
                if (artifact.size() > 0 && existing > artifact.size()) {
                    Files.deleteIfExists(part);
                    existing = 0L;
                }
                if (existing == 0L || artifact.size() <= 0 || existing < artifact.size()) {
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

    private void downloadPart(Artifact artifact, Set<String> hosts, Path part, long resumeFrom,
                              ProgressListener progress) throws IOException, InterruptedException {
        long maxAllowed = artifact.size() > 0 ? artifact.size() : MAX_ARTIFACT_BYTES;
        try (var response = openStream(artifact.uri(), hosts, resumeFrom)) {
            boolean append = resumeFrom > 0 && response.partial();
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
        for (int redirects = 0; redirects <= 5; redirects++) {
            if (!"https".equals(uri.getScheme()) || uri.getHost() == null || !hosts.contains(uri.getHost())
                    || uri.getUserInfo() != null || (uri.getPort() != -1 && uri.getPort() != 443)) {
                throw new IOException("Unapproved artifact host: " + uri.getHost());
            }
            var builder = HttpRequest.newBuilder(uri).timeout(Duration.ofSeconds(30))
                    .header("User-Agent", userAgent).GET();
            if (resumeFrom > 0) builder.header("Range", "bytes=" + resumeFrom + "-");
            var response = client.send(builder.build(), HttpResponse.BodyHandlers.ofInputStream());
            int status = response.statusCode();
            if (status == 200 || status == 206) {
                long length = response.headers().firstValueAsLong("Content-Length").orElse(-1L);
                return new StreamResponse(response.body(), status == 206, length);
            }
            response.body().close();
            if (status == 416 && resumeFrom > 0) {
                // Range not satisfiable (e.g. file already complete or server changed); restart from 0
                resumeFrom = 0;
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
