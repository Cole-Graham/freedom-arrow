"""JLTV-style dust and mud (Shawn 28 Nov 22:3x, in game next to the vanilla JLTV: "Remap texture of Land Sword II, Tien Kung III, Thunderbolt-2000,
make the mud and dust on the hull and wheel like the effects as pointed out here"). Vanilla trucks (US_MTV export) carry the dust in their colour
maps: a light tan dust band low on the hull with upward streaks, dusty tyres. Final pass over the current colour maps (after truck_tone.py, so the
kept edge wear stays). Per textured material, from the texel world positions (x/<slug>/pos, as weather_fam.py):
- dust band: full at the ground, fading out between ~1.3 and ~2.2 m (noise; truck cabs and chassis start ~1 m up), streaks reach higher on vertical faces;
- tyres: dark rubber (luminance < 0.2) below 1.3 m gets a grey-brown dust coat, tread detail kept;
- light dust on up-facing faces; dust is matt and not metallic in the _mask (R x (1-dust), A x (1-0.85 dust)).
Originals once to x/<slug>/pre-dust/; every run starts from them. usage: python dust_jltv.py SLUG [STRENGTH=1.0] -> PNGs for conv.py"""
import sys,os,shutil,numpy as np
from PIL import Image
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
s=sys.argv[1];K=float(sys.argv[2]) if len(sys.argv)>2 else 1.0
V=os.path.dirname(os.path.abspath(__file__))+'/../veh';M=V+'/models';X=f'{V}/x/{s}';BK=X+'/pre-dust';os.makedirs(BK,exist_ok=True)
rng=np.random.default_rng(31);LAT=[rng.random((48,48,48)) for _ in range(6)]
def vnoise(p,lat):
    n=lat.shape[0]-1;q=np.mod(p,n);i=np.floor(q).astype(int);f=q-i;f=f*f*(3-2*f);j=np.minimum(i+1,n);out=0
    for dx in (0,1):
        for dy in (0,1):
            for dz in (0,1):
                w=(f[:,0] if dx else 1-f[:,0])*(f[:,1] if dy else 1-f[:,1])*(f[:,2] if dz else 1-f[:,2])
                out=out+w*lat[(j if dx else i)[:,0],(j if dy else i)[:,1],(j if dz else i)[:,2]]
    return out
def fbm(p,k):return vnoise(p,LAT[k])*0.55+vnoise(p*2.1+5.3,LAT[k+1])*0.3+vnoise(p*4.3+1.7,LAT[k+2])*0.15
ss=lambda e0,e1,x:np.clip((x-e0)/(e1-e0),0,1)**2*(3-2*np.clip((x-e0)/(e1-e0),0,1))
def blur(x,r):
    for ax in (0,1):
        c=np.cumsum(np.pad(x,[(r+1,r) if i==ax else (0,0) for i in range(2)],mode='edge'),axis=ax);x=(np.take(c,range(2*r+1,c.shape[ax]),axis=ax)-np.take(c,range(0,c.shape[ax]-2*r-1),axis=ax))/(2*r+1)
    return x
import glob
pfiles=sorted(glob.glob(f'{X}/pos/pos_*.npy'))
from pygltflib import GLTF2
glb=sys.argv[3] if len(sys.argv)>3 else (glob.glob(f'{X}/{s}.glb')+glob.glob(f'{X}/*.glb'))[0]
mats=[m.name for m in GLTF2().load(glb).materials]
P_={};allp=[]
for i,m in enumerate(mats):
    f=f'{X}/pos/pos_{m.split(".")[0]}.npy'
    if os.path.exists(f):P_[i]=np.load(f).astype(np.float32)[::-1];allp.append(P_[i][~np.isnan(P_[i][...,0])][:,:3])
A=np.concatenate(allp);mn,mx=A.min(0),A.max(0);z0=mn[2]
L={'lsw2':10.0,'tk3':14.0,'tb2000':10.4}.get(s);sc=L/max(mx[0]-mn[0],mx[1]-mn[1]) if L else 1.0
changed=[]
def put(name,im):
    p=f'{M}/{name}'
    if os.path.exists(p) and not os.path.exists(f'{BK}/{name}'):shutil.copy(p,f'{BK}/{name}')
    im.save(p);changed.append(name)
