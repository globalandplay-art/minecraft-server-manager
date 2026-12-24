package msl.core;

import org.junit.jupiter.api.Test;
import org.junit.jupiter.api.io.TempDir;

import java.io.IOException;
import java.nio.file.*;
import java.util.*;
import java.util.concurrent.*;
import java.util.concurrent.atomic.AtomicInteger;

import static org.junit.jupiter.api.Assertions.*;

class InstallationTest {
    @TempDir Path temp;

    @Test
    void importModernLoaderDirectory() throws IOException {
        Path forge = temp.resolve("libraries/net/minecraftforge/forge/1.20.1-47.4.23");
        Files.createDirectories(forge);
        Files.writeString(forge.resolve("win_args.txt"), "--launchTarget forgeserver");
        assertEquals(new Installation.ImportedLoader("forge", "1.20.1-47.4.23"),
                Installation.detectImportedLoader(temp, true));
        assertThrows(IOException.class, () -> Installation.detectImportedLoader(temp, false));
        Path neo = temp.resolve("libraries/net/neoforged/neoforge/21.1.100");
        Files.createDirectories(neo);
        Files.writeString(neo.resolve("unix_args.txt"), "--launchTarget neoforgeserver");
        assertEquals(new Installation.ImportedLoader("neoforge", "21.1.100"),
                Installation.detectImportedLoader(temp, false));
        Files.writeString(neo.resolve("win_args.txt"), "duplicate");
        assertThrows(IOException.class, () -> Installation.detectImportedLoader(temp, true));
        Files.writeString(temp.resolve("server.jar"), "fixture");
        assertEquals(new Installation.ImportedLoader("custom", "imported"),
                Installation.detectImportedLoader(temp, true));
    }

    private static String currentJava() {
        return Path.of(System.getProperty("java.home"), "bin",
                System.getProperty("os.name").toLowerCase(Locale.ROOT).startsWith("windows") ? "java.exe" : "java")
                .toString();
    }

    @Test void p1_parallelInstallPortCollisionOnlyPublishesOneInstance() throws Exception {
        var data = new Data(temp.resolve("data-port-race"));
        Path jar = Files.writeString(temp.resolve("dummy-1.21.1.jar"), "dummy-jar");
        var downloadBarrier = new CountDownLatch(2);
        ServerProvider mockProvider = new ServerProvider() {
            @Override public List<String> versions() { return List.of("1.21.1"); }
            @Override public Release download(String version) throws InterruptedException {
                downloadBarrier.countDown();
                assertTrue(downloadBarrier.await(5, TimeUnit.SECONDS), "Both installers should reach download concurrently");
                return new Release(version, 21, jar);
            }
        };

        var successes = new AtomicInteger();
        var failures = new ArrayList<Throwable>();
        try (var pool = Executors.newFixedThreadPool(2)) {
            Callable<Void> create = () -> {
                var inst = new Installation(data).withProvider("vanilla", mockProvider);
                inst.install("vanilla", "RaceSrv-" + Thread.currentThread().getId(), "1.21.1",
                        25565, 1024, currentJava(), true, null);
                successes.incrementAndGet();
                return null;
            };
            var f1 = pool.submit(create);
            var f2 = pool.submit(create);
            for (var f : List.of(f1, f2)) {
                try { f.get(10, TimeUnit.SECONDS); }
                catch (ExecutionException e) { synchronized (failures) { failures.add(e.getCause()); } }
            }
        }

        assertEquals(1, successes.get(), "Parallel creates on same port must publish at most one instance");
        assertEquals(1, failures.size());
        assertEquals(1, data.list().size());
    }

    @Test void p1_switchVersionAbortsIfServerStartsDuringDownload() throws Exception {
        var data = new Data(temp.resolve("data-switch-live"));
        Path oldJar = Files.writeString(temp.resolve("old.jar"), "old-core-1.20.4");
        Path newJar = Files.writeString(temp.resolve("new.jar"), "new-core-1.21.1");

        ServerProvider oldProvider = new ServerProvider() {
            @Override public List<String> versions() { return List.of("1.20.4"); }
            @Override public Release download(String version) { return new Release(version, 21, oldJar); }
        };
        var inst = new Installation(data).withProvider("vanilla", oldProvider);
        Data.Instance created = inst.install("vanilla", "SwitchLive", "1.20.4", 25566, 1024, currentJava(), true, null);
        Path dir = data.instance(created.id());
        Path server = dir.resolve("server");
        Files.createDirectories(server.resolve("world"));
        Files.writeString(server.resolve("world/level.dat"), "world-data");
        Files.createDirectories(server.resolve("libraries"));
        Files.writeString(server.resolve("libraries/keep.jar"), "old-lib");

        ServerProvider racingProvider = new ServerProvider() {
            @Override public List<String> versions() { return List.of("1.21.1"); }
            @Override public Release download(String version) throws IOException {
                // Server starts while download is in progress
                Data.write(dir.resolve("active.json"), Map.of("pid", 999999));
                return new Release(version, 21, newJar);
            }
        };
        inst.withProvider("vanilla", racingProvider);

        assertThrows(IOException.class,
                () -> inst.switchVersion(created.id(), "vanilla", "1.21.1", currentJava(), null));

        assertEquals("old-core-1.20.4", Files.readString(server.resolve("server.jar")));
        assertEquals("old-lib", Files.readString(server.resolve("libraries/keep.jar")));
        assertEquals("world-data", Files.readString(server.resolve("world/level.dat")));
        assertEquals("1.20.4", data.require(created.id()).version());
    }

