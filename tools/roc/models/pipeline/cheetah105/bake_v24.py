"""Bake the Default / Dust paint of the faces the Mosaic file moved to its own V24 sheets into those V24 layouts, so all three schemes share the
Mosaic file's mesh and differ only by texture (Shawn1989 9 Dec 15:2x #roc, Cheetah 105). Pure numpy: rasterise each moved triangle in V24 UV
space, map each texel's barycentric coordinates to the triangle's Default UVs and sample the Default (or Dust) sheet bilinearly. Then pad islands."""
import numpy as np,sys
from PIL import Image
A=np.load('tri_Default.npz');M=np.load('tri_Mosaic.npz')
JOBS=[('CM105_D2_Hull','CM105_D2_Hull_MosaicPaint','D2_V24_Hull','m_cm105_d2_hull17',2048),
      ('CM105_D2_Barrel','CM105_D2_Barrel_MosaicPaint','D2_V24_Barrel','m_cm105_d2_barrel',1024)]
def sample(img,uv):
    h,w=img.shape[:2];x=(uv[:,0]%1)*w-0.5;y=(1-uv[:,1]%1)*h-0.5
    x0=np.floor(x).astype(int);y0=np.floor(y).astype(int);fx=(x-x0)[:,None];fy=(y-y0)[:,None]
    g=lambda yy,xx:img[yy%h,xx%w].astype(np.float32)
    return (g(y0,x0)*(1-fx)*(1-fy)+g(y0,x0+1)*fx*(1-fy)+g(y0+1,x0)*(1-fx)*fy+g(y0+1,x0+1)*fx*fy)
for obj,mmat,tgt,src,R in JOBS:
    sel=M[obj+'_mat']==mmat;tu=M[obj+'_uv'][sel];su=A[obj+'_uv'][sel]
    for scheme in ('Default','Dust'):
        S=np.asarray(Image.open(f'src/textures/{src}.png' if scheme=='Default' else f'src/textures/{src}@{scheme}.png').convert('RGB'))
        out=np.zeros((R,R,3),np.float32);cov=np.zeros((R,R),bool)
        for t,s in zip(tu,su):
            p=np.stack([(t[:,0]%1 if t[:,0].max()<=1.0001 else t[:,0])*R,(1-t[:,1])*R],1)
            x0,y0=np.floor(p.min(0)).astype(int);x1,y1=np.ceil(p.max(0)).astype(int)
            xs,ys=np.meshgrid(np.arange(x0,x1+1)+0.5,np.arange(y0,y1+1)+0.5);P=np.stack([xs.ravel(),ys.ravel()],1)
            v0,v1=p[1]-p[0],p[2]-p[0];d=v0[0]*v1[1]-v1[0]*v0[1]
            if abs(d)<1e-12:continue
            q=P-p[0];b1=(q[:,0]*v1[1]-v1[0]*q[:,1])/d;b2=(v0[0]*q[:,1]-q[:,0]*v0[1])/d;b0=1-b1-b2
            e=-0.5/max(abs(d),1)**0.5;k=(b0>=e)&(b1>=e)&(b2>=e)
            if not k.any():continue
            uvs=b0[k,None]*s[0]+b1[k,None]*s[1]+b2[k,None]*s[2]
            X=(P[k,0]-0.5).astype(int)%R;Y=(P[k,1]-0.5).astype(int)%R
            out[Y,X]=sample(S,uvs);cov[Y,X]=True
        # pad 8 px: nearest covered texel
        o=out.copy();c=cov.copy()
        for _ in range(8):   # grow islands by one texel per pass (mean of covered neighbours)
            acc=np.zeros_like(o);n=np.zeros(c.shape,np.float32)
            for dy,dx in ((1,0),(-1,0),(0,1),(0,-1)):
                cs=np.roll(c,(dy,dx),(0,1));acc+=np.roll(o,(dy,dx),(0,1))*cs[...,None];n+=cs
            new=(~c)&(n>0);o[new]=acc[new]/n[new][:,None];c|=new
        far=~c;ref=np.asarray(Image.open(f'src/textures/{tgt}_Mosaic.png').convert('RGB')).astype(np.float32)
        o[far]=ref[far]   # outside the islands: the artist's own sheet
        Image.fromarray(np.clip(o,0,255).astype(np.uint8)).save(f'bake/{tgt}_{scheme}.png')
        print(tgt,scheme,'coverage %.1f%%'%(100*cov.mean()))
