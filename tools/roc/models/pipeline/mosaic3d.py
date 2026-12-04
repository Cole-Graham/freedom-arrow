"""CM-32/33/34 Mosaic (digital) camo painted in 3D (Osama 3 Dec 20:4x, #roc: "the digital camo is stretched and not straight. It should be
straight"). The old Mosaic sheet drew square blocks in texture space, so on the hull they came out slanted and bent. Here every texel takes the
block of its own 3D point, projected along the face's main axis (sides: length x height, roof: width x length, front/back: width x height), so
blocks are square and straight on the vehicle. Colour = Default sheet x block multiplier, keeping all weathering, rivets and panel lines.
usage: mosaic3d.py FAM DEFAULT.png OLD_MOSAIC.png OUT.png"""
import sys,numpy as np
from PIL import Image
sys.path.insert(0,'/home/sam/tars/work/ba-dev/replicas/codex/work/roc-20261125/tools');from famread import read_fam
Image.MAX_IMAGE_PIXELS=None
fam,dpath,opath,out=sys.argv[1:5];TEX=sys.argv[5] if len(sys.argv)>5 else 'tex0'
dflt=np.asarray(Image.open(dpath).convert('RGB')).astype(np.float32);H,W,_=dflt.shape
old=np.asarray(Image.open(opath).convert('RGB').resize((W,H))).astype(np.float32)
CELL=0.17;CLUMP=3          # block 0.17 m; colour clumps of about 3x3 blocks
MUL=np.array([[1,1,1],[1.2,1.36,0.94],[0.74,0.78,1.02],[0.62,0.66,0.6]],np.float32)   # base, light green, slate, dark
def h(i,j,k):
    x=(i*73856093)^(j*19349663)^(k*83492791);x=(x^(x>>13))*1274126177;return ((x^(x>>16))&0xffff)/65535.0
def cls(a,b,face):
    # clumpy digital pattern: coarse value per clump, jittered per block
    I=np.floor(a/CELL).astype(np.int64);J=np.floor(b/CELL).astype(np.int64)
    ci=np.floor_divide(I,CLUMP);cj=np.floor_divide(J,CLUMP)
    v=0.7*h(ci,cj,face)+0.3*h(I,J,face+7)
    return np.digitize(v,[0.42,0.66,0.86])   # ~42% base, 24% light green, 20% slate, 14% dark
lab=np.full((H,W),-1,np.int16)
for _,subs in read_fam(fam):
    for s in subs:
        if not s['tex'].endswith(TEX+'.png'):continue
        P=np.array(s['pos'],np.float64).reshape(-1,3);UV=np.array(s['uv'],np.float64).reshape(-1,2);F=np.array(s['idx']).reshape(-1,3)
        px=np.stack([UV[:,0]*W,(1-UV[:,1])*H],1)   # v up; u can run past 1 (wraps): shifted per triangle below
        for t in F:
            p=P[t];q=px[t].copy();q[:,0]-=np.floor(q[:,0].min()/W)*W;n=np.cross(p[1]-p[0],p[2]-p[0]);ax=int(np.argmax(np.abs(n)))
            # axis-aligned plane coords: x side -> (z,y), y roof -> (x,z), z front -> (x,y); face id keeps opposite faces independent
            u_,v_={0:(2,1),1:(0,2),2:(0,1)}[ax];face=ax*2+(n[ax]>0)
            x0,y0=np.floor(q.min(0)).astype(int);x1,y1=np.ceil(q.max(0)).astype(int)
            x0,y0=max(x0,0),max(y0,0);x1,y1=min(x1,W-1),min(y1,H-1)
            if x1<x0 or y1<y0:continue
            gx,gy=np.meshgrid(np.arange(x0,x1+1)+0.5,np.arange(y0,y1+1)+0.5)
            T=np.array([[q[1,0]-q[0,0],q[2,0]-q[0,0]],[q[1,1]-q[0,1],q[2,1]-q[0,1]]])
            if abs(np.linalg.det(T))<1e-9:continue
            Ti=np.linalg.inv(T);b1=Ti[0,0]*(gx-q[0,0])+Ti[0,1]*(gy-q[0,1]);b2=Ti[1,0]*(gx-q[0,0])+Ti[1,1]*(gy-q[0,1]);b0=1-b1-b2
            ins=(b0>=-0.02)&(b1>=-0.02)&(b2>=-0.02)
            if not ins.any():continue
            X=b0[ins,None]*p[0]+b1[ins,None]*p[1]+b2[ins,None]*p[2]
            c=cls(X[:,u_],X[:,v_],face)
            lab[(gy[ins]-0.5).astype(int),(gx[ins]-0.5).astype(int)]=c
print('painted texels %.1f%%'%(100*(lab>=0).mean()))
# paint only where the old Mosaic sheet was camouflaged (it differs from Default there): wheels, tyres, glass, gun parts stay as they were
from PIL import ImageFilter
dif=np.abs(old-dflt).max(2);area=np.asarray(Image.fromarray((dif>6).astype(np.uint8)*255).filter(ImageFilter.MaxFilter(9)).filter(ImageFilter.MinFilter(5)))>0
print('camo area %.1f%%'%(100*area.mean()))
res=old.copy();m=(lab>=0)&area
res[m]=np.clip(dflt[m]*MUL[lab[m]],0,255)
Image.fromarray(res.round().astype(np.uint8)).save(out)
