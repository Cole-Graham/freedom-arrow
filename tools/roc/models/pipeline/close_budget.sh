#!/usr/bin/env bash
# Shawn 28 Nov 19:5x ("close-range battle-model cuts on 7 models if this had been done to other units"): the close battle model
# (m_roc_<slug>_lo_static.fam) to the vanilla median LOD0 of its role, the 0.9.8 battle pass rule (work/battle-vanilla-1127). Old file kept in
# veh/x/<slug>/lod_pre_1128/. usage: close_budget.sh SLUG ROLE_MEDIAN
R=/home/sam/tars/work/ba-dev/replicas/codex/work/roc-20261125; cd $R/veh; W=/home/sam/tars/work/ba-dev/replicas/codex/work
BL=/nix/store/faknn1kn5qdqdya32qz0llxpqv6732aa-blender-5.2.3/bin/blender; PY=$W/pla-division/.venv/bin/python
LOD=$W/pla-hotfix39-worktree/tools/pla-specs/battle-lod/lod2.py; s=$1; MED=$2; f=models/m_roc_${s}_lo_static.fam
tris(){ $PY -c "
import sys;sys.path.insert(0,'$W/pla-0.8/purchased-20261113');from famread import read_fam
print(sum(len(x['idx'])//3 for b,ss in read_fam('$1') for x in ss))"; }
cur=$(tris $f); [ $cur -le $((MED*105/100)) ] && { echo "$s close $cur ok ($MED)"; exit 0; }
mkdir -p x/$s/lod_pre_1128; cp -n $f x/$s/lod_pre_1128/m_roc_${s}_lo_static.fam; cp -n models/m_roc_${s}_lo_static.mat.json x/$s/lod_pre_1128/ 2>/dev/null
CULL=0.004 KEEP=12 timeout 900 nice -n 10 $BL -b -P $LOD -- x/$s/lod_pre_1128/m_roc_${s}_lo_static.fam $f $MED > x/$s/close1128.log 2>&1
new=$(tris $f); if [ $new -ge $cur ]; then cp x/$s/lod_pre_1128/m_roc_${s}_lo_static.fam $f; new="$cur (kept: lod2 stalled)"; fi
echo "$s close $cur -> $new (median $MED)"
