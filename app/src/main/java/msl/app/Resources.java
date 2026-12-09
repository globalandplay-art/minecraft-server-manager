package msl.app;

import msl.core.*;
import java.io.IOException;
import java.nio.channels.FileChannel;
import java.nio.file.*;
import java.util.*;
import java.util.jar.JarFile;

final class Resources {
    private Resources() {}

    static Object manage(Data data, List<String> args) throws IOException, InterruptedException {
        if (args.size() < 3) throw new IOException("Expected instance UUID and plugins or mods");
        UUID id = UUID.fromString(args.get(1));
        var instance = data.require(id);
        String type = args.get(2);
        if (!(type.equals("plugins") && Set.of("paper", "custom").contains(instance.provider()))
                && !(type.equals("mods") && Set.of("fabric", "forge", "neoforge", "custom").contains(instance.provider())))
            throw new IOException("Resource type does not match the instance loader");
        Path dir = data.instance(id);
        Path server = dir.resolve("server");
        if (!Files.isDirectory(server, LinkOption.NOFOLLOW_LINKS)) throw new IOException("Invalid server folder");
        Path resources = server.resolve(type);
        try (var channel = FileChannel.open(dir.resolve("supervisor.lock"), StandardOpenOption.CREATE,
                StandardOpenOption.WRITE, LinkOption.NOFOLLOW_LINKS); var lock = channel.tryLock()) {
            if (lock == null || Files.exists(dir.resolve("active.json"), LinkOption.NOFOLLOW_LINKS))
                throw new IOException("Stop the instance before managing JARs");
            if (!Files.exists(resources, LinkOption.NOFOLLOW_LINKS)) Files.createDirectory(resources);
            if (!Files.isDirectory(resources, LinkOption.NOFOLLOW_LINKS)) throw new IOException("Invalid resources folder");
            return switch (args.getFirst()) {
                case "resources-info" -> {
                    var entries = new ArrayList<Map<String, Object>>();
                    try (var files = Files.list(resources)) {
                        for (var path : files.sorted().toList()) {
                            String name = path.getFileName().toString();
                            if (!Files.isRegularFile(path, LinkOption.NOFOLLOW_LINKS)
                                    || !(name.endsWith(".jar") || name.endsWith(".jar.disabled"))) continue;
                            var descriptors = List.of("plugin.yml", "paper-plugin.yml", "fabric.mod.json",
                                    "META-INF/mods.toml", "META-INF/neoforge.mods.toml");
                            List<String> found;
                            try (var archive = new JarFile(path.toFile())) {
                                found = descriptors.stream().filter(entry -> archive.getJarEntry(entry) != null).toList();
                            } catch (java.util.zip.ZipException e) {
                                found = List.of();
                            }
                            entries.add(Map.of("file", name, "enabled", name.endsWith(".jar"), "size", Files.size(path),
                                    "modified", Files.getLastModifiedTime(path, LinkOption.NOFOLLOW_LINKS).toString(),
                                    "descriptors", found));
                        }
                    }
                    yield entries;
                }
                case "resources-list" -> {
                    try (var files = Files.list(resources)) {
                        yield files.filter(path -> Files.isRegularFile(path, LinkOption.NOFOLLOW_LINKS))
                                .map(path -> path.getFileName().toString()).filter(name -> name.endsWith(".jar")
                                        || name.endsWith(".jar.disabled")).sorted().toList();
                    }
                }
                case "resources-install" -> {
                    if (args.size() != 6 || !Set.of("--confirm", "--confirm-unknown").contains(args.get(5)))
                        throw new IOException("Review version metadata and confirm installation");
                    var match = switch (instance.provider()) {
                        case "paper" -> new Match(instance.version().split("@")[0], Set.of("paper", "spigot", "bukkit"));
                        case "fabric" -> new Match(instance.version().split("@")[0], Set.of("fabric"));
                        case "forge" -> new Match(instance.version().split("-")[0], Set.of("forge"));
                        case "neoforge" -> new Match("1.21.1", Set.of("neoforge"));
                        default -> throw new IOException("Custom instance compatibility must be reviewed and imported manually");
                    };
                    var modrinth = new Modrinth(new Downloads(data.root.resolve("cache")));
                    var release = modrinth.version(args.get(4));
                    if (!args.get(4).equals(release.path("id").asText())) throw new IOException("Version identity mismatch");
                    var selection = Modrinth.select(modrinth.detail(args.get(3)), release, match.minecraft(),
                            match.loaders(), args.get(5).equals("--confirm-unknown"));
                    Path target = jar(resources, "modrinth-" + selection.project() + ".jar");
                    if (Files.exists(target, LinkOption.NOFOLLOW_LINKS)
                            || Files.exists(target.resolveSibling(target.getFileName() + ".disabled"), LinkOption.NOFOLLOW_LINKS))
                        throw new IOException("A version of this Modrinth project is already installed");
                    Path source = modrinth.download(selection);
                    Path stage = Files.createTempFile(resources, ".resource-", ".tmp");
                    try {
                        try (var archive = new JarFile(source.toFile())) {
                            if (archive.size() == 0) throw new IOException("Empty JAR");
                            if (instance.provider().equals("neoforge")) checkNeoForge(archive, instance.version());
                        }
                        Files.copy(source, stage, StandardCopyOption.REPLACE_EXISTING);
                        Files.move(stage, target);
                    } finally {
                        Files.deleteIfExists(stage);
                    }
                    yield Map.of("project", selection.project(), "version", selection.version(), "file", target.getFileName().toString());
                }
                case "resources-import" -> {
                    if (args.size() != 5 || !args.get(4).equals("--trusted-jar"))
                        throw new IOException("Confirm compatibility and trust using --trusted-jar");
                    Path source = Path.of(args.get(3));
                    if (!Files.isRegularFile(source, LinkOption.NOFOLLOW_LINKS)) throw new IOException("Missing trusted JAR");
                    Path target = jar(resources, source.getFileName().toString());
                    if (Files.exists(target.resolveSibling(target.getFileName() + ".disabled"), LinkOption.NOFOLLOW_LINKS))
                        throw new IOException("A disabled JAR with this name already exists");
                    Path temp = Files.createTempFile(resources, ".resource-", ".tmp");
                    try {
                        Files.copy(source, temp, StandardCopyOption.REPLACE_EXISTING, LinkOption.NOFOLLOW_LINKS);
                        if (!Files.isRegularFile(temp, LinkOption.NOFOLLOW_LINKS)) throw new IOException("Source changed");
                        try (var archive = new JarFile(temp.toFile())) {
                            if (archive.size() == 0) throw new IOException("Empty JAR");
                        }
                        Files.move(temp, target);
                        yield target.getFileName().toString();
                    } finally {
                        Files.deleteIfExists(temp);
                    }
                }
                case "resources-disable", "resources-enable", "resources-remove" -> {
                    if (args.size() != 4) throw new IOException("Expected resource JAR filename");
                    Path enabled = jar(resources, args.get(3));
                    Path disabled = enabled.resolveSibling(enabled.getFileName() + ".disabled");
                    Path input = switch (args.getFirst()) {
                        case "resources-enable" -> disabled;
                        case "resources-disable" -> enabled;
                        default -> Files.exists(enabled, LinkOption.NOFOLLOW_LINKS) ? enabled : disabled;
                    };
                    if (!Files.isRegularFile(input, LinkOption.NOFOLLOW_LINKS)) throw new IOException("Resource JAR not found");
                    Path output;
                    if (args.getFirst().equals("resources-remove")) {
                        Path trash = dir.resolve("resource-trash");
                        if (!Files.exists(trash, LinkOption.NOFOLLOW_LINKS)) Files.createDirectory(trash);
                        if (!Files.isDirectory(trash, LinkOption.NOFOLLOW_LINKS)) throw new IOException("Invalid trash folder");
                        output = trash.resolve(UUID.randomUUID() + "-" + input.getFileName());
                    } else {
                        output = args.getFirst().equals("resources-disable") ? disabled : enabled;
                    }
                    Files.move(input, output);
                    yield output.getFileName().toString();
                }
                default -> throw new IOException("Unsupported resource operation");
            };
        }
    }

