#!/usr/bin/env bash
set -euo pipefail

if [[ $# != 2 ]]; then
    echo 'Usage: build.sh VERIFIED_TEMURIN_WINDOWS_JRE_ZIP OUTPUT_EXE' >&2
    exit 2
fi
packaging=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)
jar="$packaging/../../app/build/libs/MSL.jar"
archive=$(realpath -- "$1")
output=$(realpath -m -- "$2")
test -f "$jar"
printf '%s  %s\n' e15ee1e54a5a3b38027a09cedfa87bc3348d7dd3ce50866dd3d9671d7fffc6c1 "$archive" | sha256sum -c -
work=$(mktemp -d)
trap 'rm -rf -- "$work"' EXIT
unzip -q "$archive" -d "$work"
runtime="$work/jdk-21.0.13.1+2-jre"
test -f "$runtime/bin/java.exe"
test -f "$runtime/bin/javaw.exe"
mkdir -p -- "$(dirname -- "$output")"
"${MAKENSIS:-makensis}" -V3 -DAPP_JAR="$jar" -DRUNTIME_DIR="$runtime" -DSETUP_FILE="$output" "$packaging/MSL.nsi"
