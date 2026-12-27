"""photo -> levelled, muzzle-RIGHT mask + photo (both saved at 1800 px wide)."""
import cv2,numpy as np,sys
from scipy import ndimage as nd
B=lambda *p:p
# key: file, mode args, rotation (deg ccw), flip, erase polygons (source px, fractions), keep box
S={
'pzf3':dict(f='pzf3_27',t=30,flip=1),'rgw90':dict(f='rgw90_1',t=38,flip=1),'asm':dict(f='rgw90_9',t=70,flip=1,sat=1),'gmw':dict(f='gmw_5',t=30,flip=1),
'tripod':dict(f='mg3l_24',t=40,flip=1),'g22':dict(f='g22x_1',t=45,flip=0),'hk416f':dict(f='hk416f_11',t=60,rot=0,flip=1,pca=1,drot=-2.8),'hk269f':dict(f='hk269f_3',t=40,flip=1),
'm3t':dict(f='m3t_3',t=40,flip=0),'l85':dict(f='l85_24',t=75,flip=0),'l123':dict(f='l123_3',t=40,flip=0),'ks1':dict(f='ks1_5',t=35,flip=1),'l129':dict(f='l129x_12',t=45,flip=1),
'l115':dict(f='l115_c',t=60,flip=1),'nlaw':dict(f='nlaw_16',t=75,flip=1),'folgore':dict(f='folgore_18',t=95,flip=1,crop=(45,70,985,520),pink=1,rot=21.8),'hero30':dict(f='hero30_23',t=9,flip=1,rot=9.5),
'arx':dict(f='arxx_4',t=32,flip=1),'glx':dict(f='glx_22',t=45,flip=0),'trg':dict(f='trg_c',t=40,flip=0,rot=-9),'g95':dict(f='g95_bmvg',t=30,flip=0,crop=(0,0,3200,1300)),'mistral':dict(f='misx_2',t=60,flip=1),
'rm338':dict(f='rm338_4',t=30,flip=1,rot=6.6),'evolys':dict(f='evolys_33',t=22,flip=1),'evolys762':dict(f='evolys762_22',t=22,flip=1),'mg5':dict(f='mg5_29',t=28,flip=0)}
LEGS={'evolys':(1300,400,650),'evolys762':(1250,400,690)}   # bipod legs of the two Evolys photos drawn in (from x, from y, new bottom): the legs are telescopic, and the gun fills the slot
def run(k):
    s=S[k]; im=cv2.imread(f'ref/{s["f"]}.png').astype(np.int16); 
    if 'crop' in s: a,b,c,d_=s['crop']; im=im[b:d_,a:c]
    h,w=im.shape[:2]
    e=np.concatenate([im[:3].reshape(-1,3),im[-3:].reshape(-1,3),im[:,:3].reshape(-1,3)]); bg=np.median(e,0); d=np.abs(im-bg).max(2); m=d>s['t']
    if s.get('sat'): m&=((im.max(2)-im.min(2))>28)|(im.max(2)<105)
    if s.get('pink'): m&=~((im[...,2]-im[...,1])>60)
    lab,n=nd.label(m,np.ones((3,3))); z=nd.sum(m,lab,range(1,n+1)); m=np.isin(lab,[i+1 for i,v in enumerate(z) if v>=max(z)*.02])
    hol=nd.binary_fill_holes(m)&~m; hl,hn=nd.label(hol); hz=nd.sum(hol,hl,range(1,hn+1)) if hn else []; m|=np.isin(hl,[i+1 for i,v in enumerate(hz) if v<m.sum()*.0012])
    rot=s.get('rot',0)
    if s.get('pca'):
        ys,xs=np.where(m); c=np.cov(np.stack([xs,ys])); v=np.linalg.eigh(c)[1][:,1]; rot=np.degrees(np.arctan2(v[1],v[0])); rot=rot-180 if rot>90 else rot+180 if rot<-90 else rot
        rot+=s.get('drot',0); print(k,'pca',round(rot,2))
    ims=im.astype(np.uint8); mm=(m*255).astype(np.uint8)
    if rot:
        D=int(np.hypot(h,w))+4; M=cv2.getRotationMatrix2D((w/2,h/2),rot,1); M[:,2]+=(D-w)/2,(D-h)/2
        ims=cv2.warpAffine(ims,M,(D,D),flags=cv2.INTER_CUBIC,borderValue=bg.tolist()); mm=cv2.warpAffine(mm,M,(D,D),flags=cv2.INTER_LINEAR)
    if s['flip']: ims,mm=ims[:,::-1],mm[:,::-1]
    ys,xs=np.where(mm>127); y0,y1,x0,x1=ys.min(),ys.max()+1,xs.min(),xs.max()+1; ims,mm=ims[y0:y1,x0:x1],mm[y0:y1,x0:x1]
    q=1800/ims.shape[1]; sz=(1800,round(ims.shape[0]*q)); ip=cv2.INTER_CUBIC if q>1 else cv2.INTER_AREA
    P,Mk=cv2.resize(ims,sz,interpolation=ip),cv2.resize(mm,sz,interpolation=cv2.INTER_LINEAR if q>1 else cv2.INTER_AREA)
    if k in LEGS:
        x0,y0,y1=LEGS[k]; out=[]
        for a,bgv in((P,255),(Mk,0)): a=a.copy(); part=cv2.resize(a[y0:,x0:],(a.shape[1]-x0,y1-y0),interpolation=cv2.INTER_AREA); a[y0:,x0:]=bgv; a[y0:y1,x0:]=part; out.append(a)
        bot=np.where(out[1]>127)[0].max()+1; P,Mk=out[0][:bot],out[1][:bot]; sz=(1800,bot)
    cv2.imwrite(f'm/{k}_p.png',P); cv2.imwrite(f'm/{k}_m.png',Mk); return sz
if __name__=='__main__':
    import os; os.makedirs('m',exist_ok=True)
    ks=sys.argv[1:] or list(S)
    for k in ks: print(k,run(k))
    cells=[]
    for k in ks:
        p,m=cv2.imread(f'm/{k}_p.png'),cv2.imread(f'm/{k}_m.png'); o=np.hstack([p,m]); r=min(930/o.shape[1],330/o.shape[0]); o=cv2.resize(o,None,fx=r,fy=r,interpolation=cv2.INTER_AREA); c=np.full((355,940,3),70,np.uint8); c[20:20+o.shape[0],:o.shape[1]]=o; cv2.putText(c,k,(4,14),0,.5,(0,255,255),1); cells.append(c)
    if len(cells)%2: cells.append(np.zeros_like(cells[0]))
    for p in range(0,len(cells),12): cv2.imwrite(f'm/_sheet{p//12}.jpg',np.vstack([np.hstack(cells[i:i+2]) for i in range(p,min(p+12,len(cells)),2)]))
