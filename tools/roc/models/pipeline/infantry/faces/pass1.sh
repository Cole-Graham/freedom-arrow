#!/usr/bin/env bash
# head tiles + head triangle counts per body (first pass with the infantry-budget heads)
P=/home/sam/tars/work/ba-dev/replicas/codex/work/pla-0.9/armory-opt/.venv/bin/python; INF=../roc-20261125/inf; mkdir -p pass1
for k in "$@"; do $P tools/build_faces2.py $k $INF heads "dl/Face Gen" pass1 2>&1 | grep -E 'tile|old head|Error|Trace|line ' | cut -c1-300
python3 -c "
import json;d=json.load(open('pass1/faces-report-$k.json'))['face1'];print('$k removed',[d[f'L{i}']['removed_head_tris'] for i in range(3)])"; done
echo PASS1DONE
