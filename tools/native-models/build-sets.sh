#!/usr/bin/env bash
# Native model sets on the PC (Lateralus 12 Dec 2026, thread Lateralus4: "start the deterministic native-model build fix now";
# plan work/native-determinism-1212/PLAN.md). Replaces the dated set scripts (release-1212.sh, release2-1212.sh, native-full-1211.sh step 4).
# Assets/FA/<SET> is NOT deleted: BuildRocNative.cs keeps unchanged units as they are (inputs.tsv) and writes changed assets in place,
# so an unchanged model gives the same bundle and players download only changed models.
# Usage: build-sets.sh --config dev|release SET...   (SET = PLA USRU PLA2 USRU2; configs from mkset.py: ~/ba-native/<set>-config.json)
#   dev     = the whole config (ROC and TEST units included)
#   release = without the units on the dev-only list, ROC included ($N/dev-only-units.json, a copy of tools/pla-specs/dev-only-units.json;
#             Lateralus 20 Dec 2026: "we will just maintain a list of units that are dev only"). The four dev-only DE models (Osama 4 Dec:
#             KF51/KF41/Gepard/MAN HX77) are on that list.
# Output: ~/ba-native/fa-native/ServerData/FA_<SET>/ (+ bundles.sha256); log ~/ba-native/build-sets.status.
# Unchanged units keep their previous bundle file from ~/ba-native/last-<config>/FA_<SET> (the last output of that config; seed it with the
# published set before the first build).
# Env: FA_CLEAN=0 skips Addressables CleanPlayerContent (test).
#      FA_SEED=1 (once, sets built before inputs.tsv existed): record the current inputs for the existing assets instead of rebuilding them.
set -u
N=$HOME/ba-native; ST=$N/build-sets.status; U=$HOME/Unity/Hub/Editor/6000.3.24f1/Editor/Unity
[ "${1:-}" = --config ] && { CONF=$2; shift 2; } || { echo "usage: $0 --config dev|release SET..." >&2; exit 2; }
case $CONF in dev|release) ;; *) echo "config must be dev or release" >&2; exit 2;; esac
[ $# -gt 0 ] || { echo "no SET given" >&2; exit 2; }
log(){ echo "$(date '+%F %T') $*" | tee -a $ST; }
# ~/ba-native/cores: the cores of the PC this may use, e.g. 16-31, the efficiency cores: the game runs beside it (Osama 30 Dec 2026 01:23: "keep going I told you not to stop"). No file: all cores
[ -s $HOME/ba-native/cores ] && taskset -a -pc "$(cat $HOME/ba-native/cores)" $$ >/dev/null
pgrep -f 'Editor/Unity .*-batchmode' >/dev/null && { log "another Unity batch build is running: stop"; exit 3; }
log "START config=$CONF sets=$*"
rc=0
for set in "$@"; do low=$(echo $set | tr A-Z a-z); cfg=$N/$low-config.json
  [ -f $cfg ] || { log "$set: no $cfg (run mkset.py $set first)"; rc=1; continue; }
  if [ $CONF = release ]; then
    [ -f $N/dev-only-units.json ] || { log "$set: no $N/dev-only-units.json (copy tools/pla-specs/dev-only-units.json from the repo)"; rc=1; continue; }
    [ -f $N/release-still.json ] || { log "$set: no $N/release-still.json (copy tools/native-models/release-still.json from the repo)"; rc=1; continue; }
    python3 - $cfg $N/$low-release-config.json $N/dev-only-units.json $N/release-still.json <<'P'
import json,sys
l=json.load(open(sys.argv[3]));ban=set(l['units']);starts=tuple(l['name_starts'])   # an old copy without name_starts stops here
d=json.load(open(sys.argv[1]));keep=[u for u in d['units'] if not u['name'].startswith(starts) and u['name'] not in ban]
# release-still.json (Osama 31 Dec 2026 08:02, 1 Jan 2027 15:18 "No on turrets"): these turn in dev builds only. In a release the whole vehicle is one piece (flat), no joint of the stand-in is moved, no turret file; armour kits that hang on a joint sit on the hull (unrig), or the plates of a turret would swing beside it (UK Warrior, 1 Jan 2027)
still=set(json.load(open(sys.argv[4]))['units']);done=set()
for u in keep:
    if u['name'] in still:u.update(flat=True,turrets=[],**({'unrig':True} if '@' in (u.get('parts') or '') else {}));u.pop('mounts',None);u.pop('still',None);done.add(u['name'])
json.dump(dict(units=keep),open(sys.argv[2],'w'),indent=1);print(len(d['units']),'->',len(keep),'units (release), turret stands still:',sorted(done))
P
    cfg=$N/$low-release-config.json
  fi
  rm -rf $N/fa-native/ServerData/FA_$set   # build output only; the assets in Assets/FA/$set stay
  L=$N/build-sets-$CONF-$low.log
  log "$set building ($(python3 -c "import json;print(len(json.load(open('$cfg'))['units']))" ) units)"
  FA_SET=$set FA_UNITS=$cfg FA_IN=$N/in/$low timeout ${FA_UNITY_LIMIT:-14400} $U -batchmode -nographics -quit -buildTarget StandaloneWindows64 \
    -projectPath $N/fa-native -executeMethod FANative.BuildRocNative.Run -logFile $L
  r=$?
  # 28 Dec 2026 (1.0.0-dev.11): Unity threw (a stand-in prefab was not in the project) and still ended with 0, so the set looked built. No address list = not built.
  [ $r != 0 ] || [ -s $N/fa-native/ServerData/FA_$set/addresses.txt ] || { r=1; log "$set: NOT BUILT, no addresses.txt: $(grep -m1 -A1 'threw exception' $L | tr '\n' ' ')"; }
  [ $r = 0 ] || rc=$r
  # Previous bundle back for unchanged units (Lateralus 12 Dec, thread Lateralus4: "plan and implement it"). Unity can write an unchanged unit's
  # bundle with the same data in another order (the vanilla template's animator name table), which made players download it again. kept.txt
  # (BuildRocNative.cs) lists the units whose inputs did not change; their bundle from the last output of this config ($N/last-$CONF) goes
  # back. The catalog has no bundle CRC (BuildRocNative.cs), so the kept file loads. The new output then becomes the last output.
  O=$N/fa-native/ServerData/FA_$set; P=$N/last-$CONF/FA_$set; back=0
  # 13 Dec 2026 (0.9.13b): only bundles from the same builder version go back. The last output of a config can come from an older
  # builder (0.9.13b raised BUILDER; a failed run leaves the last output untouched), and its bundles must not replace the new ones.
  same=0; [ -f $O/builder.txt ] && [ -f $P/builder.txt ] && cmp -s $O/builder.txt $P/builder.txt && same=1
  [ $same = 1 ] || { [ -f $O/kept.txt ] && log "$set: last output is from another builder version: no previous bundles put back"; }
  if [ $r = 0 ] && [ $same = 1 ] && [ -f $O/kept.txt ]; then
    while read -r a; do [ -n "$a" ] || continue
      b=$(echo "$a" | tr A-Z/ a-z_); b=fa_${low}_assets_$b.bundle
      [ -f $P/$b ] && [ -f $O/$b ] && ! cmp -s $P/$b $O/$b && { cp -p $P/$b $O/$b; back=$((back+1)); log "$set: previous bundle kept for $a (unchanged inputs)"; }
    done < $O/kept.txt
  fi
  if [ $r = 0 ]; then
    [ -f $O/kept.txt ] && mv $O/kept.txt $N/build-sets-$CONF-$low.kept.txt
    mkdir -p $N/last-$CONF && rm -rf $P.tmp && cp -a --reflink=auto $O $P.tmp && rm -rf $P && mv $P.tmp $P
  fi
  (cd $N/fa-native/ServerData/FA_$set 2>/dev/null && sha256sum * > ../FA_$set.sha256 && mv ../FA_$set.sha256 bundles.sha256)
  log "$set built rc=$r: $(grep -o "FANATIVE build error='[^']*'" $L | tail -1); $(grep -o 'FANATIVE inputs: [^;]*' $L | tail -1), $back previous bundle(s) put back; $(du -sh $N/fa-native/ServerData/FA_$set 2>/dev/null | cut -f1) $(wc -l < $N/fa-native/ServerData/FA_$set/addresses.txt 2>/dev/null) addresses"
done
log "DONE rc=$rc"
exit $rc
