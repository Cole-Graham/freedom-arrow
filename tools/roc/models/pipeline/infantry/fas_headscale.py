"""Marine head + cap size (Shawn 28 Nov 15:4x, in game: "The head and cap of marine models look a bit big. Make them 90% smaller" = 90 %
of their size). Works on rigged bind-pose .fas bodies: every vertex moves toward the Head joint (bind position of the 40-bone soldier's
Head bone, from the vanilla bind poses) by its weight on Head: v' = H + (v - H) * (1 - (1 - S) * w_head). Vertices fully on the head
(face, cap, helmet) scale by S; the neck blend scales part-way, so nothing tears. Originals go to lod/pre-head/ once and every run starts
from them. usage: python fas_headscale.py LODDIR S STEM [STEM ...]   (STEM = roc_marine_0 ...)"""
import io,os,sys,struct,shutil
import numpy as np
L,S=sys.argv[1],float(sys.argv[2]);BK=L+'/pre-head';os.makedirs(BK,exist_ok=True)
Z=np.load('/home/sam/tars/work/ba-dev/replicas/codex/work/vanilla-export-20261123/out/US_MTV/mesh/lod_0_67036.npz')
import json
N=json.load(open('/home/sam/tars/work/ba-dev/replicas/codex/work/vanilla-export-20261123/out/US_MTV/scene.json'))['nodes']
lod=[x for x in N if x['name']=='lod_0'][0];names=[N[i]['name'] for i in lod['bones']]
H=np.linalg.inv(Z['bp'][names.index('Head')])[:3,3]
for stem in sys.argv[3:]:
    f=f'{L}/{stem}.fas'
    if not os.path.exists(f'{BK}/{stem}.fas'):shutil.copy(f,f'{BK}/{stem}.fas')
    d=open(f'{BK}/{stem}.fas','rb').read();b=io.BytesIO(d);assert b.read(4)==b'FAS1'
    n=lambda:struct.unpack('<i',b.read(4))[0];s=lambda:b.read(n()).decode()
    bones=[s() for _ in range(n())];hb=bones.index('Head');out=bytearray(d);moved=0
    for _ in range(n()):
        s();nv=n();off=b.tell();P=np.frombuffer(b.read(nv*64),np.float32).reshape(-1,16).copy();ni=n();b.read(ni*4)
        w=np.where(P.view(np.int32)[:,8:12]==hb,P[:,12:16],0).sum(1)
        k=(1-(1-S)*w)[:,None];P[:,:3]=H+(P[:,:3]-H)*k;moved+=(w>0.01).sum()
        out[off:off+nv*64]=P.tobytes()
    open(f,'wb').write(bytes(out));print(stem,'head joint',H.round(3),'vertices on the head',moved)