    @Test void p1_switchVersionRollsBackOldCoreWhenPrepareFailsMidSwap() throws Exception {
        var data = new Data(temp.resolve("data-switch-rollback"));
        Path oldJar = Files.writeString(temp.resolve("old.jar"), "old-core-1.20.4");
        Path newJar = Files.writeString(temp.resolve("new.jar"), "new-core-1.21.1");

        ServerProvider oldProvider = new ServerProvider() {
            @Override public List<String> versions() { return List.of("1.20.4"); }
            @Override public Release download(String version) { return new Release(version, 21, oldJar); }
        };
        var inst = new Installation(data).withProvider("vanilla", oldProvider);
        Data.Instance created = inst.install("vanilla", "SwitchRollback", "1.20.4", 25567, 1024, currentJava(), true, null);
        Path dir = data.instance(created.id());
        Path server = dir.resolve("server");
        Files.createDirectories(server.resolve("world"));
        Files.writeString(server.resolve("world/level.dat"), "world-data");
        Files.createDirectories(server.resolve("libraries"));
        Files.writeString(server.resolve("libraries/old-lib.jar"), "old-lib");
        Files.createDirectories(server.resolve(".fabric"));
        Files.writeString(server.resolve(".fabric/meta.txt"), "old-fabric-cache");

        ServerProvider failingPrepareProvider = new ServerProvider() {
            @Override public List<String> versions() { return List.of("1.21.1@0.16.0"); }
            @Override public Release download(String version) { return new Release(version, 21, newJar); }
            @Override public void prepare(Release release, Path serverDir, Path executable) throws IOException {
                Files.writeString(serverDir.resolve("server.jar"), "partial-broken-jar");
                throw new IOException("Simulated disk write failure mid-swap");
            }
        };
        inst.withProvider("fabric", failingPrepareProvider);

        assertThrows(IOException.class,
                () -> inst.switchVersion(created.id(), "fabric", "1.21.1@0.16.0", currentJava(), null));

        assertEquals("old-core-1.20.4", Files.readString(server.resolve("server.jar")));
        assertEquals("old-lib", Files.readString(server.resolve("libraries/old-lib.jar")));
        assertEquals("old-fabric-cache", Files.readString(server.resolve(".fabric/meta.txt")));
        assertEquals("world-data", Files.readString(server.resolve("world/level.dat")));
        Data.Instance after = data.require(created.id());
        assertEquals("vanilla", after.provider());
        assertEquals("1.20.4", after.version());
    }

    @Test void p1_switchVersionRollsBackOldCoreWhenDiskSwapFails() throws Exception {
        var data = new Data(temp.resolve("data-switch-mid-swap"));
        Path oldJar = Files.writeString(temp.resolve("old-swap.jar"), "old-core-1.20.4");
        Path newJar = Files.writeString(temp.resolve("new-swap.jar"), "new-core-1.21.1");

        ServerProvider oldProvider = new ServerProvider() {
            @Override public List<String> versions() { return List.of("1.20.4"); }
            @Override public Release download(String version) { return new Release(version, 21, oldJar); }
        };
        var inst = new Installation(data).withProvider("vanilla", oldProvider);
        Data.Instance created = inst.install("vanilla", "SwitchMidSwap", "1.20.4", 25568, 1024, currentJava(), true, null);
        Path dir = data.instance(created.id());
        Path server = dir.resolve("server");
        Files.createDirectories(server.resolve("world"));
        Files.writeString(server.resolve("world/level.dat"), "world-data");
        Files.createDirectories(server.resolve("libraries"));
        Files.writeString(server.resolve("libraries/old-lib.jar"), "old-lib");
        Files.createDirectories(server.resolve(".fabric"));
        Files.writeString(server.resolve(".fabric/meta.txt"), "old-fabric-cache");

        ServerProvider multiFileProvider = new ServerProvider() {
            @Override public List<String> versions() { return List.of("1.21.1@0.16.0"); }
            @Override public Release download(String version) { return new Release(version, 21, newJar); }
            @Override public void prepare(Release release, Path serverDir, Path executable) throws IOException {
                Files.writeString(serverDir.resolve("fabric-server-launch.jar"), "new-fabric");
                Files.createDirectories(serverDir.resolve("libraries"));
                Files.writeString(serverDir.resolve("libraries/new-lib.jar"), "new-lib");
            }
        };
        var copyCount = new AtomicInteger();
        inst.withProvider("fabric", multiFileProvider)
                .withSwitchCopyHook((src, dst) -> {
                    if (copyCount.incrementAndGet() >= 2) {
                        throw new IOException("Simulated disk write failure mid-swap after 1st file");
                    }
                    Files.copy(src, dst, StandardCopyOption.REPLACE_EXISTING);
                });

        assertThrows(IOException.class,
                () -> inst.switchVersion(created.id(), "fabric", "1.21.1@0.16.0", currentJava(), null));

        assertEquals("old-core-1.20.4", Files.readString(server.resolve("server.jar")));
        assertEquals("old-lib", Files.readString(server.resolve("libraries/old-lib.jar")));
        assertFalse(Files.exists(server.resolve("libraries/new-lib.jar")));
        assertFalse(Files.exists(server.resolve("fabric-server-launch.jar")));
        assertEquals("old-fabric-cache", Files.readString(server.resolve(".fabric/meta.txt")));
        assertEquals("world-data", Files.readString(server.resolve("world/level.dat")));
        Data.Instance after = data.require(created.id());
        assertEquals("vanilla", after.provider());
        assertEquals("1.20.4", after.version());
    }
}
