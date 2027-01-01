"""Osama's roundel in the colour of the Pacific spec icons (Virgil V834): red = pale, white outside the disc = gone, white half = the grey of Korea Armored (version 1) or open with an outline (version 2)"""
# r_big.png: singapore_roundel.svg rendered 2000 px high (rsvg-convert -h 2000)
from PIL import Image,ImageDraw,ImageFont
import numpy as np
I='../../mod/source/runtime-qa/icons/'
k=np.array(Image.open(I+'FA_KR_ARMORED.png').convert('RGBA'));a=k[...,3];h=np.bincount(a.ravel(),minlength=256);G=100+int(np.argmax(h[100:220]));print('Korea Armored: colour',set(map(tuple,k[a>200][:,:3].tolist())),'grey half opacity',G)
b=np.array(Image.open('r_big.png').convert('RGBA')).astype(float);H,W=b.shape[:2];al=b[...,3]/255;red=np.clip((255-b[...,1])/(255-17),0,1)*al
Y,X=np.mgrid[:H,:W];r=np.hypot(X-W/2,Y-H/2)/(W/516*.4)
def make(grey,ring):
    m=red.copy();ins=r<545;m[ins]=red[ins]+(1-red[ins])*grey
    if ring:m=np.maximum(m,np.clip((ring/2-abs(r-(553-ring/2)))/6+.5,0,1))
    im=Image.fromarray((m*255).round().astype('uint8'),'L').crop((8,8,1496,1992)).resize((93,124),Image.LANCZOS);o=Image.new('RGBA',(128,128),(227,243,225,0));A=Image.new('L',(128,128),0);A.paste(im,(17,2));o.putalpha(A);return o
v1=make(G/255,0);v2=make(0,40);v1.save('v1.png');v2.save('v2.png');print(v1.getbbox(),v2.getbbox())
J=Image.new('RGB',(1180,400),'#1d2327');D=ImageDraw.Draw(J);L=[('Korea Marines',Image.open(I+'FA_KR_MARINES.png')),('Korea Armored',Image.open(I+'FA_KR_ARMORED.png')),('Japan 2nd Div.',Image.open(I+'FA_JP_MECH.png')),('Japan SOG',Image.open(I+'FA_JP_SOG.png')),('SINGAPORE 1: grey half',v1),('2: open half, outline',v2)]
for i,(t,n) in enumerate(L):
    n=n.convert('RGBA');x=60+i*185;D.text((x,12),t,fill='#f0d060' if i>3 else '#c8d0c8',font=ImageFont.load_default(15));J.paste(n,(x,42),n)
    for s,y in ((64,190),(40,275),(28,340)):m=n.resize((s,s),Image.LANCZOS);J.paste(m,(x+64-s//2,y),m)
for s,y in ((128,100),(64,215),(40,288),(28,347)):D.text((14,y),str(s),fill='#808a90',font=ImageFont.load_default(14))
J.save('sheet_icon2.png');J.save('sheet_small.png')
