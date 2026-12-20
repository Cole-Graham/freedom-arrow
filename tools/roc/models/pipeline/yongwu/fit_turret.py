"""fit_turret.py: Arsenal turret sheet set sized to add no texture weight (Lateralus 20 Dec 12:04 #roc: "Approved as long as its within normal
texture budgets and performance checks"). The finish adds a normal map and a mask to the Arsenal turret sheet (Yongwu tex8, M60A3 MLU tex10),
which had a 1536 px colour sheet only (3,145,708 bytes). Built at 1536 each that is +6.3 MB per Arsenal model. Here the set is colour 1152,
normal 768, mask 640 (3,101,508 bytes): vanilla's proportions (normal and mask about half the colour size), 44 kB under the old colour sheet.
Order: after mkstage.py, with a copy of its final/ kept as final-full/ (the 1536 set, +6.3 MB per model: use it only if Osama or Lateralus
accept that weight). Reads final-full/src/<slug>/, writes final/src/<slug>/ and final/stage/ (Arsenal sheets are the same file in both), PNG
previews to fit_<slug>/, and the 6 lines of REPLACE-LIST.txt. Normals: z rebuilt before the resize.
Preview (rf.py, same views as post4.jpg): mean difference from the 1536 set 0.38 / 0.45 of 255 (post5.jpg)."""
import os,sys,shutil,re
from PIL import Image
src=open(os.path.dirname(os.path.abspath(__file__))+'/compose.py').read().split("CH='m_roc_cheetah105_static_'")[0];exec(src)
SIZE={'':1152,'_n':768,'_mask':640};OLD=3145708
for slug,t in(('yongwu','tex8'),('yongwu2','tex10')):
    os.makedirs(f'fit_{slug}',exist_ok=True);tot=0
    for suf,s in SIZE.items():
        n=f'm_roc_{slug}_static_{t}{suf}';im,fmt,lin=read(f'final-full/src/{slug}/{n}.fat');assert im.size==(1536,1536)
        if fmt==27:im=nrm_png(im)
        write(f'final/src/{slug}/{n}.fat',im.resize((s,s),Image.LANCZOS),fmt==27,bool(lin));b,f2,l2=read(f'final/src/{slug}/{n}.fat');assert (f2,l2,b.size)==(fmt,lin,(s,s))
        (nrm_png(b) if fmt==27 else b).save(f'fit_{slug}/{n}.png');z=os.path.getsize(f'final/src/{slug}/{n}.fat');tot+=z;shutil.copy(f'final/src/{slug}/{n}.fat','final/stage/')
        L=open('REPLACE-LIST.txt').read();L2=re.sub(r'(?m)^(\w+\s+'+re.escape(n)+r'\.fat  STAGE (\d+)) -> \d+(  SOURCE \S+ (\d+)) -> \d+$',lambda m:f'{m[1]} -> {z}{m[3]} -> {z}',L);assert L2.count(f'-> {z}')>=2 and n in L2;open('REPLACE-LIST.txt','w').write(L2)
    assert tot<=OLD,(slug,tot);print(slug,t,'colour+normal+mask',tot,'bytes; old colour sheet',OLD,'; change',tot-OLD)
