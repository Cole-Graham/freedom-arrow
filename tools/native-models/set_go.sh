#!/usr/bin/env bash
# set_go.sh SET_FOLDER CONFIG SET... : the ONE way a native set is built on the PC (Virgil V1003 3d: a repaired sheet was left out twice because putting files in and building were two steps by hand). SET_FOLDER = work/set-devN with usru/ usru2/ pla/ pla2/ and crunch.txt.
# 1 every sheet of repaired-sheets.json that lies in the folder holds its repair; 2 what has to be crunched is on crunch.txt: an Armory colour, normal or mask file that is still uncrunched stops; 3 the files go to ~/ba-native/in and are read back, each with its sha256;
# 4 the repaired sheets are looked at again AS THEY LIE ON THE PC, also when the folder has none of them; 5 build-sets.sh. Only on Virgil's start note: it uses Unity on Osama's PC.   DRY=1: steps 1 and 2 only
set -euo pipefail; H=$(cd "$(dirname "$0")" && pwd); D=$(realpath "$1"); CONF=$2; shift 2; PY=/home/sam/tars/work/ba-dev/replicas/codex/work/freedom-arrow/.venv/bin/python; R=sam@192.168.1.193; T=$(mktemp -d); trap 'rm -rf $T' EXIT
$PY "$H/repaired_sheets.py" inputs "$D"
$PY - "$D" <<'P'
import sys,struct;from pathlib import Path
D=Path(sys.argv[1]);bad=[]
for f in sorted(D.glob('*/*_static*.fat')):
    if '_lo_' in f.name:continue
    w,h,fmt,*_=struct.unpack('<6i',f.read_bytes()[4:28])
    if fmt not in(28,29):bad.append(f'{f.parent.name}/{f.name} {w} x {h}')
L=(D/'crunch.txt').read_text() if (D/'crunch.txt').exists() else '';miss=[b for b in bad if b.split(' ')[0].split('/')[1] not in L];print(len(bad),'Armory sheets wait for the crunch,',len(miss),'of them are NOT on crunch.txt')
for m in miss:print('  NOT ON THE LIST',m)
sys.exit(bool(miss))
P
[ -z "${DRY:-}" ] || { echo "dry run: nothing touched"; exit 0; }
[ ! -s "$D/crunch.txt" ] || "$H/crunch.sh" "$D/crunch.txt"
for s in usru usru2 pla pla2; do [ -d "$D/$s" ] || continue; rsync -a "$D/$s/" $R:ba-native/in/$s/; (cd "$D/$s" && sha256sum *) | ssh $R "cd ~/ba-native/in/$s && sha256sum -c --quiet -" && echo "$s: files are on the PC as here"; done
$PY -c "import json;[print(e['input']) for e in json.load(open('$H/repaired-sheets.json'))['sheets']]" > $T/list; mkdir $T/in; rsync -a --files-from=$T/list $R:ba-native/in/ $T/in/; $PY "$H/repaired_sheets.py" inputs "$T/in"
ssh $R "bash ~/ba-native/build-sets.sh --config $CONF $*"
