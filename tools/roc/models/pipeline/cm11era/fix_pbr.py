"""Shawn1989 10 Dec 02:4x (#roc): "The new Era's PBR textures don't match the Hull and turret's, such as the reflective affects and the normal
channel." Measured at the texels the meshes use (vertex UVs), shipped CM-11 hull sheet (roc-quality-1202/out/png tex1) vs the 9 Dec ERA sheet:
mask metal 78 vs 8, smoothness 142 vs 30 (0-255), AO 202 vs 229; colour lightness hull brighter; ERA normal R spread 81 (broken blend) vs 25.
Rebuilds the ERA Arsenal sheet set (2048) so each channel matches the hull's distribution:
- colour: the 9 Dec layered ERA colour (look5/cm11era/png), CIE Lab mean + spread moved to the shipped hull colour (spread scale 0.6-1.4);
- mask R metal / A smoothness: Shawn's edge-wear map (_n_s, bright = worn edges) mixed with colour lightness as the driver, then histogram
  matched to the hull's metal and smoothness; G AO: the baked ERA AO, mean and spread matched to the hull's AO; B 0;
- normal: Shawn's own normal map (sane: spread 16) plus a detail normal from colour lightness (as roc-quality-1202/texlayers.py), so the
  surface detail strength matches the hull's (spread ~25-38).
usage: fix_pbr.py OUTDIR"""
import sys,os;sys.path.insert(0,'/home/sam/tars/work/ba-dev/replicas/codex/work/roc-20261125/tools');from famread import read_fam
import numpy as np;from PIL import Image
Image.MAX_IMAGE_PIXELS=None
W='/home/sam/tars/work/ba-dev/replicas/codex/work';Q=W+'/roc-quality-1202/out/png/m_roc_cm11_static_tex1';E=W+'/look5/cm11era/png/m_roc_cm11era_static_tex0'
S=W+'/cm11era-1209/src/textures/m_roc_cm11_armor_tex1';O=sys.argv[1];os.makedirs(O,exist_ok=True);T='m_roc_cm11era_static_tex0';N=2048
F=read_fam(W+'/cm11era-1209/models/m_roc_cm11era_static.fam')[0][1]
hull=[s for s in F if s['tex']=='m_roc_cm11_static_tex1.png'];era=[s for s in F if s['tex']==T+'.png']
def ix(subs,h,w):
    uv=np.concatenate([np.array(s['uv']).reshape(-1,2) for s in subs])%1.0;return ((1-uv[:,1])*(h-1)).astype(int),(uv[:,0]*(w-1)).astype(int)
def load(p,mode,size=None):
    im=Image.open(p).convert(mode)
    if size and im.size!=(size,size):im=im.resize((size,size),Image.LANCZOS)
    return np.asarray(im).astype(np.float64)
M_=np.array([[0.4124,0.3576,0.1805],[0.2126,0.7152,0.0722],[0.0193,0.1192,0.9505]]);WP=M_.sum(1)
def tolab(c):
    c=c/255.0;l=np.where(c<=0.04045,c/12.92,((c+0.055)/1.055)**2.4);x=l@M_.T/WP;f=np.where(x>0.008856,np.cbrt(x),7.787*x+16/116)
    return np.stack([116*f[...,1]-16,500*(f[...,0]-f[...,1]),200*(f[...,1]-f[...,2])],-1)
def torgb(L):
    fy=(L[...,0]+16)/116;f=np.stack([fy+L[...,1]/500,fy,fy-L[...,2]/200],-1);x=np.where(f**3>0.008856,f**3,(f-16/116)/7.787)*WP
    l=np.clip(x@np.linalg.inv(M_).T,0,1);return np.clip(np.where(l<=0.0031308,12.92*l,1.055*l**(1/2.4)-0.055)*255,0,255)
def hmatch(src,ref_vals,src_vals):
    """map src values so the used-texel distribution src_vals becomes ref_vals (quantile mapping)."""
    q=np.linspace(0,100,257);sq=np.percentile(src_vals,q);rq=np.percentile(ref_vals,q);sq=np.maximum.accumulate(sq+np.arange(len(sq))*1e-6)
    return np.interp(src,sq,rq)
hc=load(Q+'.png','RGB');hy,hx=ix(hull,*hc.shape[:2]);ey,ex=ix(era,N,N)
# colour
HL=tolab(hc)[hy,hx];EC=load(E+'.png','RGB',N);EL=tolab(EC);es=EL[ey,ex]
k=np.clip(HL.std(0)/np.maximum(es.std(0),0.5),0.6,1.4);col=torgb((EL-es.mean(0))*k+HL.mean(0));Image.fromarray(col.astype(np.uint8)).save(f'{O}/{T}.png')
# mask
hm=load(Q+'_mask.png','RGBA');hv=hm[hy,hx]
wear=load(S+'_n_s.jpg','L',N)/255;lum=tolab(col)[...,0]/100;drv=0.65*wear+0.35*lum
bm=load(E+'_mask.png','RGBA',N)
m=np.zeros((N,N,4));m[...,0]=hmatch(drv,hv[:,0],drv[ey,ex]);m[...,3]=hmatch(drv,hv[:,3],drv[ey,ex]);g=bm[...,1];gv=g[ey,ex];m[...,1]=(g-gv.mean())*hv[:,1].std()/max(gv.std(),1)+hv[:,1].mean()   # AO: mean + spread (many texels sit at 255, quantiles would tie)
Image.fromarray(np.clip(m,0,255).round().astype(np.uint8),'RGBA').save(f'{O}/{T}_mask.png')
# normal: Shawn's map + luminance detail
def box(x,r):
    for ax in (0,1):
        c=np.cumsum(np.concatenate([np.take(x,range(-r-1,0),axis=ax,mode='wrap'),x,np.take(x,range(0,r),axis=ax,mode='wrap')],axis=ax),axis=ax)
        n=x.shape[ax];x=(np.take(c,range(2*r+1,2*r+1+n),axis=ax)-np.take(c,range(0,n),axis=ax))/(2*r+1)
    return x
sn=load(S+'_n.jpg','RGB',N)/127.5-1
hgt=box(lum,1);gx=np.roll(hgt,-1,1)-np.roll(hgt,1,1);gy=np.roll(hgt,-1,0)-np.roll(hgt,1,0)
hn=load(Q+'_n.png','RGB')[hy,hx];target=hn[:,:2].std(0).mean()
for sc in (2.0,3.0,4.0,5.0,6.0,8.0,10.0):
    n=sn.copy();n[...,0]+=-gx*sc;n[...,1]+=gy*sc;n/=np.linalg.norm(n,axis=2,keepdims=True);out=(n*0.5+0.5)*255
    if out[ey,ex][:,:2].std(0).mean()>=target*0.9:break
Image.fromarray(out.round().astype(np.uint8)).save(f'{O}/{T}_n.png')
for s in ('','_mask','_n'):
    hv_=load(Q+s+'.png','RGBA')[hy,hx];ev=load(f'{O}/{T}{s}.png','RGBA')[ey,ex]
    print(s or 'colour','hull',hv_.mean(0).round(1),hv_.std(0).round(1),'| ERA',ev.mean(0).round(1),ev.std(0).round(1))
print('detail scale',sc)
