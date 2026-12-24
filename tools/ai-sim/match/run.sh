#!/usr/bin/env bash
# one bots-only offline match on Vengeance with a test runtime DLL (Lateralus 22 Dec: "can I run bots-only offline matches on Vengeance" - "Yes").
# VANILLA=1: the maps' own vanilla AI instead of the FA commander; MAPS=DIR: built scenario folders to test
# usage: run.sh NAME "MAP TEXT" MINUTES [COUNTRY of the human side: 1 Russia, 2 USA, 4 China]     result: work/llm-general-1222/runs/NAME/{Latest.log,shots.jsonl}
set -u; cd /home/sam/tars/work/ba-dev/replicas/codex; N=$1 MAP=$2 MIN=$3 COUNTRY=${4:-4} PC=sam@192.168.1.193 D=ba-aitest-llm; OUT=work/llm-general-1222/runs/$N; mkdir -p $OUT
L='$HOME/.local/share/Steam/steamapps/common/broken_arrow/MelonLoader/Latest.log'
[ "$(ssh $PC 'pgrep -fc BrokenArrow.ex[e]')" = 0 ] || { echo "PC busy: a game is running"; exit 3; }
SRC=work/llm-general-wt/mod/source/runtime-qa; [ -z "$(find $SRC -maxdepth 1 -name "*.cs" -newer /tmp/llm1222/FreedomArrow.Runtime.dll)" ] || { echo "STAGE FAILED: the test DLL is older than the source (build failed or not built)"; exit 6; }
grep -q "dirty=0" /tmp/llm1222/build.txt 2>/dev/null || { echo "STAGE FAILED: the test DLL has source that is not committed ($(cat /tmp/llm1222/build.txt 2>&1))"; exit 6; }
# the DLL must have the version of the installed build, else the game refuses our unit data and plays with the vanilla units (match g77, 24 Dec 2026)
INST=$(ssh $PC "python3 -c 'import json,os;print(json.load(open(os.path.expanduser(\"~/.local/share/Steam/steamapps/common/broken_arrow/UserData/FreedomArrow/payload-manifest.json\")))[\"version\"])'"); grep -q "version=$INST\$" /tmp/llm1222/build.txt || { echo "STAGE FAILED: the PC has $INST, the test DLL is $(cat /tmp/llm1222/build.txt)"; exit 6; }
bin/ba-pc keep >/dev/null 2>&1; ssh $PC "mkdir -p $D"; echo "{\"map\": \"$MAP\", \"deck\": \"\", \"minutes\": $MIN, \"country\": $COUNTRY${LLM:+, \"llm\": \"$LLM\"}${DECKS:+, \"decks\": \"$DECKS\"}${VANILLA:+, \"vanilla\": true}${MARKS:+, \"marks\": true}${FREE:+, \"free\": true}${OFFICERS:+, \"officers\": true}}" > /tmp/autorun-llm.json
cp /tmp/skir1222/BALocalSkirmish.dll /tmp/skir1222/FABALocalSkirmish.dll 2>/dev/null; rsync -a /tmp/skir1222/FABALocalSkirmish.dll /tmp/llm1222/FreedomArrow.Runtime.dll work/llm-general-1222/ai.py $PC:$D/; rsync -a /tmp/autorun-llm.json $PC:$D/autorun.json; ssh $PC "rm -rf $D/maps"; [ -n "${MAPS:-}" ] && rsync -a "$MAPS/" "$PC:$D/maps/"; ssh $PC "rm -rf $D/files"; [ -n "${FILES:-}" ] && rsync -a "$FILES/" "$PC:$D/files/"
S=$(ssh $PC 'bash -s' <<'R' 2>&1
cd ~/ba-aitest-llm; python3 - <<'P'
import json,os,shutil
g=os.path.expanduser('~/.local/share/Steam/steamapps/common/broken_arrow')
if os.path.exists('before.json') and os.path.exists('copy'):
    b=json.load(open('before.json')); assert os.stat(g).st_ino==b['game'],'not the original install'; assert os.stat('copy').st_ino==b['copy'],'not my copy'; shutil.rmtree('copy')
P
python3 ai.py stage && systemctl --user reset-failed ba-aitest-llm 2>/dev/null; systemd-run --user --collect --unit=ba-aitest-llm /usr/bin/python3 $HOME/ba-aitest-llm/ai.py watch && echo watch-on
R
); echo "$S" | tail -3; echo "$S" | grep -q STAGED && echo "$S" | grep -q watch-on || { echo "STAGE FAILED"; exit 4; }
ssh $PC 'bash -c "export XDG_RUNTIME_DIR=/run/user/1000 WAYLAND_DISPLAY=wayland-1 DISPLAY=:0 DBUS_SESSION_BUS_ADDRESS=unix:path=/run/user/1000/bus; export XAUTHORITY=\$(ls /run/user/1000/xauth_* | head -1); setsid steam steam://rungameid/1604270 >/dev/null 2>&1 </dev/null & sleep 1; echo launched"'
n=0; until ssh $PC "grep -qE 'match: offline|no map contains' $L 2>/dev/null"; do n=$((n+1)); [ $n -gt 100 ] && { echo "match never loaded"; break; }; sleep 6; done; date +%T; ssh $PC "grep -hE 'AUTORUN|match: offline' $L | cut -c1-240"; ssh $PC "grep -q 'FREEDOM_ARROW_PAYLOAD_VERIFIED' $L" || { echo "STAGE FAILED: the game refused our unit data"; virgil-vengeance win close BrokenArrow; exit 7; }
ssh $PC "grep -q 'no map contains' $L" && { echo "NO SUCH MAP"; virgil-vengeance win close BrokenArrow; exit 5; }
k=0; until ssh $PC "grep -qE '${VANILLA:+AI spawn UID|}FA_COMMANDER buy t=' $L"; do k=$((k+1)); [ $k -gt 24 ] && { echo "bots never bought anything"; break; }; virgil-vengeance input --into "BrokenArrow" key space >/dev/null 2>&1; sleep 10; done; echo "battle on $(date +%T)"
n=0; until ssh $PC "test -f ~/$D/done.json"; do n=$((n+1)); [ $n -gt $((MIN*6+60)) ] && { echo "no done.json"; break; }; [ $((n % 50)) -eq 0 ] && bin/ba-pc keep >/dev/null 2>&1; sleep 10; done
rsync -a $PC:$D/Latest.log $OUT/; G=$D/copy/UserData; for f in 'FreedomArrow/diagnostics/ai-track-*.jsonl' 'FreedomArrow/diagnostics/match-*.log'; do Y=$(ssh $PC "bash -c 'ls -t ~/$G/$f 2>/dev/null | head -1'"); [ -n "$Y" ] && rsync -a "$PC:$Y" $OUT/$(basename ${f%%-\**}).${f##*.}; done; X=$(ssh $PC "bash -c 'ls -t ~/$D/copy/UserData/FAConquestPrototype/shots-*.jsonl | head -1'"); [ -n "$X" ] && rsync -a "$PC:$X" $OUT/shots.jsonl
ssh $PC "cat ~/$D/done.json"; echo; echo "RUN COMPLETE $(date +%T)"; bin/ba-ai-match $OUT | tee $OUT/match.txt
