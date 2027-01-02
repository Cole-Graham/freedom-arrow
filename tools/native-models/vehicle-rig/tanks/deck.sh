#!/usr/bin/env bash
# deck.sh TANK [from STEP] : every deck-side step of way A in order; stops at the first error. Steps: png parts label levels wheels belt build wreck look
cd "$(dirname "$(readlink -f "$0")")"; k=$1; from=${2:-png}; B=/nix/store/faknn1kn5qdqdya32qz0llxpqv6732aa-blender-5.2.3/bin/blender; PY=../../rigging-prep/.venv/bin/python; CV=../../puma-mells/cvpy; on=0; export PYTHONDONTWRITEBYTECODE=1; mkdir -p $k
has(){ python3 -c "import json,sys;sys.exit(0 if '$1' in json.load(open('tanks/$k.json')) else 1)"; }
run(){ n=$1; shift; [ $n = $from ] && on=1; [ $on = 1 ] || return 0; "$@" > $k/$n.log 2>&1; e=$?; grep -E "^(PART|LAB|LEV|BELT|REP|WRK) .*(DONE|NOT|triangles|DONE)|^(LAB|BELT)|Error|error:" $k/$n.log | cut -c1-230; if [ $e != 0 ] || grep -q "Traceback\|Error:" $k/$n.log; then echo "STOP at $n, see $k/$n.log"; exit 1; fi; echo "OK $n"; }
run png nice $PY fat2png.py $k; run parts $CV parts.py $k; run label nice $B -b --python label.py -- $k; has levels && run levels nice $B -b --python levels.py -- $k; has wheels_l2 && run wheels $CV wheels.py $k; has links && run belt nice $B -b --python belt.py -- $k
for a in battle armory; do run build_$a nice $B -b --python build.py -- $k $a; [ $from = build ] && [ $on = 0 ] && { on=1; run build_$a nice $B -b --python build.py -- $k $a; }; done
run wreck nice $B -b $k/battle.blend --python wreck.py -- $k; run look nice $B -b $k/battle.blend --python look.py -- $k
$CV -c "
import cv2,numpy as np
cv2.imwrite('$k/look.png',np.hstack([cv2.imread(f'$k/look_{n}.png') for n in(1,2,3)]))"; echo "DECK DONE $k"
