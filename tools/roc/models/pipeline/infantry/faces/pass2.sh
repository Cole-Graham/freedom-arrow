#!/usr/bin/env bash
# per body: export Shawn's heads at the body's own head triangle budget (old head + spare under 28k/7k/3k), then build the 6 face bodies
B=/nix/store/faknn1kn5qdqdya32qz0llxpqv6732aa-blender-5.2.3/bin/blender; P=/home/sam/tars/work/ba-dev/replicas/codex/work/pla-0.9/armory-opt/.venv/bin/python; INF=../roc-20261125/inf
for k in "$@"; do
  T=$(python3 -c "
import json;d=json.load(open('pass1/faces-report-$k.json'))['face1'];B=(28000,7000,3000)
print(' '.join(str(min(11580,d[f'L{i}']['removed_head_tris']+max(0,B[i]-d[f'L{i}']['old_total']))) for i in range(3)))")
  mkdir -p heads_$k; $B -b "dl/ROC Faces.blend" -P tools/export_heads.py -- heads_$k $T 2>&1 | grep -c ^HEAD | sed "s/^/$k heads exported ($T): /"
  $P tools/build_faces2.py $k $INF heads_$k "dl/Face Gen" out2 2>&1 | grep -E '^\S+ [1-6] |Error|Trace|line ' | cut -c1-300
done
echo PASS2DONE
