"""ROC M1A2T camo (Osama 29 Nov 2026: "try to recreate the M41D style camo and tetures onto the M1A2T Abrams").
Repaints the vanilla US_M1A2SEP2 albedo atlases with an M41D-style woodland (green base, brown + slate blobs) laid out in 3D, so patches run
across UV seams. Texel positions come from the extracted meshes (extract.py), rasterised in UV space. Each texel keeps its vanilla shading
relative to the vanilla LOD0 paint colour (panel lines, dirt, AO); texels far from the paint colour (rubber, optics, lights) stay.
Noise = camo3d.py woodland (tools/roc/models/pipeline), same seeds, so LOD0 and LOD1/2 atlases get the same pattern.
Run with work/rigging-prep/.venv/bin/python -I (numpy, PIL). Order: work/vanilla-export-20261123/extract.py US_M1A2SEP2 (copy it into M1A2T_WORK, it writes beside itself), bake.py, uvfit.py, bake.py.
usage: python bake.py  -> $M1A2T_WORK/out/roc/FA_ROC_M1A2T_ALBEDO.png (LOD0 atlas), FA_ROC_M1A2T_FAR_ALBEDO.png (LOD1/2 atlas)"""
import os,json,numpy as np
from PIL import Image
H=os.path.dirname(os.path.abspath(__file__));WK=os.environ.get('M1A2T_WORK','/home/sam/tars/work/ba-dev/replicas/codex/work/m1a2t-camo-1129');D=WK+'/out/US_M1A2SEP2/';O=WK+'/out/roc'   # extract.py output; not in git;os.makedirs(O,exist_ok=True)
SPEC=json.load(open(H+'/spec.json'))
# (atlas, [(mesh, submesh)])
JOBS={'FA_ROC_M1A2T_ALBEDO':('US_Abrams_4.1_BaseMap_1401.png',[('Chassis_88763','f0'),('turret_1275','f0'),('BaseArmor_6939','f1')]),
      'FA_ROC_M1A2T_FAR_ALBEDO':('Abrams_near_SP_2__US_Abrams_1_BaseMap_51246.png',[(p+n,'f0') for p in ('02_','03_') for n in
          (('Chassis_62586','turret_12605','BaseArmor_77842') if p=='02_' else ('Chassis_7363','turret_82646','BaseArmor_26412'))])}
def uvpos(N,meshes):
    g=np.full((N,N,6),np.nan,np.float32)
    for m,sub in meshes:
        z=np.load(D+'mesh/'+m+'.npz');v,uv,F=z['v'],z['uv'],z[sub]
        U=np.stack([uv[:,0]*N-0.5,(1-uv[:,1])*N-0.5],1)
        for t in F:
            T=U[t];x0,y0=np.floor(T.min(0)).astype(int);x1,y1=np.ceil(T.max(0)).astype(int)
            X,Y=np.meshgrid(np.arange(x0,x1+1),np.arange(y0,y1+1))
            (ax,ay),(bx,by),(cx,cy)=T;d=(by-cy)*(ax-cx)+(cx-bx)*(ay-cy)
            if abs(d)<1e-12:continue
            l1=((by-cy)*(X-cx)+(cx-bx)*(Y-cy))/d;l2=((cy-ay)*(X-cx)+(ax-cx)*(Y-cy))/d;l3=1-l1-l2;ins=(l1>=-0.02)&(l2>=-0.02)&(l3>=-0.02)
            if not ins.any():continue
            V=v[t];n=np.cross(V[1]-V[0],V[2]-V[0]);n/=np.linalg.norm(n)+1e-12
            g[Y[ins]%N,X[ins]%N,:3]=l1[ins,None]*V[0]+l2[ins,None]*V[1]+l3[ins,None]*V[2];g[Y[ins]%N,X[ins]%N,3:]=n
    for it in range(4):   # grow 4 px so island edges (and mip bleed) have values
        e=np.isnan(g[...,0])
        for sh in ((1,0),(-1,0),(0,1),(0,-1)):
            s=np.roll(g,sh,axis=(0,1));f=e&~np.isnan(s[...,0]);g[f]=s[f];e=np.isnan(g[...,0])
    return g
rng=np.random.default_rng(31);LAT=[rng.random((48,48,48)) for _ in range(9)]
def vnoise(p,lat):
    n=lat.shape[0]-1;q=np.mod(p,n);i=np.floor(q).astype(int);f=q-i;f=f*f*(3-2*f);j=np.minimum(i+1,n);out=0
    for dx in (0,1):
        for dy in (0,1):
            for dz in (0,1):
                w=(f[:,0] if dx else 1-f[:,0])*(f[:,1] if dy else 1-f[:,1])*(f[:,2] if dz else 1-f[:,2])
                out=out+w*lat[(j if dx else i)[:,0],(j if dy else i)[:,1],(j if dz else i)[:,2]]
    return out
