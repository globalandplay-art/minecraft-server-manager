package msl.app;

import com.fasterxml.jackson.databind.JsonNode;
import msl.core.Data;
import java.io.*;
import java.net.*;
import java.nio.charset.StandardCharsets;
import java.nio.file.Path;
import java.security.*;
import java.util.*;
import java.util.concurrent.*;

final class LocalRpc implements AutoCloseable {
    static final int MAX_MESSAGE = 1024 * 1024;
    private final ServerSocket server;
    private final ExecutorService workers = Executors.newFixedThreadPool(8);
    private final Endpoint endpoint;
    private final Thread listener;

    record Endpoint(String identity, int port, String key, long pid, String started) {
        boolean processMatches() {
            return ProcessHandle.of(pid).filter(ProcessHandle::isAlive)
                    .flatMap(p -> p.info().startInstant()).map(i -> i.toString().equals(started)).orElse(false);
        }
    }
    record Request(String identity, String key, List<String> args) {}
    record Response(JsonNode result, String error) {}

    interface Handler { Object handle(List<String> args) throws Exception; }

    LocalRpc(String identity, Handler handler) throws IOException {
        byte[] secret = new byte[32];
        new SecureRandom().nextBytes(secret);
        server = new ServerSocket();
        server.bind(new InetSocketAddress("127.0.0.1", 0), 16);
        var current = ProcessHandle.current();
        endpoint = new Endpoint(identity, server.getLocalPort(), HexFormat.of().formatHex(secret), current.pid(),
                current.info().startInstant().orElseThrow().toString());
        listener = Thread.ofPlatform().daemon().start(() -> accept(handler));
    }

    void publish(Path path) throws IOException { Data.write(path, endpoint); }

    private void accept(Handler handler) {
        var slots = new Semaphore(8);
        while (!server.isClosed()) {
            try {
                var socket = server.accept();
                if (!slots.tryAcquire()) {
                    socket.close();
                    continue;
                }
                workers.execute(() -> {
                    try (socket) {
                        socket.setSoTimeout(5000);
                        var request = decode(socket, Request.class);
                        var response = respond(handler, request);
                        encode(socket, response);
                    } catch (IOException | RuntimeException ignored) {
                        // A malformed or disconnected peer can't terminate the listener.
                    } finally {
                        slots.release();
                    }
                });
            } catch (IOException | RejectedExecutionException e) {
                if (!server.isClosed()) System.err.println("Local listener failed: " + e.getMessage());
            }
        }
    }

    private Response respond(Handler handler, Request request) {
        if (!endpoint.identity().equals(request.identity()) || request.key() == null ||
                !MessageDigest.isEqual(endpoint.key().getBytes(StandardCharsets.US_ASCII),
                        request.key().getBytes(StandardCharsets.US_ASCII))) {
            return new Response(null, "Unauthorized");
        }
        try {
            return new Response(Data.JSON.valueToTree(handler.handle(List.copyOf(request.args()))), null);
        } catch (InterruptedException e) {
            Thread.currentThread().interrupt();
            return new Response(null, "Operation interrupted");
        } catch (Exception e) {
            return new Response(null, Objects.toString(e.getMessage(), e.getClass().getSimpleName()));
        }
    }

    static JsonNode call(Path file, String identity, List<String> args, int timeout) throws IOException {
        return call(readEndpoint(file, identity), args, timeout);
    }

    static Endpoint readEndpoint(Path file, String identity) throws IOException {
        var endpoint = Data.read(file, Endpoint.class);
        if (!identity.equals(endpoint.identity()) || !endpoint.processMatches())
            throw new IOException("Local process identity could not be verified");
        return endpoint;
    }

    static JsonNode call(Endpoint endpoint, List<String> args, int timeout) throws IOException {
        try (var socket = new Socket()) {
            socket.connect(new InetSocketAddress("127.0.0.1", endpoint.port()), 1000);
            socket.setSoTimeout(timeout);
            encode(socket, new Request(endpoint.identity(), endpoint.key(), args));
            var response = decode(socket, Response.class);
            if (response.error() != null) throw new CommandException(response.error());
            return response.result();
        }
    }

    private static void encode(Socket socket, Object value) throws IOException {
        byte[] bytes = Data.JSON.writeValueAsBytes(value);
        if (bytes.length > MAX_MESSAGE) throw new IOException("Control message too large");
        var out = new DataOutputStream(socket.getOutputStream());
        out.writeInt(bytes.length);
        out.write(bytes);
        out.flush();
    }

    private static <T> T decode(Socket socket, Class<T> kind) throws IOException {
        var in = new DataInputStream(socket.getInputStream());
        int length = in.readInt();
        if (length < 1 || length > MAX_MESSAGE) throw new IOException("Invalid control message length");
        byte[] bytes = in.readNBytes(length);
        if (bytes.length != length) throw new EOFException();
        return Data.JSON.readValue(bytes, kind);
    }

    @Override public void close() throws IOException {
        server.close();
        workers.shutdown();
    }

    static final class CommandException extends IOException {
        CommandException(String message) { super(message); }
    }
}
