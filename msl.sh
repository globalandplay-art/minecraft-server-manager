#!/usr/bin/env sh
set -eu
launcher_dir=$(CDPATH= cd -- "$(dirname -- "$0")" && pwd)
jar="$launcher_dir/MSL.jar"
[ -f "$jar" ] || jar="$launcher_dir/app/build/libs/MSL.jar"
if [ -n "${JAVA_HOME:-}" ]; then
    exec "$JAVA_HOME/bin/java" -jar "$jar" "$@"
fi
exec java -jar "$jar" "$@"