def fbm(p,k):return vnoise(p,LAT[k])*0.6+vnoise(p*2.03+7.1,LAT[k+1])*0.28+vnoise(p*4.1+3.3,LAT[k+2])*0.12
def emblem(u,v):
    # ROC Blue Sky with a White Sun: blue disc r1, white sun of 12 rays (tips 0.75), blue ring 0.40-0.45, white disc 0.40
    r=np.hypot(u,v);a=np.arctan2(v,u);B=np.array(SPEC['emblem_blue'],float);Wt=np.array(SPEC['emblem_white'],float)
    ray=np.abs(((a/(2*np.pi/12))%1)-0.5)*2   # 0 at ray centre, 1 between rays
    sun=r<0.45+0.30*(1-ray)
    out=np.zeros((len(u),4));out[r<1]=[*B,1];out[sun&(r<1)]=[*Wt,1];out[(r>=0.40)&(r<0.45)]=[*B,1];out[r<0.40]=[*Wt,1];out[r>=1,3]=0
    return out
lum=lambda c:c[...,0]*0.3+c[...,1]*0.59+c[...,2]*0.11
COL=np.array(SPEC['colors'],float);cover=SPEC['cover'];size=SPEC['size'];OLD=np.array(SPEC['old'],float);rad=SPEC['radius']
mn,mx=np.array([-2.1,0.0,-4.4]),np.array([2.0,4.6,6.4])   # whole tank incl. gun (metres)
smp=np.random.default_rng(4).uniform(mn,mx,(150000,3))/size
TH=[np.quantile(fbm(smp+40*k,k*3),1-c) for k,c in enumerate(cover)]
for name,(atlas,meshes) in JOBS.items():
    img=Image.open(D+'tex/'+atlas).convert('RGBA');N=img.size[0];a=np.asarray(img);c=a[...,:3].astype(float)
    cache=f'{O}/pos_{name}.npy'
    P=np.load(cache) if os.path.exists(cache) else uvpos(N,meshes)
    np.save(cache,P);ok=~np.isnan(P[...,0])
    d=np.linalg.norm(c[...,None,:]-OLD[None,None],axis=-1);near=d.argmin(-1);mask=(d.min(-1)<rad)&ok
    shade=np.clip(lum(c)/lum(np.array(SPEC['ref'],float)),0.55,1.15)   # one reference for both atlases: the far atlas keeps its vanilla brightness offset
    flat=(np.nan_to_num(P[...,:3])/size).reshape(-1,3);col=np.empty_like(c);col[:]=COL[0]
    for k in range(len(cover)):col[fbm(flat+40*k,k*3).reshape(N,N)>TH[k]]=COL[k+1]
    new=np.where(mask[...,None],np.clip(col*shade[...,None],0,255),c)
    # Emblem (Blue Sky with a White Sun, as on the M41D) on the turret side plates. The vanilla UVs mirror left/right, so only symmetric
    # marks work there. The turret sides have their own islands, one fit per side. The plate's texels are also used by inner faces, so their cached positions do not
    # place it; uvfit.py fits the plate island's (z,y metres) -> (col,row) map from a side render instead, and the emblem is painted through it.
    for (cc,rr),e in ((tuple(np.array(x) for x in f),e) for f in SPEC['uv_emblems'][name] for e in SPEC['emblems']):
        zc,yc,dm=e['z'],e['y'],e['d'];Mi=np.linalg.inv(np.array([cc[:2],rr[:2]]))
        corners=np.array([[zc+sz*dm/2,yc+sy*dm/2] for sz in (-1,1) for sy in (-1,1)]);tc=corners@cc[:2]+cc[2];tr=corners@rr[:2]+rr[2]
        R,C=np.mgrid[int(tr.min())-1:int(tr.max())+2,int(tc.min())-1:int(tc.max())+2]
        zy=np.stack([C.ravel()+0.5-cc[2],R.ravel()+0.5-rr[2]],1)@Mi.T
        ec=emblem((zy[:,0]-zc)/(dm/2),(zy[:,1]-yc)/(dm/2));sel=ec[:,3]>0;idx=(R.ravel()[sel],C.ravel()[sel])
        new[idx]=np.clip(ec[sel,:3]*np.clip(shade[idx],0.8,1.15)[:,None],0,255)
        print(name,'emblem z%.2f y%.2f: %d texels'%(zc,yc,sel.sum()))
    Image.fromarray(np.dstack([new.round().astype(np.uint8),a[...,3]]),'RGBA').save(f'{O}/{name}.png')
    print(name,N,'used %.0f%%, repainted %.0f%% of used'%(100*ok.mean(),100*mask.sum()/max(ok.sum(),1)))
