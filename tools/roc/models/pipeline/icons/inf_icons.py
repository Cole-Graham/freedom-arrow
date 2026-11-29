"""Shawn 28 Nov 16:5x: his 6 ROC infantry unit icons (Drive folder 1AQUyNv6..., dl13/icons) -> FA_PLA_INF_ROC_<KEY>.png + _OUTLINE (same art),
416x216 white on transparent like the vanilla labels. Alpha = source alpha x luminance (white emblem on black or on transparency);
trimmed and fitted into 400x200, centred. SF Section had no file (keeps the vanilla Pararescue icon)."""
from PIL import Image,ImageChops
import sys,os
SRC='../dl13/icons';OUT=sys.argv[1] if len(sys.argv)>1 else 'out'
MAP={'ASCS.png':'ASSC','Marine.png':'MARINE','Mech. Riflemen.png':'MECH_RIFLEMEN','Reserve Marine.png':'RESERVE_MARINE',
     'Reserver.png':'RESERVER','Marine Frogmen.png':'MARINE_FROGMEN'}
os.makedirs(OUT,exist_ok=True)
for f,k in MAP.items():
    im=Image.open(os.path.join(SRC,f));L=im.convert('L')
    a=ImageChops.multiply(im.getchannel('A'),L) if im.mode=='RGBA' else L
    a=a.point(lambda v:0 if v<12 else v)
    bb=a.getbbox();a=a.crop(bb)
    s=min(400/a.width,200/a.height);a=a.resize((max(1,round(a.width*s)),max(1,round(a.height*s))),Image.LANCZOS)
    icon=Image.new('RGBA',a.size,(255,255,255,255));icon.putalpha(a)
    c=Image.new('RGBA',(416,216),(255,255,255,0));c.alpha_composite(icon,((416-a.width)//2,(216-a.height)//2))
    for n in (f'FA_PLA_INF_ROC_{k}.png',f'FA_PLA_INF_ROC_{k}_OUTLINE.png'):c.save(os.path.join(OUT,n))
    print(k,bb,a.size)
