package msl.core;

import org.junit.jupiter.api.Test;
import org.junit.jupiter.api.io.TempDir;
import java.io.*;
import java.nio.file.*;
import java.util.zip.*;
import static org.junit.jupiter.api.Assertions.*;

class JavaRuntimeTest {
    @TempDir Path temp;

    @Test void extractsExpectedPaths() throws IOException {
        Path output = Files.createDirectory(temp.resolve("result"));
        JavaRuntime.extract(zip("jdk/bin/test"), output, true);
        assertEquals(42, Files.readAllBytes(output.resolve("bin/test"))[0]);
    }

    @Test void rejectsPathTraversalBeforeWriting() throws IOException {
        Path output = Files.createDirectory(temp.resolve("result"));
        assertThrows(IOException.class, () -> JavaRuntime.extract(zip("jdk/../escaped"), output, true));
        assertFalse(Files.exists(temp.resolve("escaped")));
        try (var files = Files.list(output)) { assertEquals(0, files.count()); }
    }

    @Test void rejectsWindowsStreamPaths() throws IOException {
        Path output = Files.createDirectory(temp.resolve("result"));
        assertThrows(IOException.class, () -> JavaRuntime.extract(zip("jdk/bin/test:stream"), output, true));
    }

    private Path zip(String name) throws IOException {
        Path zip = temp.resolve("data.zip");
        try (var output = new ZipOutputStream(Files.newOutputStream(zip))) {
            output.putNextEntry(new ZipEntry(name));
            output.write(42);
            output.closeEntry();
        }
        return zip;
    }
}
