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
    require_file "$desktop/MSL.Updater.exe"
fi

printf '%s  %s\n' e15ee1e54a5a3b38027a09cedfa87bc3348d7dd3ce50866dd3d9671d7fffc6c1 "$archive" | sha256sum -c -

if [[ -z "$desktop" ]]; then
    csproj="$repo/windows-ui/Msl.Desktop.csproj"
    updater_csproj="$repo/windows-ui/Msl.Updater/Msl.Updater.csproj"
    require_file "$csproj"
    require_file "$updater_csproj"
    desktop="$work/desktop"
    dotnet publish "$csproj" \
        -c Release -r win-x64 --self-contained true \
        -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true \
        -p:DebugType=None -p:DebugSymbols=false \
        -o "$desktop"
    dotnet publish "$updater_csproj" \
        -c Release -r win-x64 --self-contained true \
        -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true \
        -p:DebugType=None -p:DebugSymbols=false \
        -o "$desktop"
    require_file "$desktop/MSL.Desktop.exe"
    require_file "$desktop/MSL.Updater.exe"
fi

# Use the same verified input set, transaction helper and ownership manifest as Windows.
pwsh -NoProfile -File "$packaging/Build-Offline.ps1" -RuntimeZip "$archive" \
    -Desktop "$desktop" -Setup "$output" -Version "${APP_VERSION:-$(date +%Y-%m-%d_%H-%M)}" \
    -Compiler "${MAKENSIS:-makensis}"
