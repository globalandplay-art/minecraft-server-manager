package msl.core;

import java.io.*;
import java.nio.charset.StandardCharsets;
import java.nio.file.*;
import java.util.UUID;

public final class Installation {
    public static final String EULA = "https://www.minecraft.net/eula";
    private final Data data;
    private final Vanilla vanilla;
    private final Downloads downloads;
    private final JavaRuntime runtime;
    private final java.util.Map<String, ServerProvider> testProviders = new java.util.concurrent.ConcurrentHashMap<>();
    private SwitchCopyHook switchCopyHook;

    @FunctionalInterface
    public interface PortLockedAction<T> {
        T run() throws IOException;
    }

    @FunctionalInterface
    interface SwitchCopyHook {
        void copy(Path source, Path target) throws IOException;
    }

    private static final java.util.concurrent.ConcurrentHashMap<Path, Object> PORT_MONITORS =
            new java.util.concurrent.ConcurrentHashMap<>();
    private static final java.util.concurrent.ConcurrentHashMap<Path, Object> INSTANCE_MONITORS =
            new java.util.concurrent.ConcurrentHashMap<>();

    public static <T> T withPortLock(Data data, PortLockedAction<T> action) throws IOException {
        Path root = data.root.toAbsolutePath().normalize();
        Object monitor = PORT_MONITORS.computeIfAbsent(root, k -> new Object());
        synchronized (monitor) {
            Path lockFile = root.resolve("instances").resolve(".ports.lock");
            try (var ch = java.nio.channels.FileChannel.open(lockFile,
                    StandardOpenOption.CREATE, StandardOpenOption.WRITE);
                 var ignored = ch.lock()) {
                return action.run();
            }
        }
    }

    public static void checkPortExcluding(Data data, UUID excludeId, int port) throws IOException {
        for (Data.Instance inst : data.list()) {
            if (excludeId != null && excludeId.equals(inst.id())) continue;
            if (inst.port() == port) {
                throw new IOException("Port " + port + " is already used by " + inst.name());
            }
        }
    }

    Installation withProvider(String kind, ServerProvider provider) {
        testProviders.put(kind, provider);
        return this;
    }

    Installation withSwitchCopyHook(SwitchCopyHook hook) {
        this.switchCopyHook = hook;
        return this;
    }

    Data.Instance publishStagedInstance(Path stage, UUID id, int port) throws IOException {
        return withPortLock(data, () -> {
            checkPort(port);
            Data.Instance instance = Data.read(stage.resolve("instance.json"), Data.Instance.class);
            Files.move(stage, data.instance(id), StandardCopyOption.ATOMIC_MOVE);
            return instance;
        });
    }

    private <T> T withInstanceLock(Path dir, PortLockedAction<T> action) throws IOException {
        Path norm = dir.toAbsolutePath().normalize();
        Object monitor = INSTANCE_MONITORS.computeIfAbsent(norm, k -> new Object());
        synchronized (monitor) {
            Path lockFile = norm.resolve("supervisor.lock");
            try (var channel = java.nio.channels.FileChannel.open(lockFile,
                    StandardOpenOption.CREATE, StandardOpenOption.WRITE)) {
                java.nio.channels.FileLock lock;
                try {
                    lock = channel.tryLock();
                } catch (java.nio.channels.OverlappingFileLockException e) {
                    throw new IOException("Instance is currently running or locked by supervisor", e);
                }
                if (lock == null) {
                    throw new IOException("Instance is currently running or locked by supervisor");
                }
                try (lock) {
                    return action.run();
                }
            }
        }
    }

    public Installation(Data data) throws IOException {
        this.data = data;
        downloads = new Downloads(data.root.resolve("cache"));
        vanilla = new Vanilla(downloads);
        runtime = new JavaRuntime(data.root.resolve("runtimes"), downloads);
    }

    public java.util.List<java.util.Map<String, String>> vanillaCatalog() throws IOException, InterruptedException {
        return vanilla.versionCatalog();
    }

