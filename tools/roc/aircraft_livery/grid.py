"""Overlay a metre grid on an ortho side/top render (uses the _view.json written by brender.py). Unity coords: z length (nose +z), y up, x starboard."""
import sys,json
from PIL import Image,ImageDraw
def to_px(J,a,b):
    # side: a=z,b=y ; top: a=x,b=z   (Blender c = (x, z_u, y_u))
    W,H,s=J['W'],J['H'],J['scale'];k=W/s if W>=H else H/s;cx,cy=W/2,H/2;c=J['c']
    if J['view']=='left':return cx-(a-c[1])*k, cy-(b-c[2])*k
    if J['view']=='right':return cx+(a-c[1])*k, cy-(b-c[2])*k
    if J['view']=='top':return cx+(a-c[0])*k, cy-(b-c[1])*k
def overlay(png,out,step=1.0):
    J=json.load(open(png[:-4]+'.json'));im=Image.open(png).convert('RGB');d=ImageDraw.Draw(im)
    import math
    W,H=im.size
    if J['view'] in('left','right'):
        for z in range(-20,21):
            x,_=to_px(J,z*step,0)
            if 0<=x<W:d.line([(x,0),(x,H)],fill=(255,255,0) if z%5==0 else (200,200,90),width=1);d.text((x+2,2),'z%d'%z,fill=(255,255,0))
        for y in range(0,9):
            _,yy=to_px(J,0,y*step)
            if 0<=yy<H:d.line([(0,yy),(W,yy)],fill=(0,255,255),width=1);d.text((2,yy-12),'y%d'%y,fill=(0,255,255))
    else:
        for z in range(-20,21):
            _,yy=to_px(J,0,z*step)
            if 0<=yy<H:d.line([(0,yy),(W,yy)],fill=(255,255,0) if z%5==0 else (200,200,90));d.text((2,yy-12),'z%d'%z,fill=(255,255,0))
        for x in range(-10,11):
            xx,_=to_px(J,x*step,0)
            if 0<=xx<W:d.line([(xx,0),(xx,H)],fill=(0,255,255));d.text((xx+2,2),'x%d'%x,fill=(0,255,255))
    im.save(out)
if __name__=='__main__':overlay(sys.argv[1],sys.argv[2])
