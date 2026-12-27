"""Spec icon FA_NLDE: a plain anchor, the sign both the Korps Mariniers and the German Navy's Seebataillon carry. 128x128, pale like FA_GERMANY."""
from PIL import Image, ImageDraw
import numpy as np, sys
K=8; S=128*K; im=Image.new('L',(S,S),0); d=ImageDraw.Draw(im); c=S/2
u=lambda v:v*K
# ring
d.ellipse((c-u(13),u(6),c+u(13),u(32)),fill=255); d.ellipse((c-u(6.5),u(12.5),c+u(6.5),u(25.5)),fill=0)
# shank
d.rectangle((c-u(5),u(30),c+u(5),u(112)),fill=255)
# stock
d.rounded_rectangle((c-u(30),u(38),c+u(30),u(47)),u(4),fill=255)
d.ellipse((c-u(35),u(36.5),c-u(25),u(48.5)),fill=255); d.ellipse((c+u(25),u(36.5),c+u(35),u(48.5)),fill=255)
# arms: thick arc
d.arc((c-u(46),u(30),c+u(46),u(120)),20,160,fill=255,width=int(u(11)))
# flukes
for sx in (-1,1):
    x=c+sx*u(44); y=u(86)
    d.polygon([(x-sx*u(13),y+u(6)),(x+sx*u(13),y+u(2)),(x+sx*u(2),y-u(24))],fill=255)
# crown point
d.polygon([(c-u(9),u(112)),(c+u(9),u(112)),(c,u(124))],fill=255)
a=im.resize((128,128),Image.Resampling.LANCZOS)
out=Image.new('RGBA',(128,128),(227,243,225,0)); out.putalpha(a); out.save(sys.argv[1])
big=Image.new('RGB',(420,150),(35,48,58))
for i,f in enumerate([sys.argv[1]]+sys.argv[2:]):
    x=Image.open(f).convert('RGBA'); big.paste(x,(10+i*135,10),x)
big.save('/tmp/nlde_spec_sheet.png')
