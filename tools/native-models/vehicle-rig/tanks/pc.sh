#!/usr/bin/env bash
# pc.sh RUN TRY : one Unity run of the tanks in RUN/ in the test set UKV (order V1066; only while no game runs, no build from it).
# Saved before, with hashes, and put back after, whatever the run does: output of the set, last-dev, its config, the builder, inputs of the same name. One line in his ~/.agent-changes.log per start
[ -e ~/.cache/ba-pc/sam-hands-off ] && { echo "STOP: Osama's PC is closed to all bots until his own word (sam-hands-off)"; exit 9; }   # V1151, V1160: never remove that file, never wake the PC for this
set -u; T=$(cd "$(dirname "$0")" && pwd); PC=${BA_PC:?the build PC, user@address}; RUN=$1; TRY=$2; echo "START $(date +%T) $RUN try $TRY"
ssh -o ConnectTimeout=12 $PC bash -s <<'P' || exit 1
pgrep -f '[B]rokenArrow.exe' >/dev/null && { echo "STOP: a game runs"; exit 1; }; pgrep -f '[E]ditor/Unity .*-batchmode' >/dev/null && { echo "STOP: a Unity build runs"; exit 1; }; [ "$(cat ba-native/cores)" = 16-31 ] && df -BG /home | tail -1
P
ssh $PC "mkdir -p ba-native/ukv/tanks-$RUN" && rsync -a --delete $T/$RUN/ $PC:ba-native/ukv/tanks-$RUN/ || exit 1
timeout 1300 ssh -o ServerAliveInterval=30 $PC bash -s $RUN $TRY <<'P'
set -u; RUN=tanks-$1; N=$HOME/ba-native; R=$N/ukv/$RUN; B=$N/ukv/backup-$RUN-try$2; O=$N/fa-native/ServerData/FA_UKV; ED=$N/fa-native/Assets/Editor; [ -e $B ] && { echo "STOP: $B is there already"; exit 1; }; mkdir -p $B/in $N/in/ukv $N/fa-native/Assets/FAVehicles; h(){ (cd "$1" && find . -type f -exec sha256sum {} + | sort -k2); }
cp -a $O $B/FA_UKV && h $O > $B/out.sha && cp -a $N/ukv-config.json $B/ && cp -a $ED/BuildVehicle.cs $ED/BuildRocNative.cs $B/ || { echo "STOP: could not save"; exit 1; }; [ -d $N/last-dev/FA_UKV ] && cp -a $N/last-dev/FA_UKV $B/last && h $N/last-dev/FA_UKV > $B/last.sha; for f in $R/in/*; do [ -e $N/in/ukv/$(basename $f) ] && cp -a $N/in/ukv/$(basename $f) $B/in/; done; echo "saved: $(wc -l < $B/out.sha) output files, $(wc -l < $B/last.sha 2>/dev/null) in last-dev"
pgrep -f '[B]rokenArrow.exe' >/dev/null && { echo "STOP: a game runs"; exit 1; }
back(){ rm -rf $O && cp -a $B/FA_UKV $O; cp -a $B/ukv-config.json $N/; cp -a $B/BuildVehicle.cs $B/BuildRocNative.cs $ED/; [ -d $B/last ] && rm -rf $N/last-dev/FA_UKV && cp -a $B/last $N/last-dev/FA_UKV; [ -n "$(ls $B/in)" ] && cp -a $B/in/* $N/in/ukv/
h $O | cmp - $B/out.sha && echo "PUT BACK: output, $(wc -l < $B/out.sha) files, every sha256 as before"; [ -f $B/last.sha ] && h $N/last-dev/FA_UKV | cmp - $B/last.sha && echo "PUT BACK: last-dev the same"; cmp $B/ukv-config.json $N/ukv-config.json && cmp $B/BuildVehicle.cs $ED/BuildVehicle.cs && cmp $B/BuildRocNative.cs $ED/BuildRocNative.cs && echo "PUT BACK: config, builder"
echo "$(date -Is) | ba-codex | ~/ba-native: Unity test run of own-rig tanks, set UKV, $RUN try ${B##*try} (new: in/ukv of ukv/$RUN/in, fa-native/Assets/FAVehicles of ukv/$RUN/veh, ukv/$RUN; set output, last-dev, config and builder put back, sha256 checked) | V1066 | revert: rm -r those, saved state in $B" >> ~/.agent-changes.log; }
trap back EXIT
[ -f $R/extras.json ] && { python3 $R/extras.py $N $R || { echo "STOP: extras"; exit 1; }; }
cp $R/BuildVehicle.cs $R/BuildRocNative.cs $ED/; cp $R/in/* $N/in/ukv/; cp -r $R/veh/. $N/fa-native/Assets/FAVehicles/; cp $R/units.json $N/ukv-config.json
cd $N; S=$(date +%s); FA_UNITY_LIMIT=1100 timeout 1200 ionice -c3 nice -n 19 bash build-sets.sh --config dev UKV 2>&1 | tail -6; echo "UNITY SECONDS $(( $(date +%s) - S ))"; rm -rf $R/out; [ -d $O ] && cp -a $O $R/out
P
echo "rc $?"; rm -rf $T/pull-$RUN; mkdir -p $T/pull-$RUN; rsync -a $PC:ba-native/ukv/tanks-$RUN/out/ $T/pull-$RUN/; rsync -a $PC:ba-native/build-sets-dev-ukv.log $T/pull-$RUN/; ls -la $T/pull-$RUN | awk '{print $5,$9}'; ssh $PC "pgrep -af '[E]ditor/Unity|[b]lender' | cut -c1-100"; echo "windows I opened: none (Unity ran without a window); still running there: the lines above, if any"; echo "END $(date +%T)"
