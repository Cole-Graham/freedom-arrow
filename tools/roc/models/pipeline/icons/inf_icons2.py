"""Shawn 28 Nov 19:5x: new Marine Frogmen icon + SF Section icon (white line art on a grey JPG, dl14/) -> FA_PLA_INF_ROC_<KEY>.png + _OUTLINE,
416x216 white on transparent: alpha = (luminance - background grey) stretched to 0..255; white corner leftovers (rounded screenshot corners)
flood-filled from the 4 corners first; trimmed and fitted into 400x200 like make.py."""
from PIL import Image,ImageDraw
import os
for f,k in (('Marine_Frogmen_Icon.jpg','MARINE_FROGMEN'),('SF_SECTION_ICON.jpg','SF_SECTION')):
    L=Image.open('../dl14/'+f).convert('L');w,h=L.size
    bg=sorted(L.getpixel(p) for p in [(w//2,3),(3,h//2),(w-4,h//2),(w//2,h-4),(12,12),(w-13,12)])[2]
    for c in [(0,0),(w-1,0),(0,h-1),(w-1,h-1)]:
        if L.getpixel(c)>200: ImageDraw.floodfill(L,c,bg,thresh=60)
    a=L.point(lambda v:0 if v<=bg+25 else min(255,round((v-bg-25)*255/(230-bg-25))))
    a=a.crop(a.getbbox());s=min(400/a.width,200/a.height);a=a.resize((round(a.width*s),round(a.height*s)),Image.LANCZOS)
    icon=Image.new('RGBA',a.size,(255,255,255,255));icon.putalpha(a)
    c=Image.new('RGBA',(416,216),(255,255,255,0));c.alpha_composite(icon,((416-a.width)//2,(216-a.height)//2))
    for n in (f'FA_PLA_INF_ROC_{k}.png',f'FA_PLA_INF_ROC_{k}_OUTLINE.png'):c.save('out/'+n)
    print(k,'bg',bg,a.size)