    public ServerProvider provider(String kind) throws IOException {
        ServerProvider override = testProviders.get(kind);
        if (override != null) return override;
        return switch (kind) {
            case "vanilla" -> vanilla;
            case "paper" -> new Paper(data.root.resolve("cache"), vanilla);
            case "forge" -> new Modded(downloads, vanilla, false);
            case "neoforge" -> new Modded(downloads, vanilla, true);
            case "fabric" -> new Fabric(downloads, vanilla);
            default -> throw new IOException("Server provider unavailable: " + kind);
        };
    }

    public interface Progress {
        void update(double fraction, String stage);
    }

    public static Path launcher(Path server, Data.Instance instance) throws IOException {
        return switch (instance.provider()) {
            case "forge" -> Modded.launchFile(server, instance.version(), false);
            case "neoforge" -> Modded.launchFile(server, instance.version(), true);
            case "fabric" -> server.resolve("fabric-server-launch.jar");
            default -> server.resolve("server.jar");
        };
    }

    public JavaRuntime runtime() { return runtime; }

    private void checkPort(int port) throws IOException {
        for (var existing : data.list()) {
            if (existing.port() == port) throw new IOException("Port already assigned to " + existing.name());
        }
    }

    record ImportedLoader(String provider, String version) {}

    // Inspect only the staged copy. Never execute or parse arbitrary shell commands.
    static ImportedLoader detectImportedLoader(Path server, boolean windows) throws IOException {
        if (Files.isRegularFile(server.resolve("server.jar"), LinkOption.NOFOLLOW_LINKS))
            return new ImportedLoader("custom", "imported");
        String args = windows ? "win_args.txt" : "unix_args.txt";
        ImportedLoader found = null;
        for (boolean neo : new boolean[]{false, true}) {
            Path base = server.resolve(neo ? "libraries/net/neoforged/neoforge"
                    : "libraries/net/minecraftforge/forge");
            if (!Files.isDirectory(base, LinkOption.NOFOLLOW_LINKS)) continue;
            try (var entries = Files.newDirectoryStream(base)) {
                for (Path dir : entries) {
                    String version = dir.getFileName().toString();
                    if (!Files.isDirectory(dir, LinkOption.NOFOLLOW_LINKS)
                            || !version.matches(neo ? "[0-9]+[.][0-9]+[.][0-9]+(-[a-zA-Z0-9._-]+)?"
                                    : "1[.][0-9]+([.][0-9]+)?-[0-9]+[.][0-9]+[.][0-9]+(-[a-zA-Z0-9._-]+)?")) continue;
                    Path file = dir.resolve(args);
                    if (!Files.isRegularFile(file, LinkOption.NOFOLLOW_LINKS) || Files.size(file) == 0) continue;
                    if (found != null)
                        throw new IOException("检测到多个加载器版本，请在独立副本中仅保留所需的启动版本");
                    found = new ImportedLoader(neo ? "neoforge" : "forge", version);
                }
            }
        }
        if (found == null)
            throw new IOException("请选择包含 server.jar 或 Forge / NeoForge libraries 目录及 " + args + " 的服务端根目录");
        return found;
    }

