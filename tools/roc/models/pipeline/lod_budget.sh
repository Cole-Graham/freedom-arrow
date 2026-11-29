#!/usr/bin/env bash
# ROC audit 28 Nov: middle/far battle LODs to the 0.9.8 battle pass rule (work/battle-vanilla-1127): l1 = 0.55 x, l2 = 0.25 x of min(close battle
# model, vanilla role median LOD0). Only models above target +5 %; old files kept in veh/x/<slug>/lod_pre_1128/. usage: lod_budget.sh SLUG CLOSE_MEDIAN
R=/home/sam/tars/work/ba-dev/replicas/codex/work/roc-20261125; cd $R/veh; W=/home/sam/tars/work/ba-dev/replicas/codex/work
BL=/nix/store/faknn1kn5qdqdya32qz0llxpqv6732aa-blender-5.2.3/bin/blender; PY=$W/pla-division/.venv/bin/python
LOD=$W/pla-hotfix39-worktree/tools/pla-specs/battle-lod/lod2.py; s=$1; MED=$2
tris(){ $PY -c "
import sys;sys.path.insert(0,'$W/pla-0.8/purchased-20261113');from famread import read_fam
print(sum(len(x['idx'])//3 for b,ss in read_fam('$1') for x in ss))"; }
n=$(tris models/m_roc_${s}_lo_static.fam); base=$(( n < MED ? n : MED )); mkdir -p x/$s/lod_pre_1128
for lv in "l1 55" "l2 25"; do set -- $lv; f=models/m_roc_${s}_lo_static_$1.fam; cur=$(tris $f); tgt=$((base*$2/100))
  if [ $cur -le $((tgt*105/100)) ]; then echo "$s $1 $cur ok (target $tgt)"; continue; fi
  cp -n $f models/m_roc_${s}_lo_static_$1.mat.json x/$s/lod_pre_1128/ 2>/dev/null
  CULL=0.004 KEEP=12 timeout 900 nice -n 10 $BL -b -P $LOD -- models/m_roc_${s}_lo_static.fam $f $tgt > x/$s/lod1128_$1.log 2>&1
  new=$(tris $f); if [ $new -ge $cur ]; then cp x/$s/lod_pre_1128/$(basename $f) $f; cp x/$s/lod_pre_1128/m_roc_${s}_lo_static_$1.mat.json models/ 2>/dev/null; new="$cur (kept: lod2 stalled)"; fi
  echo "$s $1 $cur -> $new (target $tgt)"; done
