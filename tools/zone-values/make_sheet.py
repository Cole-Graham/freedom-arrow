#!/usr/bin/env python3
"""zone-values.png: the pictures of the zone value tab (ZoneLabels.cs). 100 pixels = 1 unit of the game's icon prefab, 0,0 = centre of its ring.
make_sheet.py FONT(Inter-ExtraBold.ttf) [OUT.png]    Prints the numbers ZoneLabels.cs needs (Layout); they change only when the shape changes.
White pictures: the material of each gives the colour. Row 1: tab filled, tab outline with glow (one digit), the same for two digits. Below: +1 to +20."""
import sys,pathlib
from PIL import Image,ImageDraw,ImageFont,ImageFilter,ImageChops
CW,CH,TW,TH=460,260,368,128          # cells: tab, number
RIM,HALF,LINE,SIZE=130,90,13,140     # ring rim the tab starts at, half height of the tab, outline, letter size
LEFT,RIGHT=24,46                     # room left (from the rim) and right of the number. Lateralus 27 Dec 2026: "a bit more padding on the right side"
SS=4
def build(font):
    f=ImageFont.truetype(font,SIZE*SS);box={n:f.getbbox('+%d'%n,anchor='ls') for n in range(1,21)};wide=[max(box[n][2]-box[n][0] for n in box if len(str(n))==k)/SS for k in(1,2)]
    im=Image.new('RGBA',(CW*4,CH+TH*4),(255,255,255,0));x0=RIM-40   # left edge of the tab cell, in icon pixels
    def cell(a,x,y):im.paste(Image.merge('RGBA',[Image.new('L',a.size,255)]*3+[a]),(x,y))
    centre=[]
    for k,w in enumerate(wide):
        end=RIM+LEFT+w+RIGHT;centre.append(RIM+LEFT+w/2);assert end+30<x0+CW,(end,x0+CW)
        def shape(**a):
            m=Image.new('L',(CW*SS,CH*SS));ImageDraw.Draw(m).rounded_rectangle([(0-x0)*SS,(CH/2-HALF)*SS,(end-x0)*SS,(CH/2+HALF)*SS],HALF*SS,**a);return m
        hole=Image.new('L',(CW*SS,CH*SS),255);ImageDraw.Draw(hole).ellipse([(-RIM-x0)*SS,(CH/2-RIM)*SS,(RIM-x0)*SS,(CH/2+RIM)*SS],fill=0)
        fill=ImageChops.multiply(shape(fill=255),hole);line=ImageChops.multiply(shape(outline=255,width=LINE*SS),hole)
        glow=ImageChops.multiply(shape(outline=255,width=LINE*SS).filter(ImageFilter.GaussianBlur(9*SS)).point(lambda v:int(v*.55)),hole)
        cell(fill.resize((CW,CH),Image.LANCZOS),CW*2*k,0);cell(ImageChops.lighter(line,glow).resize((CW,CH),Image.LANCZOS),CW*(2*k+1),0)
    for n,b in box.items():
        m=Image.new('L',(TW*SS,TH*SS));ImageDraw.Draw(m).text((TW*SS/2-(b[0]+b[2])/2,TH*SS/2-(b[1]+b[3])/2),'+%d'%n,font=f,fill=255,anchor='ls');cell(m.resize((TW,TH),Image.LANCZOS),TW*((n-1)%5),CH+TH*((n-1)//5))
    return im,{'tab':(x0+CW/2)/100,'number':[round(c/100,3) for c in centre]}
if __name__=='__main__':
    im,layout=build(sys.argv[1]);out=pathlib.Path(sys.argv[2] if len(sys.argv)>2 else pathlib.Path(__file__).resolve().parents[2]/'mod/source/runtime-qa/icons/zone-values.png');im.save(out,optimize=True);print(out,im.size,out.stat().st_size,'bytes; Layout:',layout)
