#!/bin/sh
# sheet.sh KEY ALBEDO VIEWS RES -> renders/new_KEY_*.png + renders/sheet_KEY.png
B=/nix/store/faknn1kn5qdqdya32qz0llxpqv6732aa-blender-5.2.3/bin/blender
SAMPLES=${SAMPLES:-12} THREADS=6 timeout 900 $B -b -P scripts/brender.py -- meshes/$1.npz $2 renders/new_$1 $3 ${4:-1400} 2>&1 | grep -E 'Error|Traceback'
scripts/py - "$1" "$3" <<'PY'
import sys
from PIL import Image
k,vs=sys.argv[1],sys.argv[2].split(',')
a=[Image.open(f'renders/new_{k}_{v}.png').convert('RGB') for v in vs]
W=max(i.width for i in a);H=sum(i.height for i in a);o=Image.new('RGB',(W,H),(158,168,178));y=0
for i in a:o.paste(i,((W-i.width)//2,y));y+=i.height
o.save(f'renders/sheet_{k}.png');print(o.size)
PY
