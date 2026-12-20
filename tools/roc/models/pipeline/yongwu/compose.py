"""compose.py: Yongwu / Yongwu v2 turret sheets with the Cheetah 105 turret's finish (Tim Gery 20 Dec 2026 04:4x #roc: "The turret on the Yongwu
modification and the turret on the M60A3 MLU do not match the hull in terms of rendering ... For the style, please refer to the turret on the
Cheetah 105"). The 11 Dec repaint (camo.py) started from the seller's flat Mosaic sheets, so the Yongwu turret had none of the Cheetah's finished
look: panel lines and bolts in the colour, normal maps, occlusion / smoothness masks. Here each turret sheet is rebuilt from the Cheetah's
finished (staged) default sheet: the same camo texels and colours as approved on 11 Dec (labels.py = camo.py steps 1-3), shaded by the
Cheetah sheet's own light and dark (luminance / its median paint luminance), other texels = the Cheetah sheet. Normal and mask = the Cheetah's.
Writes PNG previews to n_<slug>/ (for rf.py) and the new .fat files to fat_<slug>/ (Arsenal) at the staged sizes."""
import numpy as np,os,sys,struct,shutil,etcpak,texture2ddecoder
from PIL import Image
S='/home/sam/tars/work/ba-dev/replicas/codex/work/build-inputs/roc-stage/UserData/FAModels/'
lum=lambda c:c[...,0]*0.3+c[...,1]*0.59+c[...,2]*0.11
# OLD='<dir with {slug}>/': take sizes from the source folders (work/roc-20261125/{slug}/; stage_roc.py copies them and drops top mip levels of
# battle sheets); PRE: prefix of the output folders. Default: the stage itself (previews).
OLD=os.environ.get('OLD');PRE=os.environ.get('PRE','');O=lambda slug:OLD.format(slug=slug) if OLD else S
def read(f):
    b=open(f,'rb').read();w,h,fmt,mips,lin,n=struct.unpack('<6i',b[4:28]);d=b[28:28+((w+3)//4)*((h+3)//4)*16]
    px=texture2ddecoder.decode_bc7(d,w,h) if fmt==25 else texture2ddecoder.decode_bc5(d,w,h)
    return Image.frombytes('RGBA',(w,h),px,'raw','BGRA').transpose(Image.FLIP_TOP_BOTTOM),fmt,lin
def write(f,im,normal,linear):   # as cheetah105/lo_from_full_1211.py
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
def nrm_png(im):   # BC5 has x,y only: z rebuilt for the preview
    a=np.asarray(im).astype(np.float32)/255;x,y=a[...,0]*2-1,a[...,1]*2-1;z=np.sqrt(np.clip(1-x*x-y*y,0,1))
    return Image.fromarray((np.dstack([a[...,0],a[...,1],z*0.5+0.5,np.ones_like(z)])*255).round().astype(np.uint8),'RGBA')
CH='m_roc_cheetah105_static_'
SRC={'m_cm105_d2_barrel_Mosaic':CH+'tex0','m_cm105_d2_hull17_Mosaic':CH+'tex1','D2_V24_Barrel_Mosaic':CH+'tex2','D2_Turret_Armor_Mosaic':CH+'tex9',
     'm_roc_cm34_static_tex2_Mosaic':'m_roc_cm34_static_tex2'}
JOBS={'yongwu':{'tex0':'m_cm105_d2_barrel_Mosaic','tex1':'m_cm105_d2_hull17_Mosaic','tex2':'D2_V24_Barrel_Mosaic','tex8':'D2_Turret_Armor_Mosaic','tex9':'m_roc_cm34_static_tex2_Mosaic'},
      'yongwu2':{'tex0':'m_cm105_d2_barrel_Mosaic','tex1':'m_cm105_d2_hull17_Mosaic','tex2':'D2_V24_Barrel_Mosaic','tex10':'D2_Turret_Armor_Mosaic','tex6':'m_roc_cm34_static_tex2_Mosaic',
                 'tex9':'m_cm105_d2_hull17_Mosaic'}}
LO=float(os.environ.get('LO','0.3'))
for slug,job in JOBS.items():
    N=f'{PRE}n_{slug}';F=f'{PRE}fat_{slug}';os.makedirs(F,exist_ok=True)
    if not os.path.isdir(N):shutil.copytree(f'a_{slug}',N)
    for t,lab in job.items():
        stem=f'm_roc_{slug}_static_{t}';old,fmt,lin=read(O(slug)+stem+'.fat');z=np.load(f'lab_{slug}/{lab}.npz');m,col=z['mask'],z['col'].astype(np.float32)
        ch,_,_=read(S+SRC[lab]+'.fat');c=np.asarray(ch.convert('RGB').resize((m.shape[1],m.shape[0]),Image.BICUBIC)).astype(np.float32)
        ref=float(np.median(lum(c)[m]));sh=np.clip(lum(c)/max(ref,1),LO,1.3)
        new=np.where(m[...,None],np.clip(col*sh[...,None],0,255),c).round().astype(np.uint8)
        im=Image.fromarray(new).resize(old.size,Image.LANCZOS).convert('RGBA');im.putalpha(old.getchannel('A'))
        write(f'{F}/{stem}.fat',im,False,lin);back,_,_=read(f'{F}/{stem}.fat');back.save(f'{N}/{stem}.png')
        o=np.asarray(old.convert('RGB')).astype(np.float32);n=np.asarray(back.convert('RGB')).astype(np.float32)
        blur=lambda a:np.asarray(Image.fromarray(a.astype(np.uint8)).resize((64,64),Image.BOX)).astype(np.float32)
        msg=f'{stem} {old.size} ref lum {ref:.1f} shade p1/p50/p99 {np.percentile(sh[m],[1,50,99]).round(2).tolist()} mean {o.mean():.1f}->{n.mean():.1f} coarse diff {np.abs(blur(o)-blur(n)).mean():.2f}'
        for suf in ('_n','_mask'):
            sf=S+SRC[lab]+suf+'.fat';src,sfmt,slin=read(sf);of=O(slug)+stem+suf+'.fat'
            if os.path.exists(of):oi,_,_=read(of);size=oi.size if suf=='_mask' or True else None
            else:size=old.size
            size=old.size   # Arsenal: same size as the colour sheet, as on the Cheetah
            if src.size==size:shutil.copy(sf,f'{F}/{stem}{suf}.fat')
            else:write(f'{F}/{stem}{suf}.fat',(nrm_png(src) if sfmt==27 else src).resize(size,Image.LANCZOS),sfmt==27,True)   # normals: z rebuilt first, or the resize weakens every tilt
            b,_,_=read(f'{F}/{stem}{suf}.fat');(nrm_png(b) if suf=='_n' else b).save(f'{N}/{stem}{suf}.png')
            msg+=f' | {suf} {"new" if not os.path.exists(of) else "replaced"} {b.size}'
        print(msg)
# Battle models (m_roc_<slug>_lo_static, also used by the _l1/_l2 levels): the same sheets at their staged battle sizes. Only files that exist
# are rebuilt (no file added to a battle): colour from the new Arsenal sheet, normal and mask from the Cheetah's Arsenal sheets. The battle
# turret sheet has no normal / mask, as on the Cheetah battle model. Layout check: old battle sheet against the old Arsenal sheet.
for slug,job in JOBS.items():
    F=f'{PRE}fatlo_{slug}';N=f'{PRE}n_{slug}_lo';os.makedirs(F,exist_ok=True);os.makedirs(N,exist_ok=True)
    for t,lab in job.items():
        stem=f'm_roc_{slug}_lo_static_{t}';full=f'm_roc_{slug}_static_{t}';old,fmt,lin=read(O(slug)+stem+'.fat');oa,_,_=read(O(slug)+full+'.fat');na,_,_=read(f'{PRE}fat_{slug}/{full}.fat')
        chk=np.abs(np.asarray(oa.convert('RGB').resize(old.size,Image.LANCZOS)).astype(np.float32)-np.asarray(old.convert('RGB')).astype(np.float32)).mean()
        assert chk<3,(stem,'battle sheet layout differs from the Arsenal sheet',chk)
        im=na.resize(old.size,Image.LANCZOS);im.putalpha(old.getchannel('A'));write(f'{F}/{stem}.fat',im,False,lin);read(f'{F}/{stem}.fat')[0].save(f'{N}/{stem}.png')
        msg=f'{stem} {old.size} layout diff {chk:.2f}'
        for suf in ('_n','_mask'):
            of=O(slug)+stem+suf+'.fat'
            if not os.path.exists(of):msg+=f' | {suf} none (kept so)';continue
            oi,ofmt,olin=read(of);src,sfmt,_=read(f'{PRE}fat_{slug}/{full}{suf}.fat');assert sfmt==ofmt
            write(f'{F}/{stem}{suf}.fat',(nrm_png(src) if sfmt==27 else src).resize(oi.size,Image.LANCZOS),sfmt==27,True);b,_,_=read(f'{F}/{stem}{suf}.fat');(nrm_png(b) if suf=='_n' else b).save(f'{N}/{stem}{suf}.png')
            msg+=f' | {suf} {oi.size}'
        print(msg)
