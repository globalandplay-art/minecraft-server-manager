package msl.app;

import msl.core.Data;
import msl.core.Modrinth;
import org.junit.jupiter.api.Test;
import org.junit.jupiter.api.io.TempDir;
import java.io.IOException;
import java.nio.charset.StandardCharsets;
import java.nio.file.*;
import java.util.*;
import java.util.concurrent.atomic.AtomicBoolean;
import java.util.jar.*;
import java.util.zip.ZipEntry;
import static org.junit.jupiter.api.Assertions.*;

class ResourcesTest {
    @TempDir Path temporary;

    @Test void p1_disabledPluginRemainsDisabledAfterUpdateAndRollback() throws Exception {
        var data = new Data(temporary.resolve("res-disabled-update"));
        UUID id = UUID.randomUUID();
        Path dir = data.instance(id);
        Files.createDirectories(dir.resolve("server/plugins"));
        Data.write(dir.resolve("instance.json"),
                new Data.Instance(id, "PaperSrv", "paper", "1.21.1@1", 21, "java", 25565, 2048));

        Path jarV1 = createPluginJar(temporary.resolve("plugin-v1.jar"), "DemoPlugin", "1.0.0");
        Path jarV2 = createPluginJar(temporary.resolve("plugin-v2.jar"), "DemoPlugin", "2.0.0");
        long len1 = Files.size(jarV1);
        long len2 = Files.size(jarV2);

        var detail = Data.JSON.readTree("{\"id\":\"projA1\",\"title\":\"DemoPlugin\",\"server_side\":\"required\"}");
        var v1Json = Data.JSON.readTree("""
                {"id":"ver1","project_id":"projA1","version_number":"1.0.0","game_versions":["1.21.1"],
                 "loaders":["paper"],"dependencies":[],
                 "files":[{"primary":true,"filename":"demo-1.0.jar","size":%d,
                 "url":"https://cdn.modrinth.com/demo-1.0.jar",
                 "hashes":{"sha1":"1111111111111111111111111111111111111111"}}]}
                """.formatted(len1));
        var v2Json = Data.JSON.readTree("""
                {"id":"ver2","project_id":"projA1","version_number":"2.0.0","game_versions":["1.21.1"],
                 "loaders":["paper"],"dependencies":[],
                 "files":[{"primary":true,"filename":"demo-2.0.jar","size":%d,
                 "url":"https://cdn.modrinth.com/demo-2.0.jar",
                 "hashes":{"sha1":"2222222222222222222222222222222222222222"}}]}
                """.formatted(len2));

        Resources.ModrinthClient client = new Resources.ModrinthClient() {
            @Override public com.fasterxml.jackson.databind.JsonNode detail(String project) { return detail; }
            @Override public com.fasterxml.jackson.databind.JsonNode version(String version) {
                return "ver2".equals(version) ? v2Json : v1Json;
            }
            @Override public com.fasterxml.jackson.databind.JsonNode versions(String p, String g, Set<String> l) {
                return Data.JSON.createArrayNode().add(v2Json).add(v1Json);
            }
            @Override public Path download(Modrinth.Selection selection) {
                return "ver2".equals(selection.version()) ? jarV2 : jarV1;
            }
        };

        Resources.withModrinth(client, () -> {
            Resources.manage(data, List.of("resources-install", id.toString(), "plugins", "projA1", "ver1", "--confirm"));
            Resources.manage(data, List.of("resources-disable", id.toString(), "plugins", "modrinth-projA1.jar"));
            Path pluginsDir = dir.resolve("server/plugins");
            assertFalse(Files.exists(pluginsDir.resolve("modrinth-projA1.jar")));
            assertTrue(Files.isRegularFile(pluginsDir.resolve("modrinth-projA1.jar.disabled")));

            // Update while disabled must keep .jar.disabled
            Resources.manage(data, List.of("resources-update", id.toString(), "plugins", "projA1", "ver2", "--confirm"));
            assertFalse(Files.exists(pluginsDir.resolve("modrinth-projA1.jar")),
                    "Updating a disabled plugin must NOT re-enable it");
            assertTrue(Files.isRegularFile(pluginsDir.resolve("modrinth-projA1.jar.disabled")),
                    "Disabled plugin must stay .jar.disabled after update");
            assertArrayEquals(Files.readAllBytes(jarV2), Files.readAllBytes(pluginsDir.resolve("modrinth-projA1.jar.disabled")));

            // Rollback while disabled must also keep .jar.disabled
            Resources.manage(data, List.of("resources-rollback", id.toString(), "plugins", "projA1"));
            assertFalse(Files.exists(pluginsDir.resolve("modrinth-projA1.jar")),
                    "Rolling back a disabled plugin must NOT re-enable it");
            assertTrue(Files.isRegularFile(pluginsDir.resolve("modrinth-projA1.jar.disabled")),
                    "Disabled plugin must stay .jar.disabled after rollback");
            assertArrayEquals(Files.readAllBytes(jarV1), Files.readAllBytes(pluginsDir.resolve("modrinth-projA1.jar.disabled")));
            return null;
        });
    }