    public Data.Instance importCopy(Path source, String name, int port, int memoryMiB, int javaMajor)
            throws IOException, InterruptedException {
        source = source.toRealPath();
        if (!Files.isDirectory(source) || data.root.toRealPath().startsWith(source)
                || source.startsWith(data.root.toRealPath())
                || (!Files.isRegularFile(source.resolve("server.jar"), LinkOption.NOFOLLOW_LINKS)
                    && !Files.isDirectory(source.resolve("libraries"), LinkOption.NOFOLLOW_LINKS))) {
            throw new IOException("Select an external stopped server directory containing server.jar or Forge / NeoForge libraries");
        }
        UUID id = UUID.randomUUID();
        checkPort(port);
        Path stage = Files.createTempDirectory(data.root.resolve("instances"), ".import-");
        var locks = new java.util.ArrayList<java.nio.channels.FileChannel>();
        try {
            Path server = Files.createDirectory(stage.resolve("server"));
            try (var paths = Files.walk(source)) {
                for (Path path : (Iterable<Path>) paths::iterator) {
                    if (!path.getFileName().toString().equals("session.lock")) continue;
                    if (!Files.isRegularFile(path, LinkOption.NOFOLLOW_LINKS)) throw new IOException("Invalid world session lock");
                    var channel = java.nio.channels.FileChannel.open(path, StandardOpenOption.WRITE, LinkOption.NOFOLLOW_LINKS);
                    locks.add(channel);
                    if (channel.tryLock() == null) throw new IOException("Source world is in use: " + path.getParent());
                }
            }
            try (var paths = Files.walk(source)) {
                for (Path path : (Iterable<Path>) paths::iterator) {
                    if (path.equals(source)) continue;
                    Path target = server.resolve(source.relativize(path));
                    if (Files.isDirectory(path, LinkOption.NOFOLLOW_LINKS)) Files.createDirectory(target);
                    else if (!Files.isRegularFile(path, LinkOption.NOFOLLOW_LINKS))
                        throw new IOException("Source contains a symbolic link or special file: " + path);
                    else if (!path.getFileName().toString().equals("session.lock")) {
                        Files.copy(path, target, LinkOption.NOFOLLOW_LINKS);
                        if (!Files.isRegularFile(target, LinkOption.NOFOLLOW_LINKS)) throw new IOException("Source changed during import");
                    }
                }
            }
            var loader = detectImportedLoader(server, System.getProperty("os.name").startsWith("Windows"));
            var settings = new java.util.Properties();
            Path properties = server.resolve("server.properties");
            if (Files.exists(properties)) {
                try (var input = Files.newInputStream(properties)) { settings.load(input); }
            }
            settings.setProperty("server-ip", "127.0.0.1");
            settings.setProperty("server-port", Integer.toString(port));
            settings.setProperty("online-mode", "true");
            settings.setProperty("enable-rcon", "false");
            settings.remove("rcon.password");
            settings.setProperty("enable-query", "false");
            settings.setProperty("enable-status", "true");
            settings.setProperty("management-server-enabled", "false");
            settings.remove("management-server-secret");
            String level = settings.getProperty("level-name", "world");
            if (level.isBlank() || level.equals(".") || level.equals("..") || level.contains("/")
                    || level.contains("\\") || level.contains(":"))
                throw new IOException("Imported world name must be a single directory name");
            try (var output = Files.newOutputStream(properties)) { settings.store(output, "MSL"); }
            Files.writeString(server.resolve("eula.txt"), "eula=false\n", StandardCharsets.US_ASCII);
            Path java = runtime.resolve(javaMajor, "");
            var instance = new Data.Instance(id, name, loader.provider(), loader.version(), javaMajor,
                    data.root.relativize(java).toString(), port, memoryMiB);
            Data.write(stage.resolve("instance.json"), instance);
            instance = publishStagedInstance(stage, id, port);
            return instance;
        } finally {
            try {
                for (var lock : locks) lock.close();
            } finally {
                if (Files.exists(stage)) Data.discardStage(stage);
            }
        }
    }

    public Data.Instance install(String kind, String name, String version, int port, int memoryMiB, String java, boolean eula)
            throws IOException, InterruptedException {
        return install(kind, name, version, port, memoryMiB, java, eula, null);
    }

    public Data.Instance install(String kind, String name, String version, int port, int memoryMiB, String java,
                                 boolean eula, Progress progress) throws IOException, InterruptedException {
        UUID id = UUID.randomUUID();
        Path stage = prepareInstallStage(id, kind, name, version, port, memoryMiB, java, eula, progress);
        try {
            Data.Instance instance = publishStagedInstance(stage, id, port);
            if (progress != null) progress.update(1.0, "安装完成");
            return instance;
        } finally {
            if (Files.exists(stage)) Data.discardStage(stage);
        }
    }

