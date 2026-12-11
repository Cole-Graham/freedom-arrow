"""Cheetah 105 battle model: hull sheets rebuilt from the Arsenal model (Tim Gery 11 Dec 2026 03:5x #roc: the hull is near black in a
battle but correct in the Scene Editor). The editor shows the Arsenal model (m_roc_cheetah105_static); a battle shows the battle model
(m_roc_cheetah105_lo_static), whose sheets tex12 (hull) and tex2 were made on 9 Dec and never updated. Their mask layers were empty
(occlusion G = 0, smoothness A = 0), so HDRP shaded the whole hull as fully occluded. The Arsenal sheets have the same UV layout
(correlation 0.95 / 1.00 at 512 px) and correct masks (G 1.0, A 0.46).
Each lo sheet (colour, @Dust, @Mosaic, _mask, _n) is the Arsenal .fat decoded at mip 0, resized to the lo size (512) and written as a
.fat (BC7 colour/mask, BC5 normal, rows bottom first, full mip chain), as pla-0.9/fat-flip-test/flip_fat.py. The old files are copied to
BACKUP first. Run with work/rigging-prep/.venv/bin/python -I (numpy, PIL, etcpak, texture2ddecoder).
usage: lo_from_full_1211.py STAGE_FAMODELS_DIR BACKUP_DIR"""
import sys,os,shutil,struct,numpy as np,etcpak,texture2ddecoder
from PIL import Image
S,BK=sys.argv[1:3];os.makedirs(BK,exist_ok=True)
SHEETS={'tex12':'tex12','tex2':'tex2'}   # lo sheet -> Arsenal sheet
def read(f):
    b=open(f,'rb').read();w,h,fmt,mips,lin,n=struct.unpack('<6i',b[4:28]);d=b[28:28+w*h]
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
for lo,full in SHEETS.items():
    for suf in ('','@Dust','@Mosaic','_mask','_n'):
        lf=f'{S}/m_roc_cheetah105_lo_static_{lo}{suf}.fat';ff=f'{S}/m_roc_cheetah105_static_{full}{suf}.fat'
        if not os.path.exists(lf):continue
        assert os.path.exists(ff),(ff,'no Arsenal source')
        old,ofmt,olin=read(lf);src,fmt,lin=read(ff);assert fmt==ofmt,(lf,ofmt,fmt)
        shutil.copy2(lf,BK)
        write(lf,src.resize(old.size,Image.LANCZOS),fmt==27,olin or lin)
        new,_,_=read(lf);m=lambda im,c:float(np.median(np.asarray(im,float)[...,c]))/255
        print(os.path.basename(lf),old.size,'G(AO) %.2f -> %.2f  A %.2f -> %.2f  R %.2f -> %.2f'%(m(old,1),m(new,1),m(old,3),m(new,3),m(old,0),m(new,0)))
