"""Weapon icons cut out of reference photos: the standard for every weapon icon (Lateralus 28 Dec 2026). See docs/engine/weapon-hud-icons.md.
The outline is the photo's own, at 16x the 234 x 90 grid. Only parts that the photo shows at an angle are redrawn from the side. The inside stays almost empty:
small cut-outs only, as in the game's INF_M4_MOD2. One drawing for every size: the half-size picture is the same drawing with its own line width."""
from pathlib import Path
import numpy as np,cv2
from PIL import Image
CUTS = Path(__file__).parent / 'cuts'
S=16;W,H=234,90
PALE,IN=(231,248,229),(235,245,224)
class Pic:
    def __init__(s,cut,k,ox,oy,scale=1.,move=(0,0),warp=((0,0),(234,0)),blur=1.1,h=None):
        """cut = cuts/<cut>.png (white = weapon, photo turned level, muzzle right); k, ox, oy = photo px -> grid ; scale about (5,45), then move; h = 108 for tripod weapons; warp = (x, dy) points that level a photo taken at an angle"""
        s.scale=scale;s.mv=np.array(move,float);s.w=np.array(warp,float);s.h=h or H;s.main=None;s.ops=[];s.m=s.load(cut,k,ox,oy,blur)
    def load(s,cut,k,ox,oy,blur=1.1):
        m=(np.asarray(Image.open(CUTS / f'{cut}.png').convert('L'))>0).astype(np.float32);m=cv2.GaussianBlur(m,(0,0),blur)
        X,Y=np.meshgrid((np.arange(W*S)+.5)/S,(np.arange(s.h*S)+.5)/S);gx=(X-s.mv[0]-5)/s.scale+5;gy=(Y-s.mv[1]-45)/s.scale+45;gy=gy-np.interp(gx,s.w[:,0],s.w[:,1])
        m=cv2.remap(m,((gx-ox)/k-.5).astype(np.float32),((gy-oy)/k-.5).astype(np.float32),cv2.INTER_CUBIC,borderValue=0)>.5
        e=cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(9,9));u=m.astype(np.uint8);u=cv2.morphologyEx(cv2.morphologyEx(u,cv2.MORPH_CLOSE,e),cv2.MORPH_OPEN,e);return cv2.GaussianBlur(u.astype(np.float32),(0,0),3.2)>.5   # pixel steps of small photos
    def q(s,p,warp=1):
        p=np.array(p,float).copy()
        if warp:p[:,1]+=np.interp(p[:,0],s.w[:,0],s.w[:,1])
        return np.round((((p-[5,45])*s.scale+[5,45]+s.mv)*S)*16).astype(np.int32)
    def fill(s,v,p,warp=0,r=0):
        t=np.zeros(s.m.shape,np.uint8);cv2.fillPoly(t,[s.q(p,warp)],1,cv2.LINE_8,4)
        if r:                                                          # rounded corners
            e=cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(2*int(r*S)+1,)*2);t=cv2.morphologyEx(t,cv2.MORPH_OPEN,e)
        s.last=t>0;s.m=s.m|(t>0) if v else s.m&~(t>0);return s
    def add(s,*p,r=0,warp=0):return s.fill(1,p,warp,r)
    def rub(s,*p,warp=1,r=0):return s.fill(0,p,warp,r)
    def slot(s,x0,y0,x1,y1,r=.7):return s.rub((x0,y0),(x1,y0),(x1,y1),(x0,y1),r=r)
    def ln(s,*p,close=0,w=1.,warp=1):s.ops.append(('ln',s.q(p,warp),close,w));return s
    def ring(s,x,y,r,w=1.):t=np.linspace(0,2*np.pi,40,endpoint=False);return s.ln(*[(x+r*np.cos(a),y+r*np.sin(a)) for a in t],close=1,w=w)
    def dot(s,x,y,r=.8):t=np.linspace(0,2*np.pi,24,endpoint=False);p=s.q([(x+r*np.cos(a),y+r*np.sin(a)) for a in t]);s.ops.append(('win',p));return s
    def win(s,*p,warp=1):s.ops.append(('win',s.q(p,warp)));return s               # small cut-out: dark in the fill, solid in the outline
    def front(s,*p,warp=1,r=0):
        """a part that stands in front of the gun (scope on a side mount): its whole outline is drawn over the body, and it hides the lines behind it"""
        s.fill(1,p,warp,r);s.ops.append(('front',s.last));return s
    def launcher(s,m):
        """m = mask of the launcher on a rifle: the picture stands for the launcher, so the rifle is dim, as in the game's INF_M4A1_M203"""
        s.m=s.m|m;s.main=m;s.ops.append(('front',m));return s
    def box(s,a,b,c,d,warp=1):return s.win((a,b),(c,b),(c,d),(a,d),warp=warp)
    def ink(s,ln,front,edge=0.):
        """mask of the inside lines at 16x; ln, front = line widths in grid px, edge = width of the outer contour, which the lines of a part in front leave alone"""
        U=s.m.astype(np.uint8);L=np.zeros_like(U);el=lambda w:cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(2*max(1,int(round(w*S)))+1,)*2);E=cv2.erode(U,el(edge)) if edge else U
        for o,p,*a in s.ops:
            if o=='ln':cv2.polylines(L,[p],bool(a[0]),1,max(1,int(round(ln*a[1]*S))),cv2.LINE_8,4)
            elif o=='win':cv2.fillPoly(L,[p],1,cv2.LINE_8,4)
            else:t=(p&s.m).astype(np.uint8);L=np.where(t>0,t&(1-cv2.erode(t,el(front)))&E,L)
        return L&U
    def render(s,G=1.,edge=.95,inner=None):
        """fill and outline, facing right; line widths in px of the finished picture"""
        inner=inner or (.62 if G==1 else .36);w,h=int(W*G),int(s.h*G);n=S/G;U=s.m.astype(np.uint8);dn=lambda a:cv2.resize(a.astype(np.float32),(w,h),interpolation=cv2.INTER_AREA)
        r=max(1,int(round(edge*n)));E=cv2.erode(U,cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(2*r+1,)*2))
        L=s.ink(inner/G,(.85 if G==1 else .5)/G,edge/G)
        ring=(U&(1-E))|L;aU,aR=dn(U),dn(ring);aB=1.
        if s.main is not None:M=(s.main&s.m).astype(np.uint8);aR=dn(ring&M)+.16*dn(ring&(1-M));aB=.61+.39*dn(M)
        def over(d,rgb,a):
            da=d[...,3]/255;na=a+da*(1-a)
            for c in range(3):d[...,c]=np.where(na>0,(rgb[c]*a+d[...,c]*da*(1-a))/np.maximum(na,1e-6),0)
            d[...,3]=na*255
        o=np.zeros((h,w,4),np.float32);sh=cv2.GaussianBlur(np.roll(aU,1,0),(0,0),.7);over(o,(0,0,0),np.clip(sh-aU,0,1)*.45);over(o,IN,aU*25/255);over(o,PALE,aR)
        f=np.zeros((h,w,4),np.float32);f[...,:3]=PALE;f[...,3]=np.clip(aU-dn(L),0,1)*aB*255
        return f,o
