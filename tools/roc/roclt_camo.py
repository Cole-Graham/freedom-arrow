"""ROCLT turret + ERA camo (Shawn1989 11 Dec 2026 02:4x #roc: "Make the woodland camo more realistic, could refer to M1A2T's color scheme";
notes on his render: "Too large paint ... more small pieces", "Need more camo on the turret", "Need camo on ERA as well").
Same method and colours as the ROC M1A2T (tools/roc/m1a2t_camo/bake.py, spec.json): green base with brown and slate blobs from 3D fbm noise,
so patches run across UV seams; each repainted texel keeps its vanilla shading relative to the vanilla paint colour. Smaller pieces and
more cover than the M1A2T: SIZE 0.8 m (M1A2T 1.4), cover 0.50 / 0.40 (0.28 / 0.28).
Inputs: the vanilla US_M1A1HC extract (work/vanilla-export-20261123/extract.py US_M1A1HC; not in git): turret mesh turret_55942 (Unity metres)
and its atlas US_Abrams_1M_BaseMap. Outputs ($ROCLT_WORK/camo): FA_ROC_ROCLT_TURRET_ALBEDO.png (the 1M atlas, turret texels repainted) and
FA_ROC_ROCLT_ERA_ALBEDO.png (a 4 x 4 m swatch of the same noise at hull height, for the planar-mapped ERA tiles).
Run with work/rigging-prep/.venv/bin/python -I (numpy, PIL)."""
import os,sys,json,importlib.util,numpy as np
from PIL import Image
H=os.path.dirname(os.path.abspath(__file__));WK=os.environ.get('ROCLT_WORK','/home/sam/tars/work/ba-dev/replicas/codex/work/roclt-1211')
D=os.environ.get('M1A1HC_EXTRACT','/home/sam/tars/work/ba-dev/replicas/codex/work/vanilla-export-20261123/out/US_M1A1HC/');O=WK+'/camo';os.makedirs(O,exist_ok=True)
spec=json.load(open(H+'/m1a2t_camo/spec.json'))
# Colours: the M41D hull's own paint (Shawn1989 11 Dec 03:1x #roc: "Check if all the textures of turret and hull are consistent? ... same
# reflection, brightness"): medians of the M41D_hull1 albedo camo patches (green 99,113,90; brown 86,72,63; slate 58,55,57). The M1A2T spec
# colours (68,80,60 / 82,66,52 / 52,52,55) were toned for the vanilla Abrams shader and rendered about 25% darker than the hull here.
# Metal 0.475 / roughness 0.51 (the hull's flat values) go on the material, not in this albedo.
COL=np.array([[99,113,90],[86,72,63],[58,55,57]],float);SIZE=0.8;COVER=[0.50,0.40]   # brown ~30%, slate ~40%, green ~30% of the paint: the hull side measures 5% green in render (11 Dec)
RAD=22
# reuse the M1A2T bake's noise and UV rasteriser without running its jobs
src=open(H+'/m1a2t_camo/bake.py').read();src=src[:src.index('lum=lambda')]
ns={'__file__':H+'/m1a2t_camo/bake.py'};exec(compile(src.replace("D=WK+'/out/US_M1A2SEP2/'","D=%r"%D),'m1a2t_bake',"exec"),ns)
fbm,uvpos=ns['fbm'],ns['uvpos'];lum=lambda c:c[...,0]*0.3+c[...,1]*0.59+c[...,2]*0.11
mn,mx=np.array([-2.0,1.6,-3.4]),np.array([2.0,4.6,6.4])
smp=np.random.default_rng(4).uniform(mn,mx,(150000,3))/SIZE
TH=[np.quantile(fbm(smp+40*k,k*3),1-c) for k,c in enumerate(COVER)]
def paint(P):
    flat=(P/SIZE).reshape(-1,3);col=np.empty((len(flat),3));col[:]=COL[0]
    for k in range(len(COVER)):col[fbm(flat+40*k,k*3)>TH[k]]=COL[k+1]
    return col
