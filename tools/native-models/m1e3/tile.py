"""Seamless paint tiles cut from the vanilla SEP v3 sheet (US_Abrams_1): 'paint' from its clean panels, 'dust' from its dirty lower panels. Image quilting on a torus."""
import numpy as np
from PIL import Image
D='/home/sam/linuxai/scratch/m1e3/'; T=np.asarray(Image.open(D+'out/US_M1A2C/tex/US_Abrams_1_BaseMap_38919.png').convert('RGB')).astype(np.float32)
z=np.load(D+'out/US_M1A2C/mesh/turret_30200.npz'); v,uv=z['v'],z['uv']; f=z['f0'].reshape(-1,3)
a3=np.linalg.norm(np.cross(v[f[:,1]]-v[f[:,0]],v[f[:,2]]-v[f[:,0]]),axis=1)/2; d1,d2=uv[f[:,1]]-uv[f[:,0]],uv[f[:,2]]-uv[f[:,0]]; a2=abs(d1[:,0]*d2[:,1]-d1[:,1]*d2[:,0])/2
print('vanilla px per metre', 2048*np.sqrt(np.median((a2/a3)[a3>.02])))
SRC={'paint':[(862,1802,1003,2028),(140,1690,400,1905),(622,1392,748,1655),(445,1140,520,1440),(705,1870,825,1950)],'dust':[(125,1968,405,2036),(135,1555,395,1630),(1458,1500,1494,1990)]}
def clean(p):   # single light or dark spots would show the repeat
    from scipy.ndimage import median_filter
    b=median_filter(p,(15,15,1)); return b+np.clip(p-b,-7,HI)
HI=7
def quilt(ps,out=1024,B=64,O=20,seed=1,st=6):
    r=np.random.default_rng(seed); S=B-O; n=out//S; out=n*S; I=np.zeros((out,out,3),np.float32); done=np.zeros((out,out),bool)
    ps=[clean(p) for p in ps]
    m=np.mean([p.reshape(-1,3).mean(0) for p in ps],0); ps=[p-(p.reshape(-1,3).mean(0)-m)*.7 for p in ps]
    cand=[(k,y,x) for k,p in enumerate(ps) for y in range(0,p.shape[0]-B+1,st) for x in range(0,p.shape[1]-B+1,st)]
    C=np.stack([ps[k][y:y+B,x:x+B] for k,y,x in cand]); Cg=C.mean(3); print(len(cand),'blocks')
    for i in range(n):
        for j in range(n):
            yy=(np.arange(B)+i*S)%out; xx=(np.arange(B)+j*S)%out; g=np.ix_(yy,xx); cur,dn=I[g],done[g]
            if dn.any():
                e=((Cg[:,dn]-cur.mean(2)[dn])**2).mean(1); k=r.choice(np.argsort(e)[:max(40,len(C)//14)])
            else: k=r.integers(len(C))
            new=C[k]; w=np.ones((B,B),np.float32)
            err=((new-cur)**2).sum(2)
            def cut(e):   # e: B x O, seam per row
                c=e.copy()
                for q in range(1,len(c)):
                    p=np.pad(c[q-1],1,constant_values=1e9); c[q]+=np.minimum(np.minimum(p[:-2],p[1:-1]),p[2:])
                s=np.empty(len(c),int); s[-1]=c[-1].argmin()
                for q in range(len(c)-2,-1,-1):
                    a=max(0,s[q+1]-1); s[q]=a+c[q,a:s[q+1]+2].argmin()
                return np.clip((np.arange(e.shape[1])[None]-s[:,None])/2.0+.5,0,1)
            if dn[:, :O].all(): w[:,:O]*=cut(err[:,:O])
            if dn[:, -O:].all(): w[:,-O:]*=cut(err[:,::-1][:,:O])[:,::-1]
            if dn[:O].all(): w[:O]*=cut(err[:O].T).T
            if dn[-O:].all(): w[-O:]*=cut(err[::-1][:O].T).T[::-1]
            w[~dn]=1; I[g]=new*w[...,None]+cur*(1-w[...,None]); done[g]=True
    return I
for k,b in SRC.items():
    HI=6 if k=='paint' else 16
    t=quilt([T[y0:y1,x0:x1] for x0,y0,x1,y1 in b],B=64 if k=='paint' else 36,O=20 if k=='paint' else 12)
    # even out the large scale so the repeat does not show
    from scipy.ndimage import gaussian_filter
    lo=gaussian_filter(t,(60,60,0),mode='wrap'); t=t-(lo-lo.mean((0,1)))*.75
    print(k,t.shape,t.reshape(-1,3).mean(0).round(1),t.reshape(-1,3).std(0).round(1)); np.save(D+f'tile_{k}.npy',t); Image.fromarray(np.clip(np.tile(t,(1,1,1)),0,255).astype(np.uint8)).save(D+f'tile_{k}.png')
W=Image.new('RGB',(2040,1020)); [W.paste(Image.open(D+f'tile_{k}.png').resize((1010,1010)),(i*1020,0)) for i,k in enumerate(SRC)]; W.save(D+'tiles.jpg',quality=92)
