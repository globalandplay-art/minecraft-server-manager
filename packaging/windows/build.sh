#!/usr/bin/env bash
set -euo pipefail

if [[ $# -lt 2 || $# -gt 3 ]]; then
    echo 'Usage: build.sh VERIFIED_TEMURIN_WINDOWS_JRE_ZIP OUTPUT_EXE [DESKTOP_PUBLISH_DIR]' >&2
    exit 2
fi

require_file() {
    if [[ ! -f "$1" ]]; then
        echo "ERROR: Required packaging input missing: $1" >&2
        exit 1
    fi
}

packaging=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)
repo=$(cd -- "$packaging/../.." && pwd)
jar="$repo/app/build/libs/MSL.jar"
nsi="$packaging/MSL.nsi"
cmd_file="$packaging/msl.cmd"
archive=$(realpath -- "$1")
output=$(realpath -m -- "$2")

require_file "$jar"
require_file "$nsi"
require_file "$cmd_file"
require_file "$archive"

work=$(mktemp -d)
trap 'rm -rf -- "$work"' EXIT

desktop=""
if [[ $# -eq 3 ]]; then
    desktop=$(realpath -m -- "$3")
elif [[ -n "${DESKTOP_DIR:-}" ]]; then
    desktop=$(realpath -m -- "$DESKTOP_DIR")
fi

if [[ -n "$desktop" ]]; then
    if [[ ! -d "$desktop" ]]; then
        echo "ERROR: Required Windows desktop publish directory missing: $desktop" >&2
        exit 1
    fi
    require_file "$desktop/MSL.Desktop.exe"
    if [[ -f "$desktop/MSL.Desktop.dll" || -f "$desktop/MSL.Desktop.runtimeconfig.json" || -f "$desktop/MSL.Desktop.deps.json" ]]; then
        require_file "$desktop/MSL.Desktop.dll"
        require_file "$desktop/MSL.Desktop.runtimeconfig.json"
        require_file "$desktop/MSL.Desktop.deps.json"
    fi
fi

printf '%s  %s\n' e15ee1e54a5a3b38027a09cedfa87bc3348d7dd3ce50866dd3d9671d7fffc6c1 "$archive" | sha256sum -c -

unzip -q "$archive" -d "$work"
runtime="$work/jdk-21.0.13.1+2-jre"
require_file "$runtime/bin/java.exe"
require_file "$runtime/bin/javaw.exe"

if [[ -z "$desktop" ]]; then
    csproj="$repo/windows-ui/Msl.Desktop.csproj"
    require_file "$csproj"
    desktop="$work/desktop"
    dotnet publish "$csproj" \
        -c Release -r win-x64 --self-contained true \
        -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true \
        -p:DebugType=None -p:DebugSymbols=false \
        -o "$desktop"
    require_file "$desktop/MSL.Desktop.exe"
fi

install_nsh="$work/desktop-install.nsh"
uninstall_nsh="$work/desktop-uninstall.nsh"
: > "$install_nsh"
: > "$uninstall_nsh"

# Record exact desktop artifacts for both NSIS install and uninstall (excluding debug PDBs or duplicated JAR/runtime).
created_dirs=()
mapfile -d '' desktop_files < <(find "$desktop" -type f ! -name '*.pdb' ! -name 'MSL.jar' -print0 | LC_ALL=C sort -z)
if [[ ${#desktop_files[@]} -eq 0 ]]; then
    echo "ERROR: No desktop application files found in: $desktop" >&2
    exit 1
fi

for f in "${desktop_files[@]}"; do
    rel="${f#"$desktop"/}"
    rel_dir=$(dirname -- "$rel")
    win_rel="${rel//\//\\}"
    win_dir="${rel_dir//\//\\}"
    if [[ "$rel_dir" == "." ]]; then
        printf 'SetOutPath "$INSTDIR"\n' >> "$install_nsh"
    else
        printf 'SetOutPath "$INSTDIR\\%s"\n' "$win_dir" >> "$install_nsh"
        created_dirs+=("$win_dir")
    fi
    printf 'File "%s"\n' "$f" >> "$install_nsh"
    printf 'Delete "$INSTDIR\\%s"\n' "$win_rel" >> "$uninstall_nsh"
done

if [[ ${#created_dirs[@]} -gt 0 ]]; then
    mapfile -t sorted_dirs < <(printf '%s\n' "${created_dirs[@]}" | awk '!seen[$0]++' | awk '{ print length($0) "\t" $0 }' | LC_ALL=C sort -rn | cut -f2-)
    for d in "${sorted_dirs[@]}"; do
        printf 'RMDir "$INSTDIR\\%s"\n' "$d" >> "$uninstall_nsh"
    done
fi

mkdir -p -- "$(dirname -- "$output")"
"${MAKENSIS:-makensis}" -V3 \
    -DAPP_VERSION="${APP_VERSION:-0.1.0-dev}" \
    -DAPP_JAR="$jar" \
    -DRUNTIME_DIR="$runtime" \
    -DDESKTOP_DIR="$desktop" \
    -DDESKTOP_INSTALL_NSH="$install_nsh" \
    -DDESKTOP_UNINSTALL_NSH="$uninstall_nsh" \
    -DSETUP_FILE="$output" \
    "$nsi"