    @Test void p1_installWithDepsIsAtomicWhenDependencyDownloadFails() throws Exception {
        var data = new Data(temporary.resolve("res-deps-atomic"));
        UUID id = UUID.randomUUID();
        Path dir = data.instance(id);
        Files.createDirectories(dir.resolve("server/plugins"));
        Data.write(dir.resolve("instance.json"),
                new Data.Instance(id, "PaperDeps", "paper", "1.21.1@1", 21, "java", 25566, 2048));

        Path mainJar = createPluginJar(temporary.resolve("main.jar"), "MainPlug", "1.0.0");
        Path depJar = createPluginJar(temporary.resolve("dep.jar"), "DepLib", "1.0.0");

        var mainDetail = Data.JSON.readTree("{\"id\":\"projMain1\",\"title\":\"MainPlug\",\"server_side\":\"required\"}");
        var depDetail = Data.JSON.readTree("{\"id\":\"projDep1\",\"title\":\"DepLib\",\"server_side\":\"required\"}");
        var mainVer = Data.JSON.readTree("""
                {"id":"mver1","project_id":"projMain1","version_number":"1.0.0","game_versions":["1.21.1"],
                 "loaders":["paper"],
                 "dependencies":[{"dependency_type":"required","project_id":"projDep1","version_id":"dver1"}],
                 "files":[{"primary":true,"filename":"main.jar","size":%d,
                 "url":"https://cdn.modrinth.com/main.jar",
                 "hashes":{"sha1":"3333333333333333333333333333333333333333"}}]}
                """.formatted(Files.size(mainJar)));
        var depVer = Data.JSON.readTree("""
                {"id":"dver1","project_id":"projDep1","version_number":"1.0.0","game_versions":["1.21.1"],
                 "loaders":["paper"],"dependencies":[],
                 "files":[{"primary":true,"filename":"dep.jar","size":%d,
                 "url":"https://cdn.modrinth.com/dep.jar",
                 "hashes":{"sha1":"4444444444444444444444444444444444444444"}}]}
                """.formatted(Files.size(depJar)));

        var failDep = new AtomicBoolean(true);
        Resources.ModrinthClient client = new Resources.ModrinthClient() {
            @Override public com.fasterxml.jackson.databind.JsonNode detail(String project) {
                return "projDep1".equals(project) ? depDetail : mainDetail;
            }
            @Override public com.fasterxml.jackson.databind.JsonNode version(String version) {
                return "dver1".equals(version) ? depVer : mainVer;
            }
            @Override public com.fasterxml.jackson.databind.JsonNode versions(String p, String g, Set<String> l) {
                return Data.JSON.createArrayNode().add("projDep1".equals(p) ? depVer : mainVer);
            }
            @Override public Path download(Modrinth.Selection selection) throws IOException {
                if ("projDep1".equals(selection.project()) && failDep.get()) {
                    throw new IOException("Simulated dependency download failure");
                }
                return "projDep1".equals(selection.project()) ? depJar : mainJar;
            }
        };

        Resources.withModrinth(client, () -> {
            assertThrows(IOException.class, () -> Resources.manage(data,
                    List.of("resources-install", id.toString(), "plugins", "projMain1", "mver1", "--confirm", "--with-deps")));
            Path pluginsDir = dir.resolve("server/plugins");
            assertFalse(Files.exists(pluginsDir.resolve("modrinth-projMain1.jar")),
                    "Failed dependency must not leave primary JAR behind");
            assertFalse(Files.exists(pluginsDir.resolve("modrinth-projDep1.jar")));
            Path meta = dir.resolve("modrinth-meta.json");
            if (Files.exists(meta)) {
                assertFalse(Files.readString(meta).contains("projMain1"),
                        "Failed dependency must not record orphan metadata");
            }

            // Retry once dependency is healthy -> both install cleanly
            failDep.set(false);
            Resources.manage(data,
                    List.of("resources-install", id.toString(), "plugins", "projMain1", "mver1", "--confirm", "--with-deps"));
            assertTrue(Files.isRegularFile(pluginsDir.resolve("modrinth-projMain1.jar")));
            assertTrue(Files.isRegularFile(pluginsDir.resolve("modrinth-projDep1.jar")));
            return null;
        });
    }