src=lambda n:f'{BK}/{n}' if os.path.exists(f'{BK}/{n}') else f'{M}/{n}'
for i,P in P_.items():
    st=f'm_roc_{s}_static_tex{i}';lo=f'm_roc_{s}_lo_static_tex{i}'
    if not os.path.exists(f'{M}/{st}.png'):continue
    img=Image.open(src(f'{st}.png')).convert('RGBA');Wd,Hd=img.size;alpha=np.asarray(img)[...,3];c=np.asarray(img.convert('RGB'),np.float32)/255
    Q=P[np.arange(Hd)*P.shape[0]//Hd][:,np.arange(Wd)*P.shape[1]//Wd];ok=~np.isnan(Q[...,0]);Qn=np.nan_to_num(Q)
    H=(Qn[...,2]-z0)*sc;nz=Qn[...,5];Wp=(Qn[...,:3]-mn)*sc;flat=Wp.reshape(-1,3)
    n1=fbm(flat*1.1,0).reshape(Hd,Wd);n2=fbm(flat*5.0,2).reshape(Hd,Wd)
    streak=fbm(flat*np.array([9,9,1.1]),3).reshape(Hd,Wd)
    T0,TN,G=float(os.environ.get('TOP0','1.3')),float(os.environ.get('TOPN','0.9')),float(os.environ.get('GAIN','1.15'))
    top=T0+TN*n1+np.where(np.abs(nz)<0.45,1.0*ss(0.45,0.75,streak),0)          # trucks: dust to ~1.3-2.2 m, streaks higher on vertical faces
    band=np.clip(1-H/np.maximum(top,0.2),0,1)**0.8
    lum=c.mean(-1)
    tyre=(lum<0.24)&(H<1.3)
    dustA=np.clip(band*(0.75+0.6*(n2-0.5))*G,0,1)
    dustA=np.maximum(dustA,np.where(tyre,0.62+0.25*(n2-0.5),0))
    dustA=np.maximum(dustA,np.clip((nz-0.6)/0.4,0,1)*0.18*(0.6+n1))
    dustA=np.clip(dustA*K,0,0.92)*ok
    dc=np.stack([np.interp(n1,[0,1],[0.63,0.47]),np.interp(n1,[0,1],[0.57,0.41]),np.interp(n1,[0,1],[0.47,0.32])],-1)
    shade=np.clip(lum/np.maximum(blur(lum,6),0.02),0.7,1.3)[...,None]           # tread, bolts, panel lines show through
    out=c*(1-dustA[...,None])+dc*shade*dustA[...,None]
    res=Image.fromarray(np.dstack([np.clip(out*255,0,255).round().astype(np.uint8),alpha]),'RGBA');put(f'{st}.png',res)
    if os.path.exists(f'{M}/{lo}.png'):put(f'{lo}.png',res.resize(Image.open(src(f'{lo}.png')).size,Image.LANCZOS))
    for base in (st,lo):
        mk=f'{base}_mask.png'
        if not os.path.exists(f'{M}/{mk}'):continue
        m=np.asarray(Image.open(src(mk)).convert('RGBA'),np.float32)/255;d=np.asarray(Image.fromarray((dustA*255).astype(np.uint8)).resize((m.shape[1],m.shape[0]),Image.LANCZOS),np.float32)/255
        m[...,0]*=1-d;m[...,3]*=1-0.85*d;put(mk,Image.fromarray(np.clip(m*255,0,255).round().astype(np.uint8),'RGBA'))
    v=ok.sum()+1e-6
    print('DUST',s,'tex%d'%i,'dust>0.3 %.0f%% tyres %.1f%%'%(100*(dustA>0.3).sum()/v,100*(tyre&ok).sum()/v),file=sys.stderr)
print('\n'.join(sorted(set(changed))))
