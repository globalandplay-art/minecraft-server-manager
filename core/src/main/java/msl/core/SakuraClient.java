package msl.core;

import java.io.IOException;
import java.net.URI;
import java.nio.file.*;
import java.nio.file.attribute.PosixFilePermissions;
import java.util.Locale;
import java.util.Set;

public final class SakuraClient {
    public static final String VERSION = "0.51.0-sakura-15.1";
    private static final String HOST = "nya.globalslb.net";

    private SakuraClient() {}

    record Release(String filename, Downloads.Artifact artifact, boolean windows) {}

    static Release release(String os, String arch) throws IOException {
        if (!Set.of("amd64", "x86_64").contains(arch.toLowerCase(Locale.ROOT)))
            throw new IOException("No verified SakuraFrp package for this architecture");
        String platform = os.toLowerCase(Locale.ROOT);
        String filename;
        long size;
        String hash;
        boolean windows = platform.startsWith("windows");
        if (windows) {
            filename = "frpc_windows_amd64.exe";
            size = 14209024;
            hash = "64234a5178af28df1a91d416d5cd26012447eb74d0856d06febfb1c8606b0b5f";
        } else if (platform.equals("linux")) {
            filename = "frpc_linux_amd64";
            size = 7051212;
            hash = "f4d07fca61c9a048e17cb171597f49171ce55b1a8bc2e0ab4e2b4d86c444f402";
        } else {
            throw new IOException("No verified SakuraFrp package for this operating system");
        }
        var uri = URI.create("https://" + HOST + "/natfrp/client/frpc/" + VERSION + "/" + filename);
        return new Release(filename, new Downloads.Artifact(uri, size, hash), windows);
    }

    public static Path install(Data data) throws IOException, InterruptedException {
        return install(data, null);
    }

    public static Path install(Data data, Downloads.ProgressListener progress) throws IOException, InterruptedException {
        var release = release(System.getProperty("os.name"), System.getProperty("os.arch"));
        var downloads = new Downloads(data.root.resolve("cache"));
        Path clients = data.root.resolve("clients");
        Data.privateDirectory(clients);
        Path directory = clients.resolve("sakura-" + VERSION);
        Data.privateDirectory(directory);
        Path target = directory.resolve(release.filename());
        if (Files.isRegularFile(target, LinkOption.NOFOLLOW_LINKS) && downloads.matches(target, release.artifact())) {
            if (progress != null) progress.onProgress(release.artifact().size(), release.artifact().size(), "SakuraFrp 客户端已就绪");
            return target;
        }
        Path verified = downloads.fetch(release.artifact(), Set.of(HOST), progress);
        Path staged = Files.createTempFile(directory, ".frpc-", ".tmp");
        try {
            Files.copy(verified, staged, StandardCopyOption.REPLACE_EXISTING, LinkOption.NOFOLLOW_LINKS);
            if (!downloads.matches(staged, release.artifact())) throw new IOException("Staged SakuraFrp checksum mismatch");
            if (!release.windows()) Files.setPosixFilePermissions(staged, PosixFilePermissions.fromString("rwx------"));
            Files.move(staged, target, StandardCopyOption.ATOMIC_MOVE, StandardCopyOption.REPLACE_EXISTING);
            return target;
        } finally {
            Files.deleteIfExists(staged);
        }
    }
}