img=Image.open(D+'tex/US_Abrams_1M_BaseMap_64463.png').convert('RGBA');N=img.size[0];a=np.asarray(img);c=a[...,:3].astype(float)
cache=O+'/pos_turret.npy';P=np.load(cache) if os.path.exists(cache) else uvpos(N,[('turret_55942','f0')]);np.save(cache,P);used=~np.isnan(P[...,0])
# vanilla paint colours of the turret texels: k-means, keep clusters over 6% of the texels
x=c[used][np.random.default_rng(1).choice(used.sum(),40000)];k=x[np.linspace(0,len(x)-1,6).astype(int)]
for _ in range(25):
    l=((x[:,None]-k[None])**2).sum(-1).argmin(1);k=np.array([x[l==j].mean(0) if (l==j).any() else k[j] for j in range(len(k))])
share=np.bincount(l,minlength=len(k))/len(l);OLD=k[share>0.06];REF=k[share.argmax()]
d=np.linalg.norm(c[...,None,:]-OLD[None,None],axis=-1);mask=(d.min(-1)<RAD)&used
shade=np.clip(lum(c)/lum(REF),0.5,1.2)
col=np.zeros_like(c);col[used]=paint(np.nan_to_num(P[used][:,:3]))
new=np.where(mask[...,None],np.clip(col*shade[...,None],0,255),c)
Image.fromarray(np.dstack([new.round().astype(np.uint8),a[...,3]]),'RGBA').save(O+'/FA_ROC_ROCLT_TURRET_ALBEDO.png')
print('turret atlas',N,'paint clusters',OLD.round().tolist(),'shares',share.round(2).tolist(),'turret texels %.0f%%, repainted %.0f%% of them'%(100*used.mean(),100*mask.sum()/used.sum()))
# ERA swatch: 4 x 4 m, 1024 px, Unity (x, z) plane at hull height y 1.5 (blobs continue the same noise field)
S=1024;u=(np.arange(S)+0.5)/S*4-2;X,Z=np.meshgrid(u,u);Pe=np.stack([X.ravel(),np.full(X.size,1.5),Z.ravel()],1)
era=paint(Pe).reshape(S,S,3)*np.clip(1+0.06*np.random.default_rng(2).standard_normal((S,S,1)),0.85,1.15)
Image.fromarray(np.clip(era,0,255).round().astype(np.uint8),'RGB').save(O+'/FA_ROC_ROCLT_ERA_ALBEDO.png')
print('era swatch',S,'4 m')
# Hull: the M41D's own albedo without the two white stencils on the hull sides (Shawn1989 11 Dec 03:3x #roc: "Remove these Chinese
# characters from both sides"). Each stencil row (texture rows 1031-1052 x 467-761, 2007-2028 x 452-778) is filled by blending, per column,
# the paint 4 px above and below, so the camo edges that cross it carry on. Only the ROCLT copy changes; the M41D keeps its stencils.
HULL='/home/sam/tars/work/ba-dev/replicas/codex/work/roc-20261125/x/M41D/贴图_x/tex/M41D_hull1_Base_color.png'
h=np.asarray(Image.open(HULL).convert('RGB'),float).copy()
for y0,y1,x0,x1 in ((1031,1052,467,761),(2007,2028,452,778)):
    y0-=3;y1+=3;x0-=3;x1+=3;top=h[y0-4:y0,x0:x1+1].mean(0);bot=h[y1+1:y1+5,x0:x1+1].mean(0)
    for i,y in enumerate(range(y0,y1+1)):
        f=(i+0.5)/(y1-y0+1);h[y,x0:x1+1]=top*(1-f)+bot*f
Image.fromarray(np.clip(h,0,255).round().astype(np.uint8),'RGB').save(O+'/FA_ROC_ROCLT_HULL_ALBEDO.png')
print('hull albedo: 2 side stencils removed')
