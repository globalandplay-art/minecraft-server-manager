package msl.app;

import com.fasterxml.jackson.databind.JsonNode;
import msl.core.Data;
import java.io.*;
import java.nio.file.*;
import java.util.*;
import java.util.concurrent.TimeUnit;

public final class Main {
    private Main() {}

    public static void main(String[] arguments) {
        try {
            var args = new ArrayList<>(List.of(arguments));
            Path home = resolveDataDirectory(args);
            if (args.equals(List.of("help")) || args.equals(List.of("--help"))) {
                System.out.println("""
                        MSL [--data DIRECTORY] [desktop|daemon|list|versions|shutdown]
                        MSL install|install-{fabric,paper,forge,neoforge} NAME VERSION PORT MEMORY_MIB JAVA_PATH_OR_AUTO --review-eula|--accept-eula
                        MSL import-copy DIRECTORY NAME PORT MEMORY_MIB JAVA_MAJOR --trusted-stopped
                        MSL accept-eula UUID
                        MSL lan-addresses | network-addresses | bind-game UUID ADDRESS_OR_ALL
                        MSL resources-search QUERY GAME_VERSION LOADER
                        MSL resources-detail PROJECT
                        MSL resources-versions PROJECT
                        MSL resources-install UUID plugins|mods PROJECT VERSION_ID --confirm|--confirm-unknown
                        MSL resources-list|resources-info UUID plugins|mods
                        MSL resources-import UUID plugins|mods PATH --trusted-jar
                        MSL resources-disable|resources-enable|resources-remove UUID plugins|mods NAME.jar
                        MSL install-sakura-client | install-openfrp-client
                        MSL verify-openfrp-config FILE
                        MSL probe HOST PORT
                        MSL frp-run UUID FRPC HOST SERVER_PORT REMOTE_PORT CA_PEM
                        MSL start|stop|restart|recover|status|logs|console UUID
                        MSL command UUID "SERVER COMMAND"
                        Minecraft EULA: https://www.minecraft.net/eula
                        """);
                return;
            }
            var data = new Data(home);
            switch (args.isEmpty() ? "desktop" : args.getFirst()) {
                case "desktop" -> Desktop.open(data);
                case "daemon" -> new Daemon(data).run();
                case "resources-detail", "resources-versions" -> {
                    if (args.size() != 2) throw new IOException("Expected a Modrinth project ID or slug");
                    var provider = new msl.core.Modrinth(new msl.core.Downloads(data.root.resolve("cache")));
                    var result = args.getFirst().equals("resources-detail") ? provider.detail(args.get(1)) : provider.versions(args.get(1));
                    System.out.println(result.toPrettyString());
                }
                case "resources-search" -> {
                    if (args.size() != 4) throw new IOException("Usage: resources-search QUERY GAME_VERSION LOADER");
                    var downloads = new msl.core.Downloads(data.root.resolve("cache"));
                    var results = new msl.core.Modrinth(downloads).search(args.get(1), args.get(2), args.get(3));
                    System.out.println(results.toPrettyString());
                }
                case "verify-openfrp-config" -> {
                    if (args.size() != 2) throw new IOException("Expected an OpenFrp config file");
                    OpenFrpConfig.verify(data, Path.of(args.get(1)));
                    System.out.println("OpenFrp configuration syntax verified; no tunnel started");
                }
                case "install-openfrp-client" -> System.out.println(msl.core.OpenFrpClient.install(data));
                case "install-sakura-client" -> System.out.println(msl.core.SakuraClient.install(data));
                case "probe" -> System.out.println(msl.core.MinecraftStatus.query(args.get(1),
                        Integer.parseInt(args.get(2))).toPrettyString());
                case "frp-run" -> Frp.run(data, args);
                case "supervisor" -> new Supervisor(data, UUID.fromString(args.get(1))).run();
                case "console" -> console(data, args.get(1));
                default -> {
                    if (args.size() == 7 && args.getFirst().startsWith("install") && "auto".equals(args.get(5))) args.set(5, "");
                    var response = request(data, args);
                    if (response.isTextual()) System.out.println(response.asText());
                    else System.out.println(response.toPrettyString());
                }
            }
        } catch (Exception e) {
            Throwable root = e;
            while (root.getCause() != null && root.getCause() != root) root = root.getCause();
            System.err.println(Objects.toString(e.getMessage(), e.getClass().getSimpleName()));
            if (root != e) root.printStackTrace(System.err);
            System.exit(1);
        }
    }

    static Path resolveDataDirectory(List<String> args) {
        if (args.size() >= 2 && "--data".equals(args.getFirst())) {
            args.removeFirst();
            return Path.of(stripLeadingBom(args.removeFirst()).trim());
        }
        return defaultDataDirectory();
    }

