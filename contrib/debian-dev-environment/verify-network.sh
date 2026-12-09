#!/usr/bin/env bash
set -uo pipefail
probe() {
    local label=$1 url=$2 status
    if status=$(curl --fail --silent --show-error --location --max-time 30 --output /dev/null --write-out '%{http_code}' "$url"); then
        printf 'PASS %-20s %s\n' "$label" "$status"
    else
        printf 'FAIL %-20s %s\n' "$label" "$status"
        return 1
    fi
}
pids=()
probe 'Maven Central' https://repo.maven.apache.org/maven2/org/junit/jupiter/junit-jupiter/5.13.4/junit-jupiter-5.13.4.pom & pids+=("$!")
probe 'Gradle' https://services.gradle.org/distributions/gradle-8.14.3-bin.zip.sha256 & pids+=("$!")
probe 'Gradle Plugin Portal' https://plugins.gradle.org/m2/org/openjfx/javafxplugin/org.openjfx.javafxplugin.gradle.plugin/0.1.0/org.openjfx.javafxplugin.gradle.plugin-0.1.0.pom & pids+=("$!")
probe 'GitHub' https://api.github.com/repos/gradle/gradle & pids+=("$!")
probe 'Minecraft manifest' https://piston-meta.mojang.com/mc/game/version_manifest_v2.json & pids+=("$!")
probe 'Minecraft libraries' https://libraries.minecraft.net/com/mojang/brigadier/1.0.18/brigadier-1.0.18.pom & pids+=("$!")
verify_minecraft_downloads() (
    set -e -o pipefail
    local manifest=https://piston-meta.mojang.com/mc/game/version_manifest_v2.json
    local version version_json asset_index asset_hash server
    version=$(curl -fLsS --max-time 30 "$manifest" | python3 -c 'import json,sys; print(next(v["url"] for v in json.load(sys.stdin)["versions"] if v["id"] == "1.21.1"))')
    version_json=$(curl -fLsS --max-time 30 "$version")
    asset_index=$(python3 -c 'import json,sys; print(json.load(sys.stdin)["assetIndex"]["url"])' <<<"$version_json")
    asset_hash=$(curl -fLsS --max-time 30 "$asset_index" | python3 -c 'import json,sys; print(min(json.load(sys.stdin)["objects"].values(), key=lambda obj: obj["size"])["hash"])')
    server=$(python3 -c 'import json,sys; print(json.load(sys.stdin)["downloads"]["server"]["url"])' <<<"$version_json")
    local result
    result=$(curl -fLsSI --max-time 30 --output /dev/null --write-out '%{http_code}' "$server")
    printf 'PASS %-20s %s (HEAD)\n' 'Minecraft server JAR' "$result"
    probe 'Minecraft assets' "https://resources.download.minecraft.net/${asset_hash:0:2}/$asset_hash"
)
verify_minecraft_downloads & pids+=("$!")
probe 'Paper API' https://fill.papermc.io/v3/projects/paper & pids+=("$!")
probe 'Paper Maven' https://repo.papermc.io/repository/maven-public/io/papermc/paper/paper-api/1.21.4-R0.1-SNAPSHOT/maven-metadata.xml & pids+=("$!")
probe 'Fabric Meta' https://meta.fabricmc.net/v2/versions/loader & pids+=("$!")
probe 'Fabric Maven' https://maven.fabricmc.net/net/fabricmc/fabric-loader/maven-metadata.xml & pids+=("$!")
probe 'Forge Maven' https://maven.minecraftforge.net/net/minecraftforge/forge/maven-metadata.xml & pids+=("$!")
probe 'NeoForge Maven' https://maven.neoforged.net/releases/net/neoforged/neoforge/maven-metadata.xml & pids+=("$!")
probe 'Adoptium' 'https://api.adoptium.net/v3/assets/latest/21/hotspot?architecture=x64&image_type=jdk&os=linux&vendor=eclipse' & pids+=("$!")
failed=0
for pid in "${pids[@]}"; do wait "$pid" || failed=1; done
exit "$failed"
