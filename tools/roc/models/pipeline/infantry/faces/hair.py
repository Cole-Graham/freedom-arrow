"""Short hair painted on the back and sides of Shawn's bald heads (Shawn1989 12 Dec 13:14 #roc: "add some short hairs paint on the back of
head"). Per head: rasterise the full-resolution mesh in UV space with a 'hairness' per vertex (head-local height above a hairline that runs
from the forehead down to the nape), and paint a dark buzz-cut texture (fine strand noise) over the face image with a soft edge.
Ears are left bare. usage: python hair.py HEADS_FULL FACEGEN OUT [N...]"""
import sys,numpy as np
from pathlib import Path
from PIL import Image,ImageFilter
heads,facegen,out=map(Path,sys.argv[1:4]);out.mkdir(parents=True,exist_ok=True)
TEX={1:'30_0',2:'20_0',3:'60_0',4:'40_0',5:'50_0',6:'70_0'}
def ss(a,b,x):t=np.clip((x-a)/(b-a),0,1);return t*t*(3-2*t)
def hairness(P):
    # Blender coords: Z up, face toward -Y. u: 0 neck bottom .. 1 crown; w: 0 nose .. 1 back of skull
    x,y,z=P.T;u=(z-z.min())/np.ptp(z);w=(y-y.min())/np.ptp(y);xc=(x.max()+x.min())/2;hw=np.ptp(x)/2
    sk=u>0.55;ym=(y[sk].max()+y[sk].min())/2;D=np.ptp(y[sk]);wb=(y-ym)/(D/2)   # backness: -1 face .. +1 back of the skull, at any height
    line=0.80-0.46*ss(-0.15,0.30,wb)          # forehead hairline 0.80, nape 0.34
    line=np.maximum(line,0.66-0.30*ss(-0.05,0.10,wb))   # sideburn: above ear top in front of the ears
    h=(u-line)/0.025                         # >0 inside hair, 2.5 % of head height soft edge
    ear=ss(0.80,0.92,np.abs(x-xc)/hw)*(1-ss(0.70,0.78,u))   # ears stick out sideways below the temple: keep bare
    return np.clip(h,-1,1)*(1-ear)-ear
def paint(N):
    z=np.load(heads/f'head{N}_L0.npz');P=z['p'];U=z['uv'];hv=hairness(P)
    S=1024;img=np.zeros((S,S),np.float32);cnt=np.zeros((S,S),np.float32)
    for t in range(0,len(P),3):
        uv=U[t:t+3]*[S,S];uv[:,1]=S-uv[:,1];h=hv[t:t+3]
        x0,y0=np.floor(uv.min(0)).astype(int);x1,y1=np.ceil(uv.max(0)).astype(int)
        xs,ys=np.meshgrid(np.arange(max(x0,0),min(x1+1,S)),np.arange(max(y0,0),min(y1+1,S)))
        if xs.size==0:continue
        a,b,c=uv;d=(b[1]-c[1])*(a[0]-c[0])+(c[0]-b[0])*(a[1]-c[1])
        if abs(d)<1e-9:continue
        l0=((b[1]-c[1])*(xs+.5-c[0])+(c[0]-b[0])*(ys+.5-c[1]))/d;l1=((c[1]-a[1])*(xs+.5-c[0])+(a[0]-c[0])*(ys+.5-c[1]))/d;l2=1-l0-l1
        m=(l0>=-.02)&(l1>=-.02)&(l2>=-.02);val=l0*h[0]+l1*h[1]+l2*h[2]
        img[ys[m],xs[m]]+=val[m];cnt[ys[m],xs[m]]+=1
    hm=np.where(cnt>0,img/np.maximum(cnt,1),-1);mask=np.clip((hm+1)/2,0,1);mask=mask*mask*(3-2*mask)
    mask=np.asarray(Image.fromarray((mask*255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(2)))/255.
    base=np.asarray(Image.open(facegen/f'{TEX[N]}.jpg').convert('RGB').resize((S,S),Image.LANCZOS)).astype(np.float32)
    rng=np.random.default_rng(N);n=rng.random((S,S)).astype(np.float32)
    strands=np.asarray(Image.fromarray((n*255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(0.6)))/255.
    hair=np.array([28,24,21],np.float32)[None,None,:]*(0.65+0.7*strands[...,None])
    skin_show=0.18*(1-strands[...,None])   # buzz cut: a little scalp shows through between the strands
    hair=hair*(1-skin_show)+base*0.55*skin_show
    outi=base*(1-mask[...,None])+hair*mask[...,None]
    Image.fromarray(np.clip(outi,0,255).astype(np.uint8)).save(out/f'face{N}_hair.png')
    return float(mask.mean())
for N in [int(a) for a in sys.argv[4:]] or range(1,7):print(N,'hair cover',round(paint(N),3))
