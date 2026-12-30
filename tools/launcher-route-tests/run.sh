#!/usr/bin/env bash
# run.sh DOTNET OUT [SCENARIO...]: builds the test and runs each scenario with an empty launcher folder. Downloads about 1.2 GB per scenario.
set -e; cd "$(dirname "$0")"; dn=$1 out=$2; shift 2; export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
"$dn" build -c Release -o "$out/bin" -v q --nologo
declare -A R=([healthy]='{}' [first-connection]='{"freedomarrow.app":[60000,200000,null]}' [our-address]='{"freedomarrow.app":[200000]}' [breaks-off]='{"freedomarrow.app":[120000000,150000000,null]}'
  [drips]='{"freedomarrow.app":[-200000]}'
  [cloudflare-dead]='{"freedomarrow.app":[200000],"fa-mirror.freedomarrow.workers.dev":[200000]}')
port=18450
for s in "${@:-healthy first-connection our-address breaks-off drips cloudflare-dead}"; do for n in $s; do
  port=$((port+1)); h=$(mktemp -d "$out/home-XXXX"); mkdir -p "$h/.config";   # .NET falls back to the current folder when it does not exist
  RULES=${R[$n]} python3 proxy.py $port & p=$!; for i in $(seq 50); do (echo > /dev/tcp/127.0.0.1/$port) 2>/dev/null && break; sleep .1; done
  echo "== $n ${R[$n]}"; HOME=$h XDG_CONFIG_HOME=$h/.config TMPDIR=$h HTTPS_PROXY=http://127.0.0.1:$port https_proxy=http://127.0.0.1:$port "$dn" "$out/bin/LauncherRouteTests.dll" $n || true
  kill $p; wait $p 2>/dev/null || true; rm -rf "$h"
done; done
