package msl.core;

import java.nio.file.*;
import java.io.IOException;
import java.util.zip.*;
import org.junit.jupiter.api.Test;
import org.junit.jupiter.api.io.TempDir;
import static org.junit.jupiter.api.Assertions.*;

class OpenFrpClientTest {
    @TempDir Path temp;

    @Test void selectsPinnedPlatformAndRejectsUnexpectedArchiveEntry() throws Exception {
        var windows = OpenFrpClient.release("Windows 11", "amd64");
        assertEquals("frpc_windows_amd64.exe", windows.filename());
        assertEquals("frpc_linux_amd64", OpenFrpClient.release("Linux", "x86_64").filename());
        assertThrows(IOException.class, () -> OpenFrpClient.release("Linux", "aarch64"));
        Path archive = temp.resolve("wrong.zip");
        try (var output = new ZipOutputStream(Files.newOutputStream(archive))) {
            output.putNextEntry(new ZipEntry("../frpc_windows_amd64.exe"));
            output.write(1);
        }
        Path stage = temp.resolve("stage");
        assertThrows(IOException.class, () -> OpenFrpClient.extract(archive, stage, windows));
        assertFalse(Files.exists(stage));
    }
}
