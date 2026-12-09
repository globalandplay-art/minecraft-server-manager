package msl.core;

import java.io.IOException;
import java.net.URI;
import java.nio.file.*;
import java.nio.file.attribute.PosixFilePermissions;
import java.util.Locale;
import java.util.Set;
import org.apache.commons.compress.archivers.ArchiveEntry;
import org.apache.commons.compress.archivers.ArchiveInputStream;
import org.apache.commons.compress.archivers.tar.*;
import org.apache.commons.compress.archivers.zip.*;
import org.apache.commons.compress.compressors.gzip.GzipCompressorInputStream;

public final class OpenFrpClient {
    public static final String VERSION = "OF_0.72.1_e260f95c_261204";
    private static final String HOST = "staticassets.naids.com";

    private OpenFrpClient() {}

    record Release(String filename, boolean windows, Downloads.Artifact archive, Downloads.Artifact binary) {}

    static Release release(String os, String arch) throws IOException {
        if (!Set.of("amd64", "x86_64").contains(arch.toLowerCase(Locale.ROOT)))
            throw new IOException("No verified OpenFrp package for this architecture");
        String platform = os.toLowerCase(Locale.ROOT);
        boolean windows = platform.startsWith("windows");
        if (!windows && !platform.equals("linux"))
            throw new IOException("No verified OpenFrp package for this operating system");
        String name = windows ? "frpc_windows_amd64" : "frpc_linux_amd64";
        var uri = URI.create("https://" + HOST + "/client/" + VERSION + "/" + name + (windows ? ".zip" : ".tar.gz"));
        return new Release(name + (windows ? ".exe" : ""), windows,
                new Downloads.Artifact(uri, windows ? 7087963 : 7102927,
                        windows ? "5f1585682e0f2f32506ad569ec3c9b6ff4bd5c56cc7418aa93b0b4129d740434"
                                : "5c5254d418e30ee1c3743d3a3f5ed6278e4ce560867d4f51705896eec849f9fd"),
                new Downloads.Artifact(uri, windows ? 7248384 : 7236540,
                        windows ? "acc021190ea1b03240e76f67e0a83bbb80591e2f5ab93b9c94bdd7d9c8ed8a24"
                                : "f302babc8649668139c31a0aced5b95bcc36a4290053b349538fe3d53c5d713a"));
    }

    public static Path install(Data data) throws IOException, InterruptedException {
        var release = release(System.getProperty("os.name"), System.getProperty("os.arch"));
        var downloads = new Downloads(data.root.resolve("cache"));
        Path archive = downloads.fetch(release.archive(), Set.of(HOST));
        Path clients = data.root.resolve("clients");
        Data.privateDirectory(clients);
        Path directory = clients.resolve("openfrp-" + VERSION);
        Data.privateDirectory(directory);
        Path staged = Files.createTempFile(directory, ".frpc-", ".tmp");
        try {
            extract(archive, staged, release);
            if (!downloads.matches(staged, release.binary())) throw new IOException("OpenFrp binary checksum mismatch");
            if (!release.windows()) Files.setPosixFilePermissions(staged, PosixFilePermissions.fromString("rwx------"));
            return Files.move(staged, directory.resolve(release.filename()),
                    StandardCopyOption.ATOMIC_MOVE, StandardCopyOption.REPLACE_EXISTING);
        } finally {
            Files.deleteIfExists(staged);
        }
    }

    static void extract(Path archive, Path staged, Release release) throws IOException {
        try (var raw = Files.newInputStream(archive);
             ArchiveInputStream<? extends ArchiveEntry> entries = release.windows() ? new ZipArchiveInputStream(raw)
                     : new TarArchiveInputStream(GzipCompressorInputStream.builder().setInputStream(raw).get())) {
            var item = entries.getNextEntry();
            boolean regular = switch (item) {
                case TarArchiveEntry tar -> tar.isFile() && !tar.isSymbolicLink() && !tar.isLink() && !tar.isSparse();
                case ZipArchiveEntry zip -> !zip.isUnixSymlink() && !zip.isDirectory();
                case null, default -> false;
            };
            if (!regular || !item.getName().equals(release.filename()) || item.getSize() != release.binary().size()
                    || !entries.canReadEntryData(item)) throw new IOException("Unexpected OpenFrp archive entry");
            try (var out = Files.newOutputStream(staged)) {
                long remaining = release.binary().size();
                byte[] chunk = new byte[65536];
                while (remaining > 0) {
                    int n = entries.read(chunk, 0, (int) Math.min(remaining, chunk.length));
                    if (n < 0) throw new IOException("Truncated OpenFrp executable");
                    remaining -= n;
                    out.write(chunk, 0, n);
                }
                if (entries.read() != -1 || entries.getNextEntry() != null)
                    throw new IOException("Unexpected extra data in OpenFrp archive");
            }
        }
    }
}
