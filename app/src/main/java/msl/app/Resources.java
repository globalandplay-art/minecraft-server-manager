package msl.app;

import com.fasterxml.jackson.databind.JsonNode;
import com.fasterxml.jackson.databind.node.ObjectNode;
import msl.core.*;
import java.io.IOException;
import java.nio.channels.FileChannel;
import java.nio.file.*;
import java.time.Instant;
import java.util.*;
import java.util.jar.JarFile;

final class Resources {
    interface ModrinthClient {
        com.fasterxml.jackson.databind.JsonNode detail(String project) throws IOException, InterruptedException;
        com.fasterxml.jackson.databind.JsonNode version(String version) throws IOException, InterruptedException;
        com.fasterxml.jackson.databind.JsonNode versions(String project, String gameVersion, Set<String> loaders)
                throws IOException, InterruptedException;
        Path download(Modrinth.Selection selection) throws IOException, InterruptedException;
    }

    @FunctionalInterface
    interface TestCall {
        Object run() throws IOException, InterruptedException;
    }

    private static final ThreadLocal<ModrinthClient> TEST_MODRINTH = new ThreadLocal<>();

    static Object withModrinth(ModrinthClient client, TestCall action) throws IOException, InterruptedException {
        ModrinthClient previous = TEST_MODRINTH.get();
        TEST_MODRINTH.set(client);
        try {
            return action.run();
        } finally {
            if (previous == null) TEST_MODRINTH.remove();
            else TEST_MODRINTH.set(previous);
        }
    }

    private static ModrinthClient modrinth(Data data) throws IOException {
        ModrinthClient override = TEST_MODRINTH.get();
        if (override != null) return override;
        var live = new Modrinth(new Downloads(data.root.resolve("cache")));
        return new ModrinthClient() {
            @Override public com.fasterxml.jackson.databind.JsonNode detail(String p) throws IOException, InterruptedException { return live.detail(p); }
            @Override public com.fasterxml.jackson.databind.JsonNode version(String v) throws IOException, InterruptedException { return live.version(v); }
            @Override public com.fasterxml.jackson.databind.JsonNode versions(String p, String g, Set<String> l) throws IOException, InterruptedException { return live.versions(p, g, l); }
            @Override public Path download(Modrinth.Selection s) throws IOException, InterruptedException { return live.download(s); }
        };
    }

