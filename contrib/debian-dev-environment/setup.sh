#!/usr/bin/env bash
set -euo pipefail
umask 077
source "$(dirname -- "${BASH_SOURCE[0]}")/activate.sh"
for tool in git curl wget unzip zip python3 apt-get dpkg-deb sha256sum flock; do
    command -v "$tool" >/dev/null || { echo "Missing prerequisite: $tool" >&2; exit 1; }
done
. /etc/os-release
if [[ $ID != debian || $VERSION_CODENAME != trixie || $(uname -m) != x86_64 ]]; then
    echo 'This installer targets Debian 13 (trixie), x86_64.' >&2
    exit 1
fi
mkdir -p "$MSM_ENV_DIR"/{jdks,bin}
exec 9>"$MSM_ENV_DIR/setup.lock"
flock 9
stage=$(mktemp -d "$MSM_ENV_DIR/.setup.XXXXXX")
trap 'rm -rf -- "$stage"' EXIT
download() { curl --fail --silent --show-error --location --retry 2 --connect-timeout 15 --max-time 240 "$@"; }

install_java() (
    local major=$1 version url checksum
    if [[ -x $MSM_ENV_DIR/jdks/$major/bin/javac ]]; then return; fi
    download "https://api.adoptium.net/v3/assets/latest/$major/hotspot?architecture=x64&image_type=jdk&os=linux&vendor=eclipse" -o "$stage/java-$major.json"
    mapfile -t metadata < <(python3 - "$stage/java-$major.json" <<'PY'
import json, sys
with open(sys.argv[1]) as source:
    asset = json.load(source)[0]
print(asset["release_name"])
print(asset["binary"]["package"]["link"])
print(asset["binary"]["package"]["checksum"])
PY
    )
    version=${metadata[0]}
    url=${metadata[1]}
    checksum=${metadata[2]}
    echo "Installing Temurin $version"
    download "$url" -o "$stage/java-$major.tar.gz"
    printf '%s  %s\n' "$checksum" "$stage/java-$major.tar.gz" | sha256sum --check
    mkdir -p "$stage/java-$major"
    tar -xzf "$stage/java-$major.tar.gz" -C "$stage/java-$major" --strip-components=1
    "$stage/java-$major/bin/javac" -version
    mv -T -- "$stage/java-$major" "$MSM_ENV_DIR/jdks/$major"
)

install_gradle() (
    local version=8.14.3 checksum
    if [[ -x $MSM_ENV_DIR/gradle/bin/gradle ]]; then return; fi
    local url="https://downloads.gradle.org/distributions/gradle-$version-bin.zip"
    checksum=$(download "$url.sha256")
    download "$url" -o "$stage/gradle.zip"
    printf '%s  %s\n' "$checksum" "$stage/gradle.zip" | sha256sum --check
    printf '%s\n' "$checksum" > "$MSM_ENV_DIR/gradle.sha256"
    unzip -q "$stage/gradle.zip" -d "$stage"
    mv -T -- "$stage/gradle-$version" "$MSM_ENV_DIR/gradle"
)

install_display() (
    if [[ -x $MSM_ENV_DIR/debian/usr/bin/Xvfb ]]; then return; fi
    local aptdir="$stage/apt"
    mkdir -p "$aptdir"/{lists/partial,archives/partial} "$stage/debian"
    printf 'deb [signed-by=/usr/share/keyrings/debian-archive-keyring.gpg] https://deb.debian.org/debian trixie main\n' > "$aptdir/sources.list"
    printf "#clear APT::Update::Post-Invoke;\n#clear DPkg::Post-Invoke;\n" > "$aptdir/apt.conf"
    local opts=(-c "$aptdir/apt.conf" -o Debug::NoLocking=true -o "Dir::Etc::sourcelist=$aptdir/sources.list" -o 'Dir::Etc::sourceparts=-'
        -o "Dir::State::lists=$aptdir/lists" -o "Dir::Cache::archives=$aptdir/archives"
        -o "Dir::Cache::pkgcache=$aptdir/pkgcache" -o "Dir::Cache::srcpkgcache=$aptdir/srcpkgcache"
        -o 'APT::Install-Recommends=false')
    apt-get "${opts[@]}" update
    apt-get "${opts[@]}" -y --download-only install xvfb xauth x11-xkb-utils xkb-data libgtk-3-0t64 libgdk-pixbuf-2.0-0 libxtst6 libxi6 libxrender1 libgl1 libasound2t64 fonts-dejavu-core
    for archive in "$aptdir"/archives/*.deb; do dpkg-deb -x "$archive" "$stage/debian"; done
    mv -T -- "$stage/debian" "$MSM_ENV_DIR/debian"
)
pids=()
for major in 8 17 21 25; do install_java "$major" & pids+=("$!"); done
install_gradle & pids+=("$!")
install_display & pids+=("$!")
failed=0
for pid in "${pids[@]}"; do wait "$pid" || failed=1; done
if (( failed )); then exit 1; fi
install -m 755 "$(dirname -- "${BASH_SOURCE[0]}")/xvfb-local.sh" "$MSM_ENV_DIR/bin/Xvfb"
echo 'Tools installed. Source activate.sh to set JAVA_HOME and PATH.'
