package msl.core;

import com.fasterxml.jackson.databind.JsonNode;
import java.io.*;
import java.net.*;
import java.net.http.*;
import java.nio.file.*;
import java.security.*;
import java.time.Duration;
import java.util.HexFormat;
import java.util.Set;

public final class Downloads {
    private final HttpClient client;
    private final Path cache;
    private final String userAgent;

    public Downloads(Path cache) throws IOException {
        this(cache, "MSL-Development/0.1");
    }

    Downloads(Path cache, String userAgent) throws IOException {
        this.cache = cache;
        this.userAgent = userAgent;
        Data.privateDirectory(cache);
        client = httpClient();
    }

    static HttpClient httpClient() throws IOException {
        var builder = HttpClient.newBuilder().connectTimeout(Duration.ofSeconds(12));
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
        try (var input = open(uri, hosts)) {
            var bytes = input.readNBytes(16 * 1024 * 1024 + 1);
            if (bytes.length > 16 * 1024 * 1024) throw new IOException("Metadata size exceeds limit");
            return Data.JSON.readTree(bytes);
        }
    }

    public Path fetch(Artifact artifact, Set<String> hosts) throws IOException, InterruptedException {
        Path file = cache.resolve(artifact.hash());
        if (Files.exists(file, LinkOption.NOFOLLOW_LINKS) && matches(file, artifact)) return file;
        Path part = Files.createTempFile(cache, ".download-", ".part");
        try {
            var digest = digest(artifact);
            try (var in = open(artifact.uri(), hosts);
                 var out = new DigestOutputStream(Files.newOutputStream(part), digest)) {
                byte[] buffer = new byte[64 * 1024];
                long count = 0;
                for (int n; (n = in.read(buffer)) != -1;) {
                    if (Thread.currentThread().isInterrupted()) throw new InterruptedException();
                    count += n;
                    if (count > artifact.size()) throw new IOException("Artifact exceeds declared size");
                    out.write(buffer, 0, n);
                }
                if (count != artifact.size() || !artifact.hash().equals(HexFormat.of().formatHex(digest.digest()))) {
                    throw new IOException("Artifact failed size or digest verification");
                }
            }
            return Files.move(part, file, StandardCopyOption.ATOMIC_MOVE, StandardCopyOption.REPLACE_EXISTING);
        } finally {
            Files.deleteIfExists(part);
        }
    }

    boolean matches(Path file, Artifact artifact) throws IOException {
        if (!Files.isRegularFile(file, LinkOption.NOFOLLOW_LINKS) || Files.size(file) != artifact.size()) return false;
        var digest = digest(artifact);
        try (var input = new DigestInputStream(Files.newInputStream(file), digest)) {
            input.transferTo(OutputStream.nullOutputStream());
        }
        return artifact.hash().equals(HexFormat.of().formatHex(digest.digest()));
    }

    private static MessageDigest digest(Artifact artifact) {
        try { return MessageDigest.getInstance(switch (artifact.hash().length()) { case 40 -> "SHA-1"; case 128 -> "SHA-512"; default -> "SHA-256"; }); }
        catch (NoSuchAlgorithmException e) { throw new IllegalStateException(e); }
    }

    private InputStream open(URI uri, Set<String> hosts) throws IOException, InterruptedException {
        for (int redirects = 0; redirects <= 5; redirects++) {
            if (!"https".equals(uri.getScheme()) || uri.getHost() == null || !hosts.contains(uri.getHost())
                    || uri.getUserInfo() != null || (uri.getPort() != -1 && uri.getPort() != 443)) {
                throw new IOException("Unapproved artifact host");
            }
            var request = HttpRequest.newBuilder(uri).timeout(Duration.ofSeconds(30))
                    .header("User-Agent", userAgent).GET().build();
            var response = client.send(request, HttpResponse.BodyHandlers.ofInputStream());
            if (response.statusCode() == 200) return response.body();
            response.body().close();
            if (Set.of(301, 302, 303, 307, 308).contains(response.statusCode())) {
                uri = uri.resolve(response.headers().firstValue("Location").orElseThrow());
            } else {
                throw new IOException("HTTP " + response.statusCode() + " from " + uri.getHost());
            }
        }
        throw new IOException("Too many redirects");
    }

    public record Artifact(URI uri, long size, String hash) {
        public Artifact {
            if (size <= 0 || size > 512L * 1024 * 1024 || !hash.matches("[a-f0-9]{40}|[a-f0-9]{64}|[a-f0-9]{128}"))
                throw new IllegalArgumentException("Invalid artifact size or digest");
        }
    }
}
