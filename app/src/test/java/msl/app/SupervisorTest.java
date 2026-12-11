package msl.app;

import com.fasterxml.jackson.databind.JsonNode;
import msl.core.Data;
import org.junit.jupiter.api.Test;
import org.junit.jupiter.api.io.TempDir;

import java.io.*;
import java.nio.file.*;
import java.util.*;
import java.util.concurrent.TimeUnit;

import static org.junit.jupiter.api.Assertions.*;

class SupervisorTest {
    @TempDir Path temp;

    public static final class FakeServer {
        public static void main(String[] args) throws Exception {
            String mode = args.length > 0 ? args[0] : "interactive";
            Path counterFile = args.length > 1 ? Path.of(args[1]) : null;
            if (counterFile != null) {
                int prev = Files.exists(counterFile) ? Integer.parseInt(Files.readString(counterFile).trim()) : 0;
                Files.writeString(counterFile, Integer.toString(prev + 1));
            }
            System.out.println("[FakeServer] For help, type \"help\"");
            System.out.flush();
            if ("crash".equals(mode)) {
                System.exit(1);
            }
            try (var reader = new BufferedReader(new InputStreamReader(System.in))) {
                String line;
                while ((line = reader.readLine()) != null) {
                    if (line.trim().equalsIgnoreCase("stop")) {
                        System.out.println("[FakeServer] Stopping the server");
                        System.out.flush();
                        System.exit(0);
                    }
                }
            }
        }
    }

    private static String javaExe() {
        return Path.of(System.getProperty("java.home"), "bin",
                System.getProperty("os.name").toLowerCase(Locale.ROOT).startsWith("windows") ? "java.exe" : "java")
                .toString();
    }

    private static List<String> fakeServerCmd(String mode, Path counterFile) {
        String cp = System.getProperty("java.class.path");
        return List.of(javaExe(), "-cp", cp, FakeServer.class.getName(), mode, counterFile.toString());
    }

    @Test void p1_stopDuringAutoRestartBackoffCancelsPendingRespawn() throws Exception {
        var data = new Data(temp.resolve("sup-backoff"));
        UUID id = UUID.randomUUID();
        Path dir = data.instance(id);
        Path server = Files.createDirectories(dir.resolve("server"));
        Files.writeString(server.resolve("server.jar"), "dummy");
        Files.writeString(server.resolve("eula.txt"), "eula=true\n");
        Files.writeString(server.resolve("server.properties"),
                "server-ip=127.0.0.1\nserver-port=25565\nonline-mode=true\nenable-rcon=false\nenable-query=false\nenable-status=true\n");
        Data.write(dir.resolve("instance.json"),
                new Data.Instance(id, "BackoffSrv", "vanilla", "1.21.1", 21, javaExe(), 25565, 1024));
        Data.write(dir.resolve("ops.json"), new InstanceConfig.Ops(true, 3, 5));

        Path counterFile = temp.resolve("launch-count.txt");
        var sup = new Supervisor(data, id).withTestCommand(fakeServerCmd("crash", counterFile));
        Thread supThread = new Thread(() -> {
            try { sup.run(); } catch (Throwable t) { t.printStackTrace(); }
        }, "test-supervisor-backoff");
        supThread.start();

        // Wait until first launch exited 1 and Supervisor entered 5s backoff (active.json still present, log mentions 自动重启)
        Path activeFile = dir.resolve("active.json");
        Path logFile = dir.resolve("console.log");
        long deadline = System.currentTimeMillis() + 10_000;
        while (System.currentTimeMillis() < deadline) {
            if (Files.exists(activeFile) && Files.exists(logFile) && Files.readString(logFile).contains("自动重启")) {
                break;
            }
            Thread.sleep(50);
        }
        assertTrue(Files.exists(activeFile), "Supervisor must publish active.json");
        assertTrue(Files.readString(logFile).contains("自动重启"), "Supervisor must enter auto-restart backoff");
        assertEquals("1", Files.readString(counterFile).trim());

        // Issue stop during 5s backoff
        var ep = LocalRpc.readEndpoint(dir.resolve("control.json"), Supervisor.identity(id));
        long t0 = System.nanoTime();
        LocalRpc.call(ep, List.of("stop"), 10_000);
        supThread.join(4000);
        long stopElapsedMs = TimeUnit.NANOSECONDS.toMillis(System.nanoTime() - t0);

        assertFalse(supThread.isAlive(), "Stop during backoff must exit promptly instead of waiting 5s+");
        assertTrue(stopElapsedMs < 2500, "Stop during backoff took too long: " + stopElapsedMs + " ms");
        assertFalse(Files.exists(activeFile), "active.json must be cleared after stop");

        // Wait past original 5s backoff window to prove no second spawn occurs
        Thread.sleep(5500);
        assertEquals("1", Files.readString(counterFile).trim(), "Stopped backoff must never respawn server");
    }

    @Test void p1_consoleStopCleanExitReportsStoppedNotCrashed() throws Exception {
        var data = new Data(temp.resolve("sup-console-stop"));
        UUID id = UUID.randomUUID();
        Path dir = data.instance(id);
        Path server = Files.createDirectories(dir.resolve("server"));
        Files.writeString(server.resolve("server.jar"), "dummy");
        Files.writeString(server.resolve("eula.txt"), "eula=true\n");
        Files.writeString(server.resolve("server.properties"),
                "server-ip=127.0.0.1\nserver-port=25566\nonline-mode=true\nenable-rcon=false\nenable-query=false\nenable-status=true\n");
        Data.write(dir.resolve("instance.json"),
                new Data.Instance(id, "ConsoleStopSrv", "vanilla", "1.21.1", 21, javaExe(), 25566, 1024));

        Path counterFile = temp.resolve("console-launch.txt");
        var sup = new Supervisor(data, id).withTestCommand(fakeServerCmd("interactive", counterFile));
        Thread supThread = new Thread(() -> {
            try { sup.run(); } catch (Throwable t) { t.printStackTrace(); }
        }, "test-supervisor-console");
        supThread.start();

        Path activeFile = dir.resolve("active.json");
        Path controlFile = dir.resolve("control.json");
        Path logFile = dir.resolve("console.log");
        long deadline = System.currentTimeMillis() + 10_000;
        while (System.currentTimeMillis() < deadline) {
            if (Files.exists(activeFile) && Files.exists(controlFile)
                    && Files.exists(logFile) && Files.readString(logFile).contains("For help")) {
                break;
            }
            Thread.sleep(50);
        }
        assertTrue(Files.exists(activeFile));
        assertTrue(Files.exists(controlFile));

        var ep = LocalRpc.readEndpoint(controlFile, Supervisor.identity(id));
        LocalRpc.call(ep, List.of("command", "stop"), 10_000);
        supThread.join(10_000);
        assertFalse(supThread.isAlive());

        JsonNode exit = Data.JSON.readTree(Files.readString(dir.resolve("exit.json")));
        assertEquals(0, exit.path("code").asInt());
        assertTrue(exit.path("expected").asBoolean(), "Console stop with exit code 0 must record expected=true");
    }
}