    private static void checkNeoForge(JarFile jar, String version) throws IOException {
        var entry = jar.getJarEntry("META-INF/neoforge.mods.toml");
        if (entry == null) throw new IOException("Missing NeoForge mod descriptor");
        try (var in = jar.getInputStream(entry)) {
            byte[] bytes = in.readNBytes(262145);
            if (bytes.length > 262144) throw new IOException("NeoForge descriptor exceeds size limit");
            checkNeoForgeRange(new String(bytes, java.nio.charset.StandardCharsets.UTF_8), version);
        }
    }

    static void checkNeoForgeRange(String descriptor, String version) throws IOException {
        var blocks = descriptor.split("(?m)(?=^\\s*\\[\\[)");
        for (String block : blocks) {
            if (!block.stripLeading().startsWith("[[dependencies.")) continue;
            var id = java.util.regex.Pattern.compile("(?m)^\\s*modId\\s*=\\s*[\"']neoforge[\"']").matcher(block);
            if (!id.find()) continue;
            var range = java.util.regex.Pattern.compile("(?m)^\\s*versionRange\\s*=\\s*[\"']([^\"']+)[\"']").matcher(block);
            if (!range.find()) throw new IOException("Cannot verify NeoForge loader requirement");
            String value = range.group(1);
            var numeric = java.util.regex.Pattern.compile("([\\[(])(\\d+(?:\\.\\d+)*|),\\s*(\\d+(?:\\.\\d+)*|)([\\])])").matcher(value);
            if (!numeric.matches()) throw new IOException("Unsupported NeoForge loader range: " + value);
            String min = numeric.group(2), max = numeric.group(3);
            if ((!min.isEmpty() && compareVersion(version, min) < (numeric.group(1).equals("(") ? 1 : 0))
                    || (!max.isEmpty() && compareVersion(version, max) > (numeric.group(4).equals(")") ? -1 : 0)))
                throw new IOException("Incompatible NeoForge loader: " + version + " outside " + value);
        }
    }

    private static int compareVersion(String left, String right) {
        String[] a = left.split("\\."), b = right.split("\\.");
        for (int i = 0; i < Math.max(a.length, b.length); i++) {
            var x = new java.math.BigInteger(i < a.length ? a[i] : "0");
            var y = new java.math.BigInteger(i < b.length ? b[i] : "0");
            int difference = x.compareTo(y);
            if (difference != 0) return difference;
        }
        return 0;
    }

    private record Match(String minecraft, Set<String> loaders) {}

    private static Path jar(Path directory, String name) throws IOException {
        if (!name.endsWith(".jar") || name.length() > 180 || name.startsWith(".")
                || name.codePoints().anyMatch(c -> Character.isISOControl(c) || "/\\:*?\"<>|".indexOf(c) >= 0))
            throw new IOException("Invalid JAR filename");
        return directory.resolve(name);
    }
}
