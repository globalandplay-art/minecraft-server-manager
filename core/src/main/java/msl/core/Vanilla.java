package msl.core;

import com.fasterxml.jackson.databind.JsonNode;
import java.io.IOException;
import java.net.URI;
import java.util.*;

public final class Vanilla implements ServerProvider {
    private static final URI MANIFEST = URI.create("https://piston-meta.mojang.com/mc/game/version_manifest_v2.json");
    private static final Set<String> HOSTS = Set.of("piston-meta.mojang.com", "piston-data.mojang.com",
            "launchermeta.mojang.com", "launcher.mojang.com");
    private final Downloads downloads;

    public Vanilla(Downloads downloads) { this.downloads = downloads; }

    @Override
    public List<String> versions() throws IOException, InterruptedException {
        List<String> versions = new ArrayList<>();
        for (var item : manifest()) if ("release".equals(item.path("type").asText())) versions.add(item.required("id").asText());
        return versions;
    }

    public List<Map<String, String>> versionCatalog() throws IOException, InterruptedException {
        List<Map<String, String>> catalog = new ArrayList<>();
        for (var item : manifest()) {
            var entry = new LinkedHashMap<String, String>();
            entry.put("id", item.required("id").asText());
            entry.put("type", item.path("type").asText("release"));
            entry.put("releaseTime", item.path("releaseTime").asText(""));
            catalog.add(entry);
        }
        return catalog;
    }

    @Override
    public Release download(String version) throws IOException, InterruptedException {
        var metadata = versionMetadata(version);
        var server = metadata.path("downloads").path("server");
        if (server.isMissingNode()) throw new IOException("No dedicated server for " + version);
        var artifact = new Downloads.Artifact(URI.create(server.required("url").asText()),
                server.required("size").longValue(), server.required("sha1").asText());
        return new Release(version, javaMajor(metadata), downloads.fetch(artifact, HOSTS));
    }

    JsonNode versionMetadata(String version) throws IOException, InterruptedException {
        for (var item : manifest()) {
            if (!version.equals(item.path("id").asText())) continue;
            var artifact = downloads.json(URI.create(item.required("url").asText()), HOSTS);
            if (!version.equals(artifact.path("id").asText())) throw new IOException("Mojang version identity mismatch");
            return artifact;
        }
        throw new IOException("Unknown Mojang version: " + version);
    }

    static int javaMajor(JsonNode metadata) throws IOException {
        int major = metadata.path("javaVersion").path("majorVersion").asInt();
        if (major <= 0) throw new IOException("Mojang Java requirement is missing");
        return major;
    }

    private JsonNode manifest() throws IOException, InterruptedException {
        return downloads.json(MANIFEST, HOSTS).required("versions");
    }
}