    private static Path createPluginJar(Path jarPath, String name, String version) throws IOException {
        try (var jos = new JarOutputStream(Files.newOutputStream(jarPath))) {
            jos.putNextEntry(new ZipEntry("plugin.yml"));
            jos.write(("name: " + name + "\nversion: " + version + "\nmain: example.Main\n")
                    .getBytes(StandardCharsets.UTF_8));
            jos.closeEntry();
        }
        return jarPath;
    }

    @Test void checksNeoForgeLoaderRangeFromJarDescriptor() throws Exception {
        String descriptor = "[[dependencies.ferritecore]]\nmodId = \"neoforge\"\nversionRange = \"[21.1.218,)\"\n";
        assertThrows(java.io.IOException.class, () -> Resources.checkNeoForgeRange(descriptor, "21.1.172"));
        Resources.checkNeoForgeRange(descriptor.replace("218", "51"), "21.1.172");
    }

    @Test void managesTrustedJarAndPreservesConfiguration() throws Exception {
        var data = new Data(temporary.resolve("data"));
        var id = UUID.randomUUID();
        var instance = data.instance(id);
        var plugins = Files.createDirectories(instance.resolve("server/plugins"));
        Files.writeString(plugins.resolve("config.yml"), "keep: true");
        Data.write(instance.resolve("instance.json"), new Data.Instance(id, "Paper", "paper", "1", 21, "java", 25565, 1024));
        var source = temporary.resolve("test.jar");
        try (var jar = new JarOutputStream(Files.newOutputStream(source))) {
            jar.putNextEntry(new JarEntry("plugin.yml"));
            jar.write(new byte[]{1});
            jar.closeEntry();
        }
        String uuid = id.toString();
        assertThrows(java.io.IOException.class, () -> Resources.manage(data,
                List.of("resources-import", uuid, "plugins", source.toString(), "--unconfirmed")));
        Resources.manage(data, List.of("resources-import", uuid, "plugins", source.toString(), "--trusted-jar"));
        assertEquals(List.of("test.jar"), Resources.manage(data, List.of("resources-list", uuid, "plugins")));
        assertTrue(Resources.manage(data, List.of("resources-info", uuid, "plugins")).toString().contains("plugin.yml"));
        Resources.manage(data, List.of("resources-disable", uuid, "plugins", "test.jar"));
        assertEquals(List.of("test.jar.disabled"), Resources.manage(data, List.of("resources-list", uuid, "plugins")));
        Resources.manage(data, List.of("resources-enable", uuid, "plugins", "test.jar"));
        Files.writeString(instance.resolve("active.json"), "{}");
        assertThrows(java.io.IOException.class, () -> Resources.manage(data, List.of("resources-remove", uuid, "plugins", "test.jar")));
        Files.delete(instance.resolve("active.json"));
        var trashed = Resources.manage(data, List.of("resources-remove", uuid, "plugins", "test.jar"));
        assertTrue(Files.isRegularFile(instance.resolve("resource-trash").resolve(trashed.toString())));
        assertEquals("keep: true", Files.readString(plugins.resolve("config.yml")));
    }
}
