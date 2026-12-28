"""prep.py FAM OUTDIR: copy a staged .fam + .mat.json and decode every sheet it uses (colour, _n, _mask) to PNG for rf.py.
BC5 normals get their z rebuilt (the .fat stores x,y only)."""
import sys,os,struct,shutil,numpy as np,texture2ddecoder
from PIL import Image
sys.path.insert(0,'/home/sam/tars/work/ba-dev/replicas/codex/work/cheetah105-model-1209/tools3');sys.path.insert(0,'/home/sam/tars/work/ba-dev/replicas/codex/work/cheetah105-model-1209/tools');from famread import read_fam
fam,out=sys.argv[1],sys.argv[2];d=os.path.dirname(fam);os.makedirs(out,exist_ok=True)
shutil.copy(fam,out);mj=fam[:-4]+'.mat.json'
if os.path.exists(mj):shutil.copy(mj,out)
def dec(p,q):
    b=open(p,'rb').read();w,h,fmt=struct.unpack('<3i',b[4:16]);body=b[28:]
    if fmt in (28,29):
        raw=texture2ddecoder.unpack_unity_crunch(body);px=(texture2ddecoder.decode_bc1 if fmt==28 else texture2ddecoder.decode_bc3)(raw,w,h)
    else:
        d0=body[:((w+3)//4)*((h+3)//4)*16];px=texture2ddecoder.decode_bc7(d0,w,h) if fmt==25 else texture2ddecoder.decode_bc5(d0,w,h)
    im=Image.frombytes('RGBA',(w,h),px,'raw','BGRA').transpose(Image.FLIP_TOP_BOTTOM)
    if fmt==27 or (fmt==29 and p.endswith('_n.fat')):
        a=np.asarray(im).astype(np.float32)/255;X=a[...,0] if fmt==27 else a[...,3]*a[...,0];Y=a[...,1]
        x,y=X*2-1,Y*2-1;z=np.sqrt(np.clip(1-x*x-y*y,0,1))
        im=Image.fromarray((np.dstack([X,Y,z*0.5+0.5,np.ones_like(z)])*255).round().astype(np.uint8),'RGBA')
    im.save(q);return w,h,fmt
for t in sorted({s['tex'] for b,ss in read_fam(fam) for s in ss if s['tex']}):
    for suf in ('','_n','_mask'):
        p=os.path.join(d,t[:-4]+suf+'.fat')
        if os.path.exists(p):print(t[:-4]+suf,dec(p,os.path.join(out,t[:-4]+suf+'.png')))
        elif not suf:print('MISSING',p)
