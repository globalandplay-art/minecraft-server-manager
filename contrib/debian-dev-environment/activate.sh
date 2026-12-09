#!/usr/bin/env bash
# Source this file from Bash to activate the workspace-local tools.
export MSM_ENV_DIR="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd -P)/.local"
export JAVA_HOME="$MSM_ENV_DIR/jdks/21"
export GRADLE_USER_HOME="$MSM_ENV_DIR/gradle-user-home"
export XKB_CONFIG_ROOT="/usr/share/X11/xkb"
export PATH="$JAVA_HOME/bin:$MSM_ENV_DIR/bin:$MSM_ENV_DIR/gradle/bin:$MSM_ENV_DIR/debian/usr/bin:$PATH"

msm_java() {
    case "${1:-}" in 8|17|21|25) ;; *) echo 'Usage: msm_java {8|17|21|25} [java arguments]' >&2; return 2 ;; esac
    local major=$1
    shift
    "$MSM_ENV_DIR/jdks/$major/bin/java" "$@"
}