    static Path parsePointerDataDirectory(Path configFile) {
        if (Files.isRegularFile(configFile, LinkOption.NOFOLLOW_LINKS)) {
            try {
                String saved = stripLeadingBom(Files.readString(configFile, java.nio.charset.StandardCharsets.UTF_8)).trim();
                if (!saved.isEmpty()) return Path.of(saved);
            } catch (IOException | InvalidPathException ignored) {}
        }
        return null;
    }

    private static String stripLeadingBom(String value) {
        if (value == null) return "";
        int i = 0;
        while (i < value.length() && (value.charAt(i) == '\uFEFF' || Character.isWhitespace(value.charAt(i)))) {
            i++;
        }
        return i > 0 ? value.substring(i) : value;
    }

    private static Path defaultDataDirectory() {
        String localAppData = System.getenv("LOCALAPPDATA");
        if (localAppData != null && !localAppData.isBlank()) {
            Path configFile = Path.of(localAppData, "MSL", "data-dir.txt");
            Path parsed = parsePointerDataDirectory(configFile);
            if (parsed != null) return parsed;
            return Path.of(localAppData, "MSL-Data");
        }
        return Path.of(System.getProperty("user.home"), "MSL-Data");
    }

    static Process spawn(Data data, Path log, String... command) throws Exception {
        Path jar = Path.of(Main.class.getProtectionDomain().getCodeSource().getLocation().toURI());
        if (!Files.isRegularFile(jar)) throw new IOException("Use the packaged MSL.jar");
        Path java = Path.of(System.getProperty("java.home"), "bin",
                System.getProperty("os.name").startsWith("Windows") ? "java.exe" : "java");
        var args = new ArrayList<>(List.of(java.toString(), "-jar", jar.toString(), "--data", data.root.toString()));
        args.addAll(List.of(command));
        var builder = new ProcessBuilder(args).redirectErrorStream(true)
                .redirectOutput(ProcessBuilder.Redirect.appendTo(log.toFile()));
        var process = builder.start();
        process.getOutputStream().close();
        return process;
    }

    static JsonNode request(Data data, List<String> args) throws Exception {
        var path = data.root.resolve("daemon.control");
        try { LocalRpc.call(path, Daemon.identity(data), List.of("ping"), 2000); }
        catch (IOException unavailable) {
            if (args.equals(List.of("shutdown"))) throw new IOException("Daemon is unavailable");
            spawn(data, data.root.resolve("daemon.log"), "daemon");
            long deadline = System.nanoTime() + TimeUnit.SECONDS.toNanos(10);
            while (true) {
                try {
                    LocalRpc.call(path, Daemon.identity(data), List.of("ping"), 2000);
                    break;
                } catch (IOException e) {
                    if (System.nanoTime() >= deadline) throw new IOException("Daemon unavailable. See daemon.log", e);
                    Thread.sleep(100);
                }
            }
        }
        return LocalRpc.call(path, Daemon.identity(data), args, rpcTimeoutMs(args.getFirst()));
    }

    static int rpcTimeoutMs(String command) {
        if (command == null) return 60_000;
        return switch (command) {
            case "install", "install-fabric", "install-paper", "install-forge", "install-neoforge",
                 "import-copy", "import-mrpack", "switch-version",
                 "backup-create", "backup-restore",
                 "resources-install", "resources-update" -> 20 * 60_000;
            case "shutdown", "start-all", "stop-all" -> 30 * 60_000;
            case "stop", "restart" -> 150_000;
            default -> 60_000;
        };
    }

    private static void console(Data data, String id) throws Exception {
        var reader = new BufferedReader(new InputStreamReader(System.in, java.nio.charset.StandardCharsets.UTF_8));
        var log = Thread.ofPlatform().daemon().start(() -> {
            String previous = "";
            try {
                while (!Thread.currentThread().isInterrupted()) {
                    String current = request(data, List.of("logs", id)).asText();
                    if (!current.equals(previous)) {
                        System.out.print(current.startsWith(previous) ? current.substring(previous.length()) : current);
                        previous = current;
                    }
                    Thread.sleep(1000);
                }
            } catch (InterruptedException ignored) {
                Thread.currentThread().interrupt();
            } catch (Exception e) {
                System.err.println(e.getMessage());
            }
        });
        try {
            for (String line; (line = reader.readLine()) != null && !"/exit".equals(line);) {
                try { request(data, List.of("command", id, line)); }
                catch (Exception e) { System.err.println(e.getMessage()); }
            }
        } finally {
            log.interrupt();
        }
    }
}
