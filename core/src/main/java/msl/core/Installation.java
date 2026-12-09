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

    public Installation(Data data) throws IOException {
        this.data = data;
        downloads = new Downloads(data.root.resolve("cache"));
        vanilla = new Vanilla(downloads);
        runtime = new JavaRuntime(data.root.resolve("runtimes"), downloads);
    }

    public ServerProvider provider(String kind) throws IOException {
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

    public Data.Instance importCopy(Path source, String name, int port, int memoryMiB, int javaMajor)
            throws IOException, InterruptedException {
        source = source.toRealPath();
        if (!Files.isDirectory(source) || data.root.toRealPath().startsWith(source)
                || source.startsWith(data.root.toRealPath())
                || !Files.isRegularFile(source.resolve("server.jar"), LinkOption.NOFOLLOW_LINKS)) {
            throw new IOException("Select an external stopped server directory containing server.jar");
        }
        UUID id = UUID.randomUUID();
        var instance = new Data.Instance(id, name, "custom", "imported", javaMajor, "", port, memoryMiB);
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
            instance = new Data.Instance(id, instance.name(), instance.provider(), instance.version(), javaMajor,
                    data.root.relativize(java).toString(), port, memoryMiB);
            Data.write(stage.resolve("instance.json"), instance);
            Files.move(stage, data.instance(id), StandardCopyOption.ATOMIC_MOVE);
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
            Files.move(stage, data.instance(id), StandardCopyOption.ATOMIC_MOVE);
            if (progress != null) progress.update(1.0, "安装完成");
        } finally {
            if (Files.exists(stage)) Data.discardStage(stage);
        }
        return instance;
    }
}
