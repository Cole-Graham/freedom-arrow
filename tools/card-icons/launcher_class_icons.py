# Infantry launcher class trait icons (Lateralus 30 Nov 2026, option A chosen 12:4x). Writes mod/source/runtime-qa/icons/FA_TRAIT_LAUNCHER_*.png.
# Round 2 (Lateralus 30 Nov 12:3x: "don't try to make icons that look like a weapon, just convey the functionality. Like an arrow circling the letter R").
from PIL import Image, ImageDraw, ImageFont
import math
S=8; N=32; C=(232,245,232,255)
import sys
FONT=sys.argv[1] if len(sys.argv)>1 else 'DejaVuSans-Bold.ttf'   # DejaVu Sans Bold
def s(v): return int(round(v*S))
def canvas(): im=Image.new('RGBA',(N*S,N*S),(0,0,0,0)); return im,ImageDraw.Draw(im)
def letter(d,ch,size=15,cx=16,cy=16):
    f=ImageFont.truetype(FONT,s(size)); d.text((s(cx),s(cy)),ch,font=f,fill=C,anchor='mm')
def arc(d,r,a0,a1,w,cx=16,cy=16): d.arc([s(cx-r),s(cy-r),s(cx+r),s(cy+r)],a0,a1,fill=C,width=s(w))
def head(d,r,ang,size,cx=16,cy=16,cw=True):
    a=math.radians(ang);px,py=cx+r*math.cos(a),cy+r*math.sin(a)
    tx,ty=(-math.sin(a),math.cos(a)) if cw else (math.sin(a),-math.cos(a)); nx,ny=math.cos(a),math.sin(a)
    pts=[(px+tx*size*1.1,py+ty*size*1.1),(px+nx*size,py+ny*size),(px-nx*size,py-ny*size)]
    d.polygon([(s(x),s(y)) for x,y in pts],fill=C)
R0,W=12.6,2.8
icons={}
# Reloadable: R inside a circling arrow (clockwise, gap at the top right where the head sits)
im,d=canvas(); letter(d,'R'); arc(d,R0,-50,245,W); head(d,R0-W/2/1+1.4-1.4+0,245,3.6); icons['R']=im
# Disposable A: D inside a ring broken into 3 pieces (spread over the squad, no arrow = no reload)
im,d=canvas(); letter(d,'D')
for a in (-90,30,150): arc(d,R0,a+16,a+104,W)
icons['DA']=im
import os
out=os.path.join(os.path.dirname(__file__),'..','..','mod','source','runtime-qa','icons')
for k,name in (('R','RELOADABLE'),('DA','DISPOSABLE')):icons[k].resize((128,128),Image.LANCZOS).save(os.path.join(out,f'FA_TRAIT_LAUNCHER_{name}.png'))
