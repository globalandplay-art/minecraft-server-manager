#!/usr/bin/env bash
# Pass the inherited HTTP(S) proxy and Linux CA store to Gradle's JVMs.
source "$(dirname -- "${BASH_SOURCE[0]}")/activate.sh"
proxy_opts=$(python3 - <<'PY'
import os
import re
from urllib.parse import urlsplit

for protocol in ("http", "https"):
    value = os.getenv(protocol + "_proxy") or os.getenv(protocol.upper() + "_PROXY")
    if not value:
        continue
    url = urlsplit(value if "://" in value else "http://" + value)
    if url.username or url.password:
        raise SystemExit("Use the platform's credential-free proxy endpoint for Gradle.")
    if not url.hostname or not re.fullmatch(r"[a-zA-Z0-9.:-]+", url.hostname):
        raise SystemExit("Invalid proxy hostname.")
    print(f"-D{protocol}.proxyHost={url.hostname} -D{protocol}.proxyPort={url.port or 80}")
bypass = os.getenv("no_proxy") or os.getenv("NO_PROXY") or ""
hosts = ["localhost", "127.*", "[::1]"]
for host in bypass.split(","):
    host = host.strip()
    if re.fullmatch(r"[a-zA-Z0-9._-]+", host):
        hosts += [host[1:], "*" + host] if host.startswith(".") else [host, "*." + host]
print("-Dhttp.nonProxyHosts=" + "|".join(dict.fromkeys(hosts)))
PY
) || return 1
proxy_opts=${proxy_opts//$'\n'/ }
if [[ -r /etc/ssl/certs/java/cacerts ]]; then
    proxy_opts+=" -Djavax.net.ssl.trustStore=/etc/ssl/certs/java/cacerts"
fi
export JAVA_TOOL_OPTIONS="${JAVA_TOOL_OPTIONS:+$JAVA_TOOL_OPTIONS }$proxy_opts"
unset proxy_opts