    private static final String META_FILE = "modrinth-meta.json";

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
        if ("resources-updates".equals(args.getFirst())) {
            return checkUpdates(data, dir, instance);
        }
        try (var channel = FileChannel.open(dir.resolve("supervisor.lock"), StandardOpenOption.CREATE,
                StandardOpenOption.WRITE, LinkOption.NOFOLLOW_LINKS)) {
            java.nio.channels.FileLock lock;
            try {
                lock = channel.tryLock();
            } catch (java.nio.channels.OverlappingFileLockException e) {
                throw new IOException("实例正在执行其他维护任务（备份、恢复或版本切换），请稍后再管理资源", e);
            }
            try (lock) {
                if (lock == null || Files.exists(dir.resolve("active.json"), LinkOption.NOFOLLOW_LINKS))
                    throw new IOException("Stop the instance before managing JARs");
                Backups.assertNoPendingRestore(dir);
            if (!Files.exists(resources, LinkOption.NOFOLLOW_LINKS)) Files.createDirectory(resources);
            if (!Files.isDirectory(resources, LinkOption.NOFOLLOW_LINKS)) throw new IOException("Invalid resources folder");
            return switch (args.getFirst()) {
                case "resources-info" -> {
                    var meta = readMeta(dir);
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
                            var row = new LinkedHashMap<String, Object>();
                            row.put("file", name);
                            row.put("enabled", name.endsWith(".jar"));
                            row.put("size", Files.size(path));
                            row.put("modified", Files.getLastModifiedTime(path, LinkOption.NOFOLLOW_LINKS).toString());
                            row.put("descriptors", found);
                            String baseName = name.endsWith(".disabled") ? name.substring(0, name.length() - ".disabled".length()) : name;
                            if (baseName.startsWith("modrinth-") && baseName.endsWith(".jar")) {
                                String projId = baseName.substring("modrinth-".length(), baseName.length() - ".jar".length());
                                JsonNode m = meta.path(projId);
                                if (m.isObject()) {
                                    row.put("projectId", projId);
                                    row.put("projectTitle", m.path("title").asText(projId));
                                    row.put("versionId", m.path("versionId").asText(""));
                                    row.put("versionNumber", m.path("versionNumber").asText(""));
                                    row.put("canRollback", findLatestRollback(dir, projId) != null);
                                }
                            }
                            entries.add(row);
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
                    boolean withDeps = args.size() == 7 && "--with-deps".equals(args.get(6));
                    if ((args.size() != 6 && !withDeps) || !Set.of("--confirm", "--confirm-unknown").contains(args.get(5)))
                        throw new IOException("Review version metadata and confirm installation");
                    var match = matchFor(instance);
                    var modrinth = modrinth(data);
                    boolean allowUnknown = args.get(5).equals("--confirm-unknown");
                    var installed = new ArrayList<Map<String, Object>>();
                    var visited = new HashSet<String>();
                    Path stageDir = Files.createTempDirectory(dir, ".res-stage-");
                    var plan = new ArrayList<StagedInstall>();
                    var placed = new ArrayList<Path>();
                    try {
                        stageRecursive(dir, resources, stageDir, instance, match, modrinth, args.get(3), args.get(4),
                                allowUnknown, withDeps, 0, visited, plan);
                        for (var item : plan) {
                            Files.move(item.stagedJar(), item.target(), StandardCopyOption.REPLACE_EXISTING);
                            placed.add(item.target());
                        }
                        for (var item : plan) {
                            recordMeta(dir, item.selection().project(), item.title(),
                                    item.selection().version(), item.selection().versionNumber(),
                                    item.target().getFileName().toString());
                            installed.add(Map.of("project", item.selection().project(), "title", item.title(),
                                    "version", item.selection().version(), "versionNumber", item.selection().versionNumber(),
                                    "file", item.target().getFileName().toString()));
                        }
                    } catch (IOException | InterruptedException | RuntimeException | Error e) {
                        for (Path p : placed) {
                            try { Files.deleteIfExists(p); } catch (IOException ignored) {}
                        }
                        throw e;
                    } finally {
                        if (Files.exists(stageDir)) Data.discardStage(stageDir);
                    }
                    yield installed.size() == 1 ? installed.getFirst()
                            : Map.of("primary", installed.getFirst(), "installed", installed);
                }
                case "resources-update" -> {
                    if (args.size() != 6 || !Set.of("--confirm", "--confirm-unknown").contains(args.get(5)))
                        throw new IOException("Usage: resources-update UUID plugins|mods PROJECT VERSION_ID --confirm");
                    var match = matchFor(instance);
                    var modrinth = modrinth(data);
                    String projectId = args.get(3);
                    String versionId = args.get(4);
                    var detail = modrinth.detail(projectId);
                    var release = modrinth.version(versionId);
                    var selection = Modrinth.select(detail, release, match.minecraft(), match.loaders(),
                            args.get(5).equals("--confirm-unknown"), true);
                    Path target = jar(resources, "modrinth-" + selection.project() + ".jar");
                    Path disabled = target.resolveSibling(target.getFileName() + ".disabled");
                    boolean wasDisabled = Files.exists(disabled, LinkOption.NOFOLLOW_LINKS)
                            && !Files.exists(target, LinkOption.NOFOLLOW_LINKS);
                    Path existing = Files.exists(target, LinkOption.NOFOLLOW_LINKS) ? target
                            : (Files.exists(disabled, LinkOption.NOFOLLOW_LINKS) ? disabled : null);
                    if (existing == null) throw new IOException("Project is not currently installed: " + projectId);
                    Path finalTarget = wasDisabled ? disabled : target;
                    Path stageDir = Files.createTempDirectory(dir, ".res-update-stage-");
                    try {
                        Path stagedNew = stageValidatedJar(modrinth, selection, instance, stageDir);
                        // Save rollback snapshot only after staged JAR is downloaded and validated
                        Path rollbackDir = dir.resolve("resource-rollback");
                        Data.privateDirectory(rollbackDir);
                        String stamp = Long.toString(Instant.now().toEpochMilli());
                        Files.copy(existing, rollbackDir.resolve(selection.project() + "-" + stamp + ".jar"),
                                StandardCopyOption.REPLACE_EXISTING);
                        Files.move(stagedNew, finalTarget, StandardCopyOption.REPLACE_EXISTING);
                        if (!existing.equals(finalTarget)) Files.deleteIfExists(existing);
                    } finally {
                        if (Files.exists(stageDir)) Data.discardStage(stageDir);
                    }
                    recordMeta(dir, selection.project(), detail.path("title").asText(selection.project()),
                            selection.version(), selection.versionNumber(), finalTarget.getFileName().toString());
                    yield Map.of("project", selection.project(), "version", selection.version(),
                            "versionNumber", selection.versionNumber(), "file", finalTarget.getFileName().toString());
                }
                case "resources-rollback" -> {
                    if (args.size() != 4) throw new IOException("Usage: resources-rollback UUID plugins|mods PROJECT");
                    String projectId = args.get(3);
                    if (!projectId.matches("[A-Za-z0-9_-]{1,64}")) throw new IOException("Invalid Modrinth project ID");
                    Path snapshot = findLatestRollback(dir, projectId);
                    if (snapshot == null) throw new IOException("没有可用的历史版本快照可供回滚");
                    Path target = jar(resources, "modrinth-" + projectId + ".jar");
                    Path disabled = target.resolveSibling(target.getFileName() + ".disabled");
                    boolean wasDisabled = Files.exists(disabled, LinkOption.NOFOLLOW_LINKS)
                            && !Files.exists(target, LinkOption.NOFOLLOW_LINKS);
                    Path dest = wasDisabled ? disabled : target;
                    Path existing = Files.exists(target, LinkOption.NOFOLLOW_LINKS) ? target
                            : (Files.exists(disabled, LinkOption.NOFOLLOW_LINKS) ? disabled : null);
                    Path trashed = null;
                    if (existing != null) {
                        Path trash = dir.resolve("resource-trash");
                        Data.privateDirectory(trash);
                        trashed = trash.resolve(UUID.randomUUID() + "-" + existing.getFileName());
                        Files.move(existing, trashed);
                    }
                    try {
                        Files.move(snapshot, dest, StandardCopyOption.REPLACE_EXISTING);
                    } catch (IOException | RuntimeException | Error e) {
                        if (trashed != null && Files.exists(trashed)) {
                            try { Files.move(trashed, existing, StandardCopyOption.REPLACE_EXISTING); } catch (IOException ignored) {}
                        }
                        throw e;
                    }
                    if (!dest.equals(disabled)) Files.deleteIfExists(disabled);
                    if (!dest.equals(target)) Files.deleteIfExists(target);
                    recordMeta(dir, projectId, readMeta(dir).path(projectId).path("title").asText(projectId),
                            "rolled-back", "已回滚版本", dest.getFileName().toString());
                    yield Map.of("project", projectId, "file", dest.getFileName().toString(), "status", "rolled-back");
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
    }

    private record StagedInstall(Modrinth.Selection selection, String title, Path stagedJar, Path target) {}

    private static void stageRecursive(Path dir, Path resources, Path stageDir, Data.Instance instance, Match match,
                                       ModrinthClient modrinth, String projectId, String versionId,
                                       boolean allowUnknown, boolean withDeps, int depth,
                                       Set<String> visited, List<StagedInstall> plan)
            throws IOException, InterruptedException {
        if (depth > 5) throw new IOException("Dependency chain exceeds maximum depth");
        var detail = modrinth.detail(projectId);
        String resolvedProject = detail.path("id").asText();
        if (!visited.add(resolvedProject)) return;
        JsonNode release;
        if (versionId != null && !versionId.isBlank()) {
            release = modrinth.version(versionId);
            if (!versionId.equals(release.path("id").asText())) throw new IOException("Version identity mismatch");
        } else {
            var versions = modrinth.versions(resolvedProject, match.minecraft(), match.loaders());
            if (!versions.isArray() || versions.isEmpty()) {
                throw new IOException("No compatible Modrinth release for dependency: " + resolvedProject);
            }
            release = versions.get(0);
        }
        var selection = Modrinth.select(detail, release, match.minecraft(), match.loaders(), allowUnknown, withDeps);
        Path target = jar(resources, "modrinth-" + selection.project() + ".jar");
        boolean exists = Files.exists(target, LinkOption.NOFOLLOW_LINKS)
                || Files.exists(target.resolveSibling(target.getFileName() + ".disabled"), LinkOption.NOFOLLOW_LINKS);
        if (exists) {
            if (depth == 0) throw new IOException("A version of this Modrinth project is already installed");
            return;
        }
        Path stagedJar = stageValidatedJar(modrinth, selection, instance, stageDir);
        plan.add(new StagedInstall(selection, detail.path("title").asText(selection.project()), stagedJar, target));
        if (withDeps) {
            for (var dep : selection.requiredDependencies()) {
                if (dep.projectId().isBlank() && dep.versionId().isBlank()) continue;
                String depProj = dep.projectId();
                if (depProj.isBlank() && !dep.versionId().isBlank()) {
                    depProj = modrinth.version(dep.versionId()).path("project_id").asText("");
                }
                if (!depProj.isBlank()) {
                    stageRecursive(dir, resources, stageDir, instance, match, modrinth, depProj, dep.versionId(),
                            true, true, depth + 1, visited, plan);
                }
            }
        }
    }

    private static Path stageValidatedJar(ModrinthClient modrinth, Modrinth.Selection selection,
                                          Data.Instance instance, Path stageDir)
            throws IOException, InterruptedException {
        Path source = modrinth.download(selection);
        try (var archive = new JarFile(source.toFile())) {
            if (archive.size() == 0) throw new IOException("Empty JAR");
            if (instance.provider().equals("neoforge")) checkNeoForge(archive, instance.version());
        }
        Path staged = stageDir.resolve(selection.project() + "-" + UUID.randomUUID() + ".jar");
        Files.copy(source, staged, StandardCopyOption.REPLACE_EXISTING);
        return staged;
    }

    private static List<Map<String, Object>> checkUpdates(Data data, Path dir, Data.Instance instance)
            throws IOException, InterruptedException {
        var meta = readMeta(dir);
        if (meta.isEmpty()) return List.of();
        var match = matchFor(instance);
        var modrinth = modrinth(data);
        var updates = new ArrayList<Map<String, Object>>();
        for (var entry : meta.properties()) {
            String projId = entry.getKey();
            JsonNode info = entry.getValue();
            String currentVersionId = info.path("versionId").asText("");
            var versions = modrinth.versions(projId, match.minecraft(), match.loaders());
            if (!versions.isArray() || versions.isEmpty()) continue;
            var latest = versions.get(0);
            String latestId = latest.path("id").asText("");
            if (!latestId.isBlank() && !latestId.equals(currentVersionId)) {
                updates.add(Map.of(
                        "projectId", projId,
                        "title", info.path("title").asText(projId),
                        "currentVersionId", currentVersionId,
                        "currentVersionNumber", info.path("versionNumber").asText(""),
                        "latestVersionId", latestId,
                        "latestVersionNumber", latest.path("version_number").asText(latestId)));
            }
        }
        return updates;
    }

    private static Match matchFor(Data.Instance instance) throws IOException {
        return switch (instance.provider()) {
            case "paper" -> new Match(instance.version().split("@")[0], Set.of("paper", "spigot", "bukkit"));
            case "fabric" -> new Match(instance.version().split("@")[0], Set.of("fabric"));
            case "forge" -> new Match(instance.version().split("-")[0], Set.of("forge"));
            case "neoforge" -> new Match(Modded.neoForgeMinecraftVersion(instance.version()), Set.of("neoforge"));
            default -> throw new IOException("Custom instance compatibility must be reviewed and imported manually");
        };
    }

    private static ObjectNode readMeta(Path dir) {
        Path file = dir.resolve(META_FILE);
        if (Files.isRegularFile(file, LinkOption.NOFOLLOW_LINKS)) {
            try {
                JsonNode node = Data.read(file, JsonNode.class);
                if (node instanceof ObjectNode obj) return obj;
            } catch (IOException ignored) {}
        }
        return Data.JSON.createObjectNode();
    }

    private static void recordMeta(Path dir, String projectId, String title, String versionId,
                                   String versionNumber, String file) throws IOException {
        var meta = readMeta(dir);
        var item = Data.JSON.createObjectNode();
        item.put("title", title);
        item.put("versionId", versionId);
        item.put("versionNumber", versionNumber);
        item.put("file", file);
        item.put("updatedAt", Instant.now().toString());
        meta.set(projectId, item);
        Data.write(dir.resolve(META_FILE), meta);
    }

    private static Path findLatestRollback(Path dir, String projectId) throws IOException {
        Path rollbackDir = dir.resolve("resource-rollback");
        if (!Files.isDirectory(rollbackDir, LinkOption.NOFOLLOW_LINKS)) return null;
        String prefix = projectId + "-";
        try (var stream = Files.list(rollbackDir)) {
            return stream.filter(p -> Files.isRegularFile(p, LinkOption.NOFOLLOW_LINKS))
                    .filter(p -> p.getFileName().toString().startsWith(prefix) && p.getFileName().toString().endsWith(".jar"))
                    .max(Comparator.comparing(p -> p.getFileName().toString()))
                    .orElse(null);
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
