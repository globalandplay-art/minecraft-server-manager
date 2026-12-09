package msl.core;

import com.fasterxml.jackson.databind.JsonNode;
import java.io.IOException;
import java.net.URI;
import java.net.URLEncoder;
import java.nio.charset.StandardCharsets;
import java.util.List;
import java.util.Set;

public final class Modrinth {
    private static final String HOST = "api.modrinth.com";
    private final Downloads downloads;

    public Modrinth(Downloads downloads) {
        this.downloads = downloads;
    }

    public JsonNode search(String query, String gameVersion, String loader) throws IOException, InterruptedException {
        if (query.length() > 200 || !gameVersion.matches("[A-Za-z0-9._+-]{1,60}")
                || !Set.of("fabric", "forge", "neoforge", "paper", "bukkit", "spigot", "purpur", "quilt").contains(loader))
            throw new IOException("Provide a query, Minecraft version and supported loader");
        boolean plugin = Set.of("paper", "bukkit", "spigot", "purpur").contains(loader);
        String facets = Data.JSON.writeValueAsString(List.of(
                plugin ? List.of("project_type:plugin", "project_type:mod") : List.of("project_type:mod"),
                List.of("versions:" + gameVersion), loader.equals("paper")
                        ? List.of("categories:paper", "categories:spigot", "categories:bukkit")
                        : List.of("categories:" + loader)));
        return downloads.json(URI.create("https://" + HOST + "/v2/search?limit=20&query="
                + encode(query) + "&facets=" + encode(facets)), Set.of(HOST)).required("hits");
    }

    public JsonNode detail(String project) throws IOException, InterruptedException {
        return lookup("project", project);
    }

    public JsonNode version(String version) throws IOException, InterruptedException {
        return lookup("version", version);
    }

    public JsonNode versions(String project) throws IOException, InterruptedException {
        return lookup("project", project + "/version");
    }

    private JsonNode lookup(String type, String id) throws IOException, InterruptedException {
        if (!id.matches("[A-Za-z0-9_-]{1,128}(/version)?")) throw new IOException("Invalid Modrinth identifier");
        return downloads.json(URI.create("https://" + HOST + "/v2/" + type + "/" + id), Set.of(HOST));
    }

    public record Selection(String project, String version, Downloads.Artifact artifact) {}

    public static Selection select(JsonNode project, JsonNode release, String game, Set<String> loaders,
                                   boolean allowUnknown) throws IOException {
        String projectId = project.path("id").asText();
        String versionId = release.path("id").asText();
        if (!projectId.matches("[A-Za-z0-9]{1,32}") || !versionId.matches("[A-Za-z0-9]{1,32}")
                || !projectId.equals(release.path("project_id").asText()))
            throw new IOException("Modrinth project/version identity mismatch");
        if (!contains(release.path("game_versions"), Set.of(game)) || !contains(release.path("loaders"), loaders))
            throw new IOException("Version does not match the Minecraft version or loader");
        String server = project.path("server_side").asText();
        if (server.equals("unsupported")) throw new IOException("Resource explicitly does not support servers");
        if (!Set.of("required", "optional").contains(server) && !allowUnknown)
            throw new IOException("Server compatibility unknown; review before confirming");
        var dependencies = release.path("dependencies");
        if (!dependencies.isArray()) throw new IOException("Dependency metadata missing");
        for (var dependency : dependencies) {
            if (!Set.of("optional", "embedded").contains(dependency.path("dependency_type").asText()))
                throw new IOException("Resolve required or incompatible dependencies manually before using MSL for this version");
        }
        JsonNode chosen = null;
        for (var file : release.path("files")) {
            if (file.path("primary").asBoolean() && file.path("filename").asText().endsWith(".jar")) {
                if (chosen != null) throw new IOException("Multiple primary JARs");
                chosen = file;
            }
        }
        if (chosen == null) throw new IOException("Version has no primary JAR");
        var artifact = new Downloads.Artifact(URI.create(chosen.required("url").asText()),
                chosen.required("size").longValue(), checksum(chosen.required("hashes")));
        return new Selection(projectId, versionId, artifact);
    }

    private static String checksum(JsonNode hashes) {
        return hashes.hasNonNull("sha512") ? hashes.required("sha512").asText() : hashes.required("sha1").asText();
    }

    public java.nio.file.Path download(Selection selection) throws IOException, InterruptedException {
        return downloads.fetch(selection.artifact(), Set.of("cdn.modrinth.com"));
    }

    private static boolean contains(JsonNode list, Set<String> expected) {
        for (var item : list) if (expected.contains(item.asText())) return true;
        return false;
    }

    private static String encode(String value) { return URLEncoder.encode(value, StandardCharsets.UTF_8); }
}
