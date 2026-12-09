package msl.app;

import msl.core.*;
import java.io.IOException;
import java.nio.file.*;
import java.nio.file.attribute.PosixFilePermissions;
import java.util.concurrent.TimeUnit;

final class OpenFrpConfig {
    private OpenFrpConfig() {}

    static void verify(Data data, Path source) throws Exception {
        String name = source.getFileName().toString();
        String suffix = name.endsWith(".toml") ? ".toml" : name.endsWith(".ini") ? ".ini" : "";
        if (suffix.isEmpty() || !Files.isRegularFile(source, LinkOption.NOFOLLOW_LINKS))
            throw new IOException("Select a regular INI or TOML file exported from the official panel");
        boolean posix = data.root.getFileSystem().supportedFileAttributeViews().contains("posix");
        Path dir = posix ? Files.createTempDirectory(data.root, ".openfrp-", PosixFilePermissions.asFileAttribute(
                PosixFilePermissions.fromString("rwx------"))) : Files.createTempDirectory(data.root, ".openfrp-");
        try {
            Data.privateDirectory(dir);
            Path config = posix ? Files.createTempFile(dir, "config-", suffix, PosixFilePermissions.asFileAttribute(
                    PosixFilePermissions.fromString("rw-------"))) : Files.createTempFile(dir, "config-", suffix);
            try (var input = Files.newInputStream(source, LinkOption.NOFOLLOW_LINKS)) {
                byte[] value = input.readNBytes(1024 * 1024 + 1);
                try {
                    if (value.length == 0 || value.length > 1024 * 1024) throw new IOException("Invalid configuration size");
                    Files.write(config, value);
                } finally { java.util.Arrays.fill(value, (byte) 0); }
            }
            Path client = OpenFrpClient.install(data);
            var process = new ProcessBuilder(client.toString(), "verify", "--config", config.toString())
                    .directory(dir.toFile()).redirectErrorStream(true)
                    .redirectOutput(ProcessBuilder.Redirect.DISCARD).start();
            try {
                if (!process.waitFor(12, TimeUnit.SECONDS) || process.exitValue() != 0)
                    throw new IOException("OpenFrp config verification failed");
            } finally {
                if (process.isAlive()) {
                    process.destroyForcibly();
                    process.onExit().join();
                }
            }
        } finally {
            Data.discardStage(dir);
        }
    }
}
