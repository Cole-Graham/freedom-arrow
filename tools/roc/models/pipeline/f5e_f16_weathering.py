"""F-5E with the vanilla F-16's weathering (Osama 3 Dec 20:4x, #roc: "take the material textures from the vanilla F-16 and put it on the
F-5E tiger"; 20:51 "A"). The planes' UV layouts differ, so the F-16 sheets cannot go on directly. Option A: keep the F-5E camo and multiply in
the F-16's grime layer (F16_1 base map, wing/fuselage area 500-1500 px, 5 px blur removes the F-16 panel lines, divided by a 40 px blur, clamp
0.55-1.25, tiled, ^0.8). Option 'grey' (B, not chosen) also maps the camo colours to the F-16 greys.
usage (in a folder with m_roc_f5f_static_tex0.png): python f5e_f16_weathering.py grime OUT.png; the battle sheet = OUT resized to 1024."""
import numpy as np,sys
from PIL import Image,ImageFilter
Image.MAX_IMAGE_PIXELS=None
F16='/home/sam/tars/work/ba-dev/replicas/codex/work/vanilla-export-20261123/BA-vanilla-export-F-16C-20261125/textures/F16_1_BaseMap_72647.png'
def km(X,k,it=15,seed=0):
    r=np.random.default_rng(seed);C=X[r.choice(len(X),k,replace=False)]
    for _ in range(it):
        l=((X[:,None]-C[None])**2).sum(2).argmin(1);C=np.array([X[l==j].mean(0) if (l==j).any() else C[j] for j in range(k)])
    return C
f=np.asarray(Image.open(F16).convert('RGB')).astype(np.float32)/255
# F-16 grime layer: luminance / heavily blurred luminance (mean 1), taken from the big wing/fuselage area
crop=f[500:1500,500:1500];L=np.asarray(Image.fromarray(((crop@[0.2126,0.7152,0.0722])*255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(5))).astype(np.float32)/255
Lb=np.asarray(Image.fromarray((L*255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(40))).astype(np.float32)/255
grime=np.clip(L/np.maximum(Lb,1e-3),0.55,1.25)
g16=km(crop.reshape(-1,3)[::50],3);g16=g16[np.argsort(g16.sum(1))];print('F-16 greys',(g16*255).round())
src=np.asarray(Image.open('m_roc_f5f_static_tex0.png').convert('RGB')).astype(np.float32)/255;H,W,_=src.shape
X=src[::16,::16].reshape(-1,3);C=km(X,6);print('F-5E clusters',(C*255).round())
def tile(g,H,W):
    t=np.tile(g,(H//g.shape[0]+1,W//g.shape[1]+1));return t[:H,:W]
G=tile(grime,H,W)
mode=sys.argv[1]
out=src.copy()
if mode=='grey':
    # camo colours -> F-16 greys by luminance rank; markings (far from every camo cluster) kept
    cam=[c for c in C if 0.15<c.mean()<0.75 and (c.max()-c.min())<0.35]   # camo + light grey underside
    cam=sorted(cam,key=lambda c:c@[0.2126,0.7152,0.0722]);print('camo',(np.array(cam)*255).round())
    tgt=[g16[min(i*len(g16)//len(cam),len(g16)-1)] for i in range(len(cam))]
    d=np.stack([((src-c)**2).sum(2) for c in cam],0);near=d.argmin(0);dist=d.min(0)
    for i,(c,t) in enumerate(zip(cam,tgt)):
        m=(near==i)&(dist<0.03)
        Ls=src[m]@[0.2126,0.7152,0.0722];Lc=c@[0.2126,0.7152,0.0722]
        out[m]=np.clip(t[None]*(Ls/Lc)[:,None],0,1)
out=np.clip(out*G[...,None]**0.8,0,1)
Image.fromarray((out*255).round().astype(np.uint8)).save(sys.argv[2])
