package msl.core;

import java.io.IOException;
import java.net.URI;
import java.nio.file.Path;
import java.util.*;

final class Paper implements ServerProvider {
    private static final String BASE = "https://fill.papermc.io/v3/projects/paper";
    private static final String DEFAULT_CONTACT = "https://github.com/globalandplay-art/minecraft-server-manager";
    private static final Set<String> API = Set.of("fill.papermc.io");
    private static final Set<String> DATA = Set.of("fill-data.papermc.io");
    private final Downloads downloads;
    private final Vanilla vanilla;

    Paper(Path cache, Vanilla vanilla) throws IOException {
        String contact = System.getenv("MSL_PAPER_CONTACT");
        if (contact == null || contact.isBlank()) {
            contact = DEFAULT_CONTACT;
        } else if (!contact.matches("https://[^\\s()]+|[^\\s()@]+@[^\\s()@]+\\.[^\\s()@]+")) {
            throw new IOException("MSL_PAPER_CONTACT must be a valid https:// URL or email address");
        }
        downloads = new Downloads(cache, "MSL/0.2 (" + contact + ")");
        this.vanilla = vanilla;
    }

    @Override public List<String> versions() throws IOException, InterruptedException {
        var groups = downloads.json(URI.create(BASE), API).required("versions");
        var result = new LinkedHashSet<String>();
        for (var group : groups) for (var version : group) result.add(version.asText());
        return List.copyOf(result);
    }

    @Override public Release download(String spec) throws IOException, InterruptedException {
        if (!spec.matches("[A-Za-z0-9._-]+(?:@[0-9]+)?")) throw new IOException("Invalid Paper version");
        String[] selection = spec.split("@");
        String minecraft = selection[0];
        var builds = downloads.json(URI.create(BASE + "/versions/" + minecraft + "/builds"), API);
        for (var build : builds) {
            if (!(selection.length == 1 ? "STABLE".equals(build.path("channel").asText())
                    : selection[1].equals(build.path("id").asText()))) continue;
            var file = build.required("downloads").required("server:default");
            var artifact = new Downloads.Artifact(URI.create(file.required("url").asText()),
                    file.required("size").longValue(), file.required("checksums").required("sha256").asText());
            int major = Vanilla.javaMajor(vanilla.versionMetadata(minecraft));
            if (major < 8) major = 8;
            return new Release(minecraft + "@" + build.required("id").asText(), major, downloads.fetch(artifact, DATA));
        }
        throw new IOException("No matching Paper build");
    }
}
