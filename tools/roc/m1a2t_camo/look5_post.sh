#!/usr/bin/env bash
# ROC M1A2T 5-step look, after the Vengeance bake (run_pc.sh m1a2t): pull out/mraw/nrm, then the same steps as look5/post.sh:
# mkmask.py (AO in G, worn edges bare metal), lighten.py (at most 8% darker, lighter AO), blendn.py (flat base + bevel normal).
# Colour gets the vanilla atlas alpha back. Results -> dev3-wt mod/source/UserData/FreedomArrow: X.png, X_mask.png, X_n.png (FAModels names).
set -e; H=/home/sam/tars/work/ba-dev/replicas/codex/work; D=$H/m1a2t-camo-1129/look5/m1a2t; V=$H/vanilla-look-1127; P=$H/pla-0.9/armory-opt/.venv/bin/python
U=${UDIR:-$H/dev3-wt/mod/source/UserData/FreedomArrow}
cd $D; rsync -a sam@192.168.1.193:ba-scratch/look5/m1a2t/out sam@192.168.1.193:ba-scratch/look5/m1a2t/mraw sam@192.168.1.193:ba-scratch/look5/m1a2t/nrm ./
rm -rf mask out_dark mask_dark nrm2; $P -I $V/mkmask.py $D/mraw $D/in $D/mask > mask.log
$P $H/look5/lighten.py $D > lighten.log
$P -I $V/blendn.py $D/in $D/nrm $D/nrm2 > blendn.log
$P - <<PY
from PIL import Image
for t in ('FA_ROC_M1A2T_ALBEDO','FA_ROC_M1A2T_FAR_ALBEDO'):
    c=Image.open('$D/out/'+t+'.png').convert('RGB');a=Image.open('$H/m1a2t-camo-1129/out/roc/'+t+'.png').split()[3]
    a=a.resize(c.size,Image.BILINEAR) if a.size!=c.size else a;c.putalpha(a)   # LOD0 colour is x2 (4096, Real-ESRGAN fused) since 30 Nov;c.save('$U/'+t+'.png')
    Image.open('$D/mask/'+t+'_mask.png').convert('RGBA').save('$U/'+t+'_mask.png');Image.open('$D/nrm2/'+t+'_n.png').convert('RGB').save('$U/'+t+'_n.png')
    print('staged',t)
PY
