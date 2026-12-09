package msl.core;

import org.junit.jupiter.api.Test;
import org.junit.jupiter.api.io.TempDir;
import java.io.IOException;
import java.nio.file.*;
import static org.junit.jupiter.api.Assertions.*;

class ModdedTest {
    @TempDir Path temp;

    @Test void derivesMinecraftVersionFromNeoForgeAndForge() throws Exception {
        assertEquals("1.21.1", Modded.neoForgeMinecraftVersion("21.1.172"));
        assertEquals("1.21", Modded.neoForgeMinecraftVersion("21.0.167"));
        assertEquals("1.20.4", Modded.neoForgeMinecraftVersion("20.4.237"));
        assertEquals("1.20.1", Modded.forgeMinecraftVersion("1.20.1-47.4.0"));
        assertEquals("1.12.2", Modded.forgeMinecraftVersion("1.12.2-14.23.5.2859"));
        assertThrows(IOException.class, () -> Modded.forgeMinecraftVersion("invalid"));
    }

    @Test void resolvesModernArgsAndLegacyForgeJars() throws Exception {
        Path server = Files.createDirectory(temp.resolve("server"));
        Path argsFile = server.resolve("libraries/net/neoforged/neoforge/21.1.172")
                .resolve(System.getProperty("os.name").startsWith("Windows") ? "win_args.txt" : "unix_args.txt");
        Files.createDirectories(argsFile.getParent());
        Files.writeString(argsFile, "-cp test");
        assertEquals(argsFile, Modded.launchFile(server, "21.1.172", true));

        Path legacyJar = server.resolve("forge-1.12.2-14.23.5.2859.jar");
        Files.writeString(legacyJar, "dummy");
        assertEquals(legacyJar, Modded.launchFile(server, "1.12.2-14.23.5.2859", false));
    }
}
