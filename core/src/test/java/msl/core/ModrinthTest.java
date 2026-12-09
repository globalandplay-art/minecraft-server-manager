package msl.core;

import java.io.IOException;
import java.util.Set;
import org.junit.jupiter.api.Test;
import static org.junit.jupiter.api.Assertions.*;

class ModrinthTest {
    @Test void gatesServerCompatibilityLoaderAndDependencies() throws Exception {
        var project = Data.JSON.readTree("{\"id\":\"p123\",\"server_side\":\"optional\"}");
        var version = Data.JSON.readTree("""
                {"id":"v123","project_id":"p123","game_versions":["1.21.1"],"loaders":["neoforge"],"dependencies":[],
                 "files":[{"primary":true,"filename":"mod.jar","size":123,"url":"https://cdn.modrinth.com/test.jar",
                 "hashes":{"sha1":"0000000000000000000000000000000000000000"}}]}
                """);
        assertEquals("v123", Modrinth.select(project, version, "1.21.1", Set.of("neoforge"), false).version());
        assertThrows(IOException.class, () -> Modrinth.select(project, version, "1.21.1", Set.of("forge"), false));
        assertThrows(IOException.class, () -> Modrinth.select(project, version, "1.21.2", Set.of("neoforge"), false));
        var mutable = (com.fasterxml.jackson.databind.node.ObjectNode) project;
        mutable.put("server_side", "unsupported");
        assertThrows(IOException.class, () -> Modrinth.select(project, version, "1.21.1", Set.of("neoforge"), true));
        mutable.put("server_side", "optional");
        ((com.fasterxml.jackson.databind.node.ArrayNode) version.get("dependencies")).addObject().put("dependency_type", "required");
        assertThrows(IOException.class, () -> Modrinth.select(project, version, "1.21.1", Set.of("neoforge"), false));
    }
}
