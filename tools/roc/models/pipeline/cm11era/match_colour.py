"""Shawn1989 9 Dec 19:41 (#roc): "The color/brightness/hue of ERA look a bit different from the hull and turret. Can adjust?"
Colour transfer (CIE Lab mean + spread per channel) of the ERA sheet to the CM-11 hull sheet, both before the layer bake, measured at the
texels the meshes use (vertex UVs; FAM v = Blender v - 1). usage: match_colour.py ERA_IN.png ERA_OUT.png"""
import sys;sys.path.insert(0,'/home/sam/tars/work/ba-dev/replicas/codex/work/roc-20261125/tools');from famread import read_fam
import numpy as np;from PIL import Image
M=np.array([[0.4124,0.3576,0.1805],[0.2126,0.7152,0.0722],[0.0193,0.1192,0.9505]]);WP=M.sum(1)
def tolab(c):
    c=c/255.0;l=np.where(c<=0.04045,c/12.92,((c+0.055)/1.055)**2.4);x=l@M.T/WP
    f=np.where(x>0.008856,np.cbrt(x),7.787*x+16/116);return np.stack([116*f[...,1]-16,500*(f[...,0]-f[...,1]),200*(f[...,1]-f[...,2])],-1)
def torgb(L):
    fy=(L[...,0]+16)/116;fx=fy+L[...,1]/500;fz=fy-L[...,2]/200;f=np.stack([fx,fy,fz],-1)
    x=np.where(f**3>0.008856,f**3,(f-16/116)/7.787)*WP;l=x@np.linalg.inv(M).T;l=np.clip(l,0,1)
    return np.clip(np.where(l<=0.0031308,12.92*l,1.055*l**(1/2.4)-0.055)*255,0,255)
def samp(a,subs,flip):
    h,w=a.shape[:2];uv=np.concatenate([np.array(s['uv']).reshape(-1,2) for s in subs])%1.0
    v=1-uv[:,1] if flip else uv[:,1];return a[(v*(h-1)).astype(int),(uv[:,0]*(w-1)).astype(int)]
F=read_fam('models/m_roc_cm11era_static.fam')[0][1]
hull=[s for s in F if s['tex']=='m_roc_cm11_static_tex1.png'];era=[s for s in F if s['tex']=='m_roc_cm11era_static_tex0.png']
H=tolab(np.asarray(Image.open('/home/sam/tars/work/ba-dev/replicas/codex/work/look5/roc/in/m_roc_cm11_static_tex1.png').convert('RGB'),np.float64))
E=tolab(np.asarray(Image.open(sys.argv[1]).convert('RGB'),np.float64))
for flip in (0,1):
    hs,es=samp(H,hull,flip),samp(E,era,flip);print('flip',flip,'hull mean',hs.mean(0).round(1),'sd',hs.std(0).round(1),'| ERA mean',es.mean(0).round(1),'sd',es.std(0).round(1))
flip=int(sys.argv[3]) if len(sys.argv)>3 else 1   # FAM v is stored as v-1 (render_fam_alpha uses 1+v): row = (1-(v%1))*(h-1);hs,es=samp(H,hull,flip),samp(E,era,flip)
k=np.clip(hs.std(0)/np.maximum(es.std(0),0.5),0.6,1.4);o=(E-es.mean(0))*k+hs.mean(0)
Image.fromarray(torgb(o).astype(np.uint8)).save(sys.argv[2]);print('used flip',flip,'scale',k.round(2),'new ERA mean',samp(tolab(np.asarray(Image.open(sys.argv[2]),np.float64)),era,flip).mean(0).round(1))
