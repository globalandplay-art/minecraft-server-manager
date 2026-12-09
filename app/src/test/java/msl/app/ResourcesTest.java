package msl.app;

import msl.core.Data;
import org.junit.jupiter.api.Test;
import org.junit.jupiter.api.io.TempDir;
import java.nio.file.*;
import java.util.*;
import java.util.jar.*;
import static org.junit.jupiter.api.Assertions.*;

class ResourcesTest {
    @TempDir Path temporary;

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