    Path prepareInstallStage(UUID id, String kind, String name, String version, int port, int memoryMiB, String java,
                             boolean eula, Progress progress) throws IOException, InterruptedException {
        var candidate = new Data.Instance(id, name, kind, version, 0, java, port, memoryMiB);
        checkPort(port);
        if (progress != null) progress.update(0.05, "正在获取 " + kind + " " + version + " 官方元数据…");
        var provider = provider(kind);
        if (progress != null) progress.update(0.15, "正在下载并校验服务端核心…");
        var release = provider.download(version);
        if (progress != null) progress.update(0.45, "正在准备 Java " + release.javaMajor() + " 运行时…");
        Path executable = runtime.resolve(release.javaMajor(), java, (done, total, detail) -> {
            if (progress != null) {
                double frac = total > 0 ? 0.45 + 0.30 * Math.min(1.0, (double) done / total) : 0.55;
                progress.update(frac, "Java " + release.javaMajor() + " · " + detail);
            }
        });
        String javaPath = executable.startsWith(data.root) ? data.root.relativize(executable).toString() : executable.toString();
        var instance = new Data.Instance(id, candidate.name(), kind, release.version(), release.javaMajor(),
                javaPath, port, memoryMiB);
        Path stage = Files.createTempDirectory(data.root.resolve("instances"), ".install-");
        try {
            if (progress != null) progress.update(0.80, "正在初始化服务端与加载器文件…");
            Path server = Files.createDirectory(stage.resolve("server"));
            provider.prepare(release, server, executable);
            Files.writeString(server.resolve("eula.txt"), "eula=" + eula + "\n", StandardCharsets.US_ASCII);
            Files.writeString(server.resolve("server.properties"), """
                    server-ip=127.0.0.1
                    server-port=%d
                    online-mode=true
                    enable-rcon=false
                    enable-query=false
                    enable-status=true
                    """.formatted(port), StandardCharsets.US_ASCII);
            Data.write(stage.resolve("instance.json"), instance);
            return stage;
        } catch (IOException | InterruptedException | RuntimeException | Error e) {
            if (Files.exists(stage)) Data.discardStage(stage);
            throw e;
        }
    }

