#!/usr/bin/env bash
# V24 hull sheet (tex12): its full-sheet layout makes the CPU bake ~30 min per 2048 job, so bake the 5-step effect once at 1024 from the
# Default colour (and the mask at 1024), then apply_ratio.py carries the effect (baked / source, upscaled) to the 2048 Default / Dust / Mosaic sheets.
cd "$(dirname "$0")"; B=/nix/store/faknn1kn5qdqdya32qz0llxpqv6732aa-blender-5.2.3/bin/blender; PY=/home/sam/tars/work/ba-dev/replicas/codex/work/pla-division/.venv/bin/python
mkdir -p half; T=m_roc_cheetah105_static_tex12
$PY -c "
from PIL import Image
for s in ('','_mask'):Image.open(f'in/$T{s}.png').resize((1024,1024),Image.LANCZOS).save(f'half/$T{s}.png')"
cp in/m_roc_cheetah105_static.fam half/
echo "$(date +%T) start" >> progress.txt
EDGE=0.9 BEVEL=0.02 AO_MIN=0.6 AO_DIST=0.08 nice -n 15 timeout 3600 $B -b -t 6 -P tools/vanilla_look.py -- $PWD/half/m_roc_cheetah105_static.fam $T.png $PWD/half/$T.png $PWD/half/${T}_look.png 0 > logs/half_look.log 2>&1; echo "$(date +%T) half look $(grep -o 'DONE.*' logs/half_look.log|head -1)" >> progress.txt
EDGE=1.0 BEVEL=0.02 nice -n 15 timeout 3600 $B -b -t 6 -P tools/vanilla_mask.py -- $PWD/half/m_roc_cheetah105_static.fam $T.png $PWD/half/$T.png $PWD/half/${T}_mraw.png 0 > logs/half_mask.log 2>&1; echo "$(date +%T) half mask $(grep -o 'DONE.*' logs/half_mask.log|head -1)" >> progress.txt
nice -n 15 timeout 3600 $B -b -t 6 -P tools/normal_bake.py -- $PWD/in/m_roc_cheetah105_static.fam $T.png $PWD/in/$T.png $PWD/nrm/${T}_n.png > logs/nrm_$T.log 2>&1; echo "$(date +%T) nrm $(grep -o 'NBDONE\|Error.*' logs/nrm_$T.log|head -1)" >> progress.txt
echo TEX12DONE >> progress.txt
