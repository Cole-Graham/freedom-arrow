"""Cheetah 105 own Arsenal sheets get the CM-34 hull sheet's surface finish (Shawn1989 10 Dec 02:5x: "Too plain, no metalic and reflective
effects", "enhance the textures by similar ways for CM-34"). Measured at used texels (staged files, 10 Dec): CM-34 hull sheet m_roc_cm34_static_tex1
mask metal 9 (sd 34), AO 147 (sd 89), smoothness 140 (sd 38), normal spread 46/32; Cheetah V24 tex12 smoothness 2, hull17 tex1 AO 252 / smoothness
188 with spread 4, etc. Per own sheet (tex0, tex1, tex2, tex9, tex12), from the look5 PNGs (work/look5/cheetah105/png):
- metal R and smoothness A: driver = 0.5 x the sheet's own channel (rank) + 0.5 x colour lightness (rank), histogram-matched to the CM-34 sheet;
- AO G: the sheet's baked AO, mean and spread matched to the CM-34 (where flat, cavity AO from colour as roc-quality-1202/texlayers.py);
- normal: when its spread is under the CM-34's, add a detail normal from colour lightness until it reaches it.
Masks and normals are shared by all three schemes (the @Dust / @Mosaic sets are colour only). Writes OUT/<sheet>_mask.png and _n.png."""
import sys,os,json;sys.path.insert(0,'/home/sam/tars/work/ba-dev/replicas/codex/work/roc-20261125/tools');from famread import read_fam
import numpy as np;from PIL import Image
Image.MAX_IMAGE_PIXELS=None
W='/home/sam/tars/work/ba-dev/replicas/codex/work';L=W+'/look5/cheetah105/png/';D=W+'/cheetah105-model-1209/diag2/Default/';O=sys.argv[1];os.makedirs(O,exist_ok=True)
F=read_fam(D+'m_roc_cheetah105_static.fam');by={}
for b,ss in F:
    for s in ss:by.setdefault(s['tex'],[]).append(s)
def ix(t,h,w):
    uv=np.concatenate([np.array(s['uv']).reshape(-1,2) for s in by[t]])%1.0;return ((1-uv[:,1])*(h-1)).astype(int),(uv[:,0]*(w-1)).astype(int)
def ld(p,m='RGBA'):return np.asarray(Image.open(p).convert(m)).astype(np.float64)
ref=ld(D+'m_roc_cm34_static_tex1_mask.png');ry,rx=ix('m_roc_cm34_static_tex1.png',*ref.shape[:2]);rv=ref[ry,rx]
rn=ld(D+'m_roc_cm34_static_tex1_n.png','RGB');rns=rn[ry,rx][:,:2].std(0).mean()
def rank(x,sel):
    s=np.sort(x[sel]);return np.searchsorted(s,x)/max(len(s),1)
def hmatch(drv,sel,refvals):
    q=np.linspace(0,1,257);return np.interp(drv,q,np.percentile(refvals,q*100))
def box(x,r):
    for ax in (0,1):
        c=np.cumsum(np.concatenate([np.take(x,range(-r-1,0),axis=ax,mode='wrap'),x,np.take(x,range(0,r),axis=ax,mode='wrap')],axis=ax),axis=ax)
        n=x.shape[ax];x=(np.take(c,range(2*r+1,2*r+1+n),axis=ax)-np.take(c,range(0,n),axis=ax))/(2*r+1)
    return x
rep={}
for k in ('tex0','tex1','tex2','tex9','tex12'):
    T=f'm_roc_cheetah105_static_{k}';c=ld(L+T+'.png','RGB');h,w=c.shape[:2];y,x=ix(T+'.png',h,w)
    sel=np.zeros((h,w),bool);sel[y,x]=True
    lum=(c/255)@[0.2126,0.7152,0.0722];m=ld(L+T+'_mask.png')
    if m.shape[:2]!=(h,w):m=np.asarray(Image.fromarray(m.astype(np.uint8),'RGBA').resize((w,h),Image.LANCZOS)).astype(np.float64)
    rl=rank(lum,sel);out=np.zeros((h,w,4))
    for ch in (0,3):
        own=m[...,ch];drv=0.5*rank(own,sel)+0.5*rl if own[sel].std()>2 else rl
        out[...,ch]=hmatch(drv,sel,rv[:,ch])
    g=m[...,1]
    if g[sel].std()<5:
        r=max(2,w//256);loc=box(box(lum,r),r);cav=np.clip(lum/np.maximum(loc,1e-3),0.55,1.0);g=255*np.clip(0.45+0.55*(cav-0.55)/0.45,0,1)
    out[...,1]=np.clip((g-g[sel].mean())*rv[:,1].std()/max(g[sel].std(),1)+rv[:,1].mean(),0,255)
    Image.fromarray(np.clip(out,0,255).round().astype(np.uint8),'RGBA').save(f'{O}/{T}_mask.png')
    n0=ld(L+T+'_n.png','RGB')/127.5-1
    if n0.shape[:2]!=(h,w):n0=np.asarray(Image.fromarray(((n0+1)*127.5).astype(np.uint8)).resize((w,h),Image.LANCZOS)).astype(np.float64)/127.5-1
    hgt=box(lum,1);gx=np.roll(hgt,-1,1)-np.roll(hgt,1,1);gy=np.roll(hgt,-1,0)-np.roll(hgt,1,0);sc=0
    nn=n0
    for sc in (0,1,2,3,4,6,8,12):
        nn=n0.copy();nn[...,0]+=-gx*sc;nn[...,1]+=gy*sc;nn/=np.linalg.norm(nn,axis=2,keepdims=True)
        if ((nn*0.5+0.5)*255)[y,x][:,:2].std(0).mean()>=rns*0.9:break
    Image.fromarray(((nn*0.5+0.5)*255).round().astype(np.uint8)).save(f'{O}/{T}_n.png')
    ov=out[y,x];rep[k]={'metal':round(ov[:,0].mean()),'AO':round(ov[:,1].mean()),'smooth':round(ov[:,3].mean()),'normal_sd':round(((nn*0.5+0.5)*255)[y,x][:,:2].std(0).mean()),'detail_scale':sc}
    print(k,rep[k],flush=True)
print('CM-34 ref metal %d AO %d smooth %d normal_sd %d'%(rv[:,0].mean(),rv[:,1].mean(),rv[:,3].mean(),rns))
