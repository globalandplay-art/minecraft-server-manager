package msl.core;

import java.io.IOException;
import java.nio.file.Path;
import java.util.List;

public interface ServerProvider {
    record Release(String version, int javaMajor, Path jar, String loader) {
        public Release(String version, int javaMajor, Path jar) { this(version, javaMajor, jar, null); }
    }
    default void prepare(Release release, Path server, Path executable) throws IOException, InterruptedException {
        java.nio.file.Files.copy(release.jar(), server.resolve("server.jar"));
    }
    List<String> versions() throws IOException, InterruptedException;
    Release download(String version) throws IOException, InterruptedException;
}
