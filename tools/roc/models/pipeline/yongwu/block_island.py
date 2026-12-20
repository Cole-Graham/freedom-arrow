"""block_island.py: a texture island for the top of the Yongwu turret's front filler block (Tim Gery 20 Dec 2026 05:1x #roc, after the
one-point fix: "I hope to reduce this discrepancy"). The block top gets its own 121 x 109 px island in the free top-left corner of the
turret sheet (tex8; no vertex of any level maps left of x 215): plate-top texels copied from the clean area BASE (shade 1.2, smoothness 152,
flat normal) with the occlusion of the plate to the block's right (230 of 255; that plate: shade 1.19, smoothness 152), plus the edge finish the Cheetah's raised plates have, measured on its sheet
(raised plate at 355..431 x 684..): a bevel in the normal map (tilt about 25/127 outward, 2-4 px), a light line (+8 %, 2 px) and a
smoothness ramp (130 at the edge to 152 over 3 px). No bolt shadows: the Cheetah sheet has none under its bolts (checked under the template
bolt at 886,423). Run after compose.py; rewrites the Yongwu Arsenal tex8 colour / _n / _mask and the battle tex8 colour. Yongwu only."""
import numpy as np,os,struct,etcpak,texture2ddecoder
from PIL import Image
SIZE=1536;BASE=(711,436,126,122);S=225.0;EXT=(0.538,0.484)   # px per metre; block top extent x, z in metres (block_uv.py asserts it)
TX,TY=50.5,54.0;TW,TH=EXT[0]*S,EXT[1]*S;PAD=10;AO=230
ST='/home/sam/tars/work/ba-dev/replicas/codex/work/build-inputs/roc-stage/UserData/FAModels/'
OLD=os.environ.get('OLD');PRE=os.environ.get('PRE','')   # as compose.py
if OLD:ST=OLD.format(slug='yongwu')
def read(f):
    b=open(f,'rb').read();w,h,fmt,mips,lin,n=struct.unpack('<6i',b[4:28]);d=b[28:28+((w+3)//4)*((h+3)//4)*16]
    px=texture2ddecoder.decode_bc7(d,w,h) if fmt==25 else texture2ddecoder.decode_bc5(d,w,h)
    return Image.frombytes('RGBA',(w,h),px,'raw','BGRA').transpose(Image.FLIP_TOP_BOTTOM),fmt,lin
def write(f,im,normal,linear):
    im=im.transpose(Image.FLIP_TOP_BOTTOM);P=etcpak.BC7CompressBlockParams();data=[];lv=im;mips=0
    while True:
        a=lv
        if normal:
            q=np.asarray(lv,np.float32)/127.5-1;l=np.linalg.norm(q[...,:3],axis=-1,keepdims=True);l[l==0]=1;q[...,:3]/=l
            a=Image.fromarray(np.clip((q+1)*127.5,0,255).astype(np.uint8),'RGBA')
        data.append(etcpak.compress_bc5(a.tobytes(),lv.width,lv.height) if normal else etcpak.compress_bc7(a.tobytes(),lv.width,lv.height,P));mips+=1
        nw,nh=lv.width//2,lv.height//2
        if min(nw,nh)<4 or nw%4 or nh%4:break
        lv=lv.resize((nw,nh),Image.LANCZOS)
    b=b''.join(data);open(f,'wb').write(b'FAT1'+struct.pack('<6i',im.width,im.height,27 if normal else 25,mips,1 if linear else 0,len(b))+b)
A=PRE+'fat_yongwu/m_roc_yongwu_static_tex8'
col,_,clin=read(A+'.fat');nrm,_,_=read(A+'_n.fat');msk,_,_=read(A+'_mask.fat');assert col.size==nrm.size==msk.size==(SIZE,SIZE)
C=np.asarray(col).astype(np.float32).copy();M=np.asarray(msk).astype(np.float32).copy()
n=np.asarray(nrm).astype(np.float32)/255;nx,ny=n[...,0]*2-1,n[...,1]*2-1;N=np.dstack([nx,ny,np.sqrt(np.clip(1-nx*nx-ny*ny,0,1))]).copy()
x0,y0,x1,y1=int(np.floor(TX))-PAD,int(np.floor(TY))-PAD,int(np.ceil(TX+TW))+PAD,int(np.ceil(TY+TH))+PAD
assert not np.load('lab_yongwu/D2_Turret_Armor_Mosaic.npz')['used'][y0-8:y1+8,x0-8:x1+8].any(),'island area is in use'
bx,by,bw,bh=BASE;h,w=y1-y0,x1-x0
tile=lambda a:np.pad(a[by:by+bh,bx:bx+bw],((0,max(0,h-bh)),(0,max(0,w-bw)))+((0,0),)*(a.ndim-2),mode='reflect')[:h,:w]
c,m,nn=tile(C),tile(M),tile(N)
assert np.hypot(nn[...,0],nn[...,1]).max()<0.03 and m[...,3].std()<1 and m[...,1].min()>235,'base area is not a clean plate top'
X,Y=np.meshgrid(np.arange(x0,x1)+0.5,np.arange(y0,y1)+0.5)
d=[np.maximum(X-TX,0),np.maximum(TX+TW-X,0),np.maximum(Y-TY,0),np.maximum(TY+TH-Y,0)]   # distance inward from the left, right, top, bottom edge
out=[(-1,0),(1,0),(0,1),(0,-1)]   # outward in normal-map terms (green up = towards smaller image y), as on the Cheetah sheet
dm=np.minimum.reduce(d)
c[...,:3]=np.clip(c[...,:3]*(1+0.08*np.exp(-(dm/1.6)**2))[...,None],0,255)
m[...,3]=np.clip(m[...,3]-22*np.exp(-(dm/1.55)**2),0,255)
m[...,1]=AO   # the clean area has occlusion 251; the plates around the block have 230, and 251 rendered the block 10 % lighter than them
tx=sum(o[0]*(25/127.5)*np.exp(-(k/2.2)**2) for o,k in zip(out,d));ty=sum(o[1]*(25/127.5)*np.exp(-(k/2.2)**2) for o,k in zip(out,d))
nn=np.dstack([tx,ty,np.sqrt(np.clip(1-tx*tx-ty*ty,0,1))])
C[y0:y1,x0:x1]=c;M[y0:y1,x0:x1]=m;N[y0:y1,x0:x1]=nn
col2=Image.fromarray(C.round().astype(np.uint8),'RGBA');msk2=Image.fromarray(M.round().astype(np.uint8),'RGBA')
nrm2=Image.fromarray(np.clip(np.dstack([N*0.5+0.5,np.ones_like(N[...,:1])])*255,0,255).round().astype(np.uint8),'RGBA')
write(A+'.fat',col2,False,clin);write(A+'_n.fat',nrm2,True,True);write(A+'_mask.fat',msk2,False,True)
L=PRE+'fatlo_yongwu/m_roc_yongwu_lo_static_tex8.fat';old,_,llin=read(ST+os.path.basename(L));lo=read(A+'.fat')[0].resize(old.size,Image.LANCZOS);lo.putalpha(old.getchannel('A'));write(L,lo,False,llin)
# previews and a check that nothing outside the island moved more than recompression noise
for d_ in (() if PRE else ('n_yongwu_b',)):
    read(A+'.fat')[0].save(f'{d_}/m_roc_yongwu_static_tex8.png');read(A+'_mask.fat')[0].save(f'{d_}/m_roc_yongwu_static_tex8_mask.png')
    b=np.asarray(read(A+'_n.fat')[0]).astype(np.float32)/255;u,v=b[...,0]*2-1,b[...,1]*2-1
    Image.fromarray((np.dstack([b[...,0],b[...,1],np.sqrt(np.clip(1-u*u-v*v,0,1))*0.5+0.5,np.ones_like(u)])*255).round().astype(np.uint8),'RGBA').save(f'{d_}/m_roc_yongwu_static_tex8_n.png')
if not PRE:read(L)[0].save('b_new_lo_b/m_roc_yongwu_lo_static_tex8.png')
for name,a0,f in (('colour',np.asarray(col).astype(np.float32),A+'.fat'),('mask',np.asarray(msk).astype(np.float32),A+'_mask.fat'),('normal',np.asarray(nrm).astype(np.float32)[...,:2],A+'_n.fat')):
    b=np.asarray(read(f)[0]).astype(np.float32)[...,:a0.shape[-1]];df=np.abs(a0-b).max(-1);df[y0:y1,x0:x1]=0;print(name,'outside the island: mean abs change %.3f, max %.0f of 255'%(df.mean(),df.max()))
print('island px x %d..%d y %d..%d; top face %.1f..%.1f x %.1f..%.1f'%(x0,x1,y0,y1,TX,TX+TW,TY,TY+TH))
