"""Shawn1989 11 Dec 08:39 (#roc, in-game screenshot): "CM-11 Brave Tiger: Era texture still not match the main body, especially the reflection value."
Measured at used texels, staged hull sheet (m_roc_cm11_static_tex1) vs the 10 Dec ERA sheet (fix_pbr.py): the means match (smoothness 140 / 128),
but the hull's smoothness is an even grunge level that ignores the paint (correlation with colour lightness -0.19), while the ERA's follows the
paint (0.88): black camo patches are matte, light panels glossy. The ERA bake AO also left about 15% of used texels as flat grey bricks (~110;
hull AO is smooth, median 230), which cuts their reflections. This keeps colour, metal and normal, and rebuilds:
- A smoothness: the hull's own smoothness grunge (a clean 384 px patch of the hull sheet, mirror-tiled), quantile-matched to the hull's
  smoothness at its used texels; no paint input.
- G AO: baked ERA AO, 9 px median (removes the bake speckle), lifted to at least 200, so no brick goes flat grey.
usage: fix_shine.py ERA_MASK.png HULL_MASK.png OUT_MASK.png"""
import sys;sys.path.insert(0,'/home/sam/tars/work/ba-dev/replicas/codex/work/roc-20261125/tools');from famread import read_fam
import numpy as np;from PIL import Image,ImageFilter
Image.MAX_IMAGE_PIXELS=None
em,hm,out=sys.argv[1:4]
S='/home/sam/tars/work/ba-dev/replicas/codex/work/roc-20261125/stage/UserData/FAModels/'
F=[s for b,ss in read_fam(S+'m_roc_cm11era_static.fam') for s in ss]
def used(tex,h,w):
    uv=[];rng=np.random.default_rng(0)
    for s in F:
        if s['tex']!=tex:continue
        U=np.array(s['uv']).reshape(-1,2);I=np.array(s['idx']).reshape(-1,3);bc=rng.dirichlet([1,1,1],size=(len(I),6));uv.append(np.einsum('tpk,tkc->tpc',bc,U[I]).reshape(-1,2)%1)
    uv=np.concatenate(uv);return ((1-uv[:,1])*(h-1)).astype(int),(uv[:,0]*(w-1)).astype(int)
E_=np.asarray(Image.open(em).convert('RGBA')).astype(float);N=E_.shape[0]
H=np.asarray(Image.open(hm).convert('RGBA')).astype(float)
hy,hx=used('m_roc_cm11_static_tex1.png',*H.shape[:2]);ey,ex=used('m_roc_cm11era_static_tex0.png',N,N)
hs=H[hy,hx,3]
p=H[1040:1424,1040:1424,3];t=np.concatenate([p,p[:,::-1]],1);t=np.concatenate([t,t[::-1]],0);g=np.tile(t,(N//t.shape[0]+1,N//t.shape[1]+1))[:N,:N]
q=np.linspace(0,100,257);sq=np.percentile(g[ey,ex],q);sq=np.maximum.accumulate(sq+np.arange(len(sq))*1e-6);sm=np.interp(g,sq,np.percentile(hs,q))
ao=np.asarray(Image.fromarray(E_[...,1].astype(np.uint8)).filter(ImageFilter.MedianFilter(9))).astype(float);ao=np.maximum(ao,200)
o=E_.copy();o[...,3]=sm;o[...,1]=ao   # metal kept: a darker-paint metal driver (as the hull) made the ERA's near-black camo a black mirror (render, 11 Dec)
Image.fromarray(np.clip(o,0,255).round().astype(np.uint8),'RGBA').save(out)
ev=o[ey,ex];c=np.asarray(Image.open(em.replace('_mask','')).convert('L')).astype(float)[ey,ex] if False else None
for n,v in (('hull',H[hy,hx]),('ERA before',E_[ey,ex]),('ERA after',ev)):
    print(n,'smooth mean %.0f p10/p50/p90 %s'%(v[:,3].mean(),np.percentile(v[:,3],[10,50,90]).round()),'AO mean %.0f p10 %.0f'%(v[:,1].mean(),np.percentile(v[:,1],10)),'metal mean %.0f'%v[:,0].mean())