    public Data.Instance switchVersion(UUID id, String kind, String version, String java, Progress progress)
            throws IOException, InterruptedException {
        Path instanceDir = data.instance(id);
        var existing = data.require(id);
        if (Files.exists(instanceDir.resolve("active.json"), LinkOption.NOFOLLOW_LINKS)) {
            throw new IOException("Cannot switch version while server is running");
        }
        if (Files.exists(instanceDir.resolve("restore-journal.json"), LinkOption.NOFOLLOW_LINKS)) {
            throw new IOException("Cannot switch version while a backup restore is pending");
        }
        if (progress != null) progress.update(0.05, "正在获取 " + kind + " " + version + " 官方元数据…");
        var provider = provider(kind);
        if (progress != null) progress.update(0.20, "正在下载并校验目标服务端核心…");
        var release = provider.download(version);
        if (progress != null) progress.update(0.45, "正在准备 Java " + release.javaMajor() + " 运行时…");
        Path executable = runtime.resolve(release.javaMajor(), java, (done, total, detail) -> {
            if (progress != null) {
                double frac = total > 0 ? 0.45 + 0.25 * Math.min(1.0, (double) done / total) : 0.55;
                progress.update(frac, "Java " + release.javaMajor() + " · " + detail);
            }
        });
        String javaPath = executable.startsWith(data.root) ? data.root.relativize(executable).toString() : executable.toString();

        Path stage = Files.createTempDirectory(data.root.resolve("instances"), ".switch-");
        try {
            if (progress != null) progress.update(0.75, "正在准备新核心与加载器文件…");
            Path stagedServer = Files.createDirectory(stage.resolve("server"));
            provider.prepare(release, stagedServer, executable);

            return withInstanceLock(instanceDir, () -> {
                var current = data.require(id);
                if (Files.exists(instanceDir.resolve("active.json"), LinkOption.NOFOLLOW_LINKS)) {
                    throw new IOException("Cannot switch version while server is running");
                }
                if (Files.exists(instanceDir.resolve("restore-journal.json"), LinkOption.NOFOLLOW_LINKS)) {
                    throw new IOException("Cannot switch version while a backup restore is pending");
                }

                Path serverDir = instanceDir.resolve("server");
                Files.createDirectories(serverDir);
                Path instanceJsonPath = instanceDir.resolve("instance.json");
                byte[] originalInstanceBytes = Files.readAllBytes(instanceJsonPath);

                Path holdDir = Files.createTempDirectory(instanceDir, ".switch-hold-");
                var placedEntries = new java.util.ArrayList<Path>();
                try {
                    for (String coreName : new String[]{
                            "server.jar", "fabric-server-launch.jar", "fabric-server-launch.properties",
                            "libraries", ".fabric"}) {
                        Path existingItem = serverDir.resolve(coreName);
                        if (Files.exists(existingItem, LinkOption.NOFOLLOW_LINKS)) {
                            Files.move(existingItem, holdDir.resolve(coreName), StandardCopyOption.REPLACE_EXISTING);
                        }
                    }

                    try (var walk = Files.walk(stagedServer)) {
                        for (Path src : walk.sorted().toList()) {
                            if (src.equals(stagedServer)) continue;
                            Path rel = stagedServer.relativize(src);
                            Path dst = serverDir.resolve(rel);
                            if (Files.isDirectory(src)) {
                                if (!Files.exists(dst, LinkOption.NOFOLLOW_LINKS)) {
                                    Files.createDirectories(dst);
                                    placedEntries.add(dst);
                                }
                            } else {
                                if (dst.getParent() != null && !Files.exists(dst.getParent(), LinkOption.NOFOLLOW_LINKS)) {
                                    Files.createDirectories(dst.getParent());
                                }
                                if (switchCopyHook != null) {
                                    switchCopyHook.copy(src, dst);
                                } else {
                                    Files.copy(src, dst, StandardCopyOption.REPLACE_EXISTING);
                                }
                                placedEntries.add(dst);
                            }
                        }
                    }

                    var updated = new Data.Instance(current.id(), current.name(), kind, release.version(),
                            release.javaMajor(), javaPath, current.port(), current.memoryMiB());
                    Data.write(instanceJsonPath, updated);
                    if (progress != null) progress.update(1.0, "版本更换完成");
                    return updated;
                } catch (IOException | RuntimeException | Error e) {
                    // Roll back partially written files and restore held core + metadata
                    for (int i = placedEntries.size() - 1; i >= 0; i--) {
                        Path p = placedEntries.get(i);
                        try {
                            if (Files.isDirectory(p, LinkOption.NOFOLLOW_LINKS)) {
                                Data.discardStage(p);
                            } else {
                                Files.deleteIfExists(p);
                            }
                        } catch (IOException ignored) {}
                    }
                    try (var held = Files.list(holdDir)) {
                        for (Path item : held.toList()) {
                            Path target = serverDir.resolve(item.getFileName());
                            if (Files.isDirectory(target, LinkOption.NOFOLLOW_LINKS)) {
                                Data.discardStage(target);
                            }
                            Files.move(item, target, StandardCopyOption.REPLACE_EXISTING);
                        }
                    } catch (IOException suppressed) {
                        e.addSuppressed(suppressed);
                    }
                    try {
                        Data.atomic(instanceJsonPath, originalInstanceBytes);
                    } catch (IOException suppressed) {
                        e.addSuppressed(suppressed);
                    }
                    throw e;
                } finally {
                    if (Files.exists(holdDir)) {
                        try { Data.discardStage(holdDir); } catch (IOException ignored) {}
                    }
                }
            });
        } finally {
            if (Files.exists(stage)) Data.discardStage(stage);
        }
    }
}
