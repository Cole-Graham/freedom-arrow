"""Copy a staged .fam (+ .mat.json) and decode every texture it uses (with _n/_mask and @Scheme sets) from the ROC stage to PNG, so
render_fam_alpha.py shows exactly what FAModels loads. usage: stage_unpack.py FAMNAME OUTDIR [SCHEME]"""
import sys,os,struct,glob,shutil,texture2ddecoder
sys.path.insert(0,'/home/sam/tars/work/ba-dev/replicas/codex/work/roc-20261125/tools');from famread import read_fam
from PIL import Image
S='/home/sam/tars/work/ba-dev/replicas/codex/work/roc-20261125/stage/UserData/FAModels/';f,o=sys.argv[1:3];sc=sys.argv[3] if len(sys.argv)>3 else ''
os.makedirs(o,exist_ok=True);shutil.copy(S+f,o);mj=S+f[:-4]+'.mat.json'
if os.path.exists(mj):shutil.copy(mj,o)
def dec(p,out):
    b=open(p,'rb').read();w,h,fmt=struct.unpack('<3i',b[4:16]);d0=b[28:28+((w+3)//4)*((h+3)//4)*16]
    px=texture2ddecoder.decode_bc7(d0,w,h) if fmt==25 else texture2ddecoder.decode_bc5(d0,w,h)
    Image.frombytes('RGBA',(w,h),px,'raw','BGRA').transpose(Image.FLIP_TOP_BOTTOM).save(out)
for t in sorted({x['tex'][:-4] for b,ss in read_fam(S+f) for x in ss if x['tex']}):
    for suf in ('','_n','_mask'):
        src=S+t+suf+'.fat'
        if suf=='' and sc and os.path.exists(S+t+'@'+sc+'.fat'):src=S+t+'@'+sc+'.fat'
        if os.path.exists(src):dec(src,f'{o}/{t}{suf}.png')
        elif suf=='':print('missing',t)
print('done',o)
