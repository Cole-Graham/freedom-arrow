"""Weapon icons drawn as parts on the game's own 234 x 90 grid (Lateralus 28 Dec 2026; guide: docs/engine/weapon-hud-icons.md).
Look measured on INF_M202, INF_G3 and INF_KORNET. Outline: line 1 px (231,248,229) alpha 255, one dark px inside it (29,29,27) alpha 107, then a trace, interior (235,245,224) alpha 25.
Fill: solid, part lines cut 1 px. Both are drawn facing right; build.py mirrors the outline file."""
import numpy as np, cv2
W,H,K=234,90,16
G=1.0   # 0.5 = the drawing for the small view, on a 117 x 45 grid with its own 1 px line
PALE,DARK,IN=(231,248,229),(29,29,27),(235,245,224)
class Icon:
    def __init__(s,x0,x1,y0,y1,width=224,cy=45,h=90):                   # h=126: the tall grid of the tripod weapons
        s.W,s.H=int(234*G),int(h*G);s.k=width*G/(x1-x0);s.ox=(234-width)/2*G-x0*s.k;s.oy=cy*G-(y0+y1)/2*s.k;s.add=[];s.sub=[];s.seams=[];s.panels=[];s.thin=[];s.dots=[];s.top=[]
    def P(s,pts,snap=True):
        q=np.array(pts,float)*s.k+[s.ox,s.oy];return np.round(q) if snap else q
    def part(s,*pts,snap=True):s.add.append(s.P(pts,snap));return s
    def box(s,x0,y0,x1,y1):return s.part((x0,y0),(x1,y0),(x1,y1),(x0,y1))
    def hole(s,*pts,snap=True):s.sub.append(s.P(pts,snap));return s
    def panel(s,*pts):
        p=s.P(pts)
        if np.ptp(p,0).min()>=(3 if G==1 else 4):s.panels.append(p)       # too small to read: leave it out
        return s
    def pbox(s,x0,y0,x1,y1):return s.panel((x0,y0),(x1,y0),(x1,y1),(x0,y1))
    def seam(s,*pts,snap=True):s.seams.append(s.P(pts,snap));return s
    def dash(s,x0,y0,x1,y1):                                            # a filled line or dot, whole px
        a,b=s.P([(x0,y0)])[0],s.P([(x1,y1)])[0]
        if (b-a).max()>=(1 if G==1 else 3):s.dots.append((a,np.maximum(b,a+1)))
        return s
    def over(s,*pts):s.top.append(s.P(pts));return s                      # a part inside an opening (trigger, lever)
    def bar(s,w,*pts):s.thin.append((s.P(pts),w));return s              # a rod w px thick
    def circ(s,x,y,r,kind='part'):
        r*=G
        if r<2:return s
        t=np.linspace(0,2*np.pi,40,endpoint=False);c=np.round(np.array([x*s.k+s.ox,y*s.k+s.oy])*2)/2;pts=np.stack([c[0]+r*np.cos(t),c[1]+r*np.sin(t)],1)
        {'part':s.add,'hole':s.sub,'panel':s.panels}[kind].append(pts);return s
    def render(s):
        W,H=s.W,s.H
        def poly(ps):
            m=np.zeros((H*K,W*K),np.uint8)
            for p in ps:cv2.fillPoly(m,[np.round(p*K).astype(np.int32)],1)
            return m
        U=poly(s.add)
        for p,w in s.thin:cv2.polylines(U,[np.round(p*K).astype(np.int32)],False,1,int(w*K))
        for p in s.sub:cv2.fillPoly(U,[np.round(p*K).astype(np.int32)],0)
        for p in s.top:cv2.fillPoly(U,[np.round(p*K).astype(np.int32)],1)
        er=lambda m,r:cv2.erode(cv2.copyMakeBorder(m,K,K,K,K,cv2.BORDER_CONSTANT,value=0),cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(2*int(r*K)+1,)*2))[K:-K,K:-K]
        dn=lambda m:cv2.resize(m.astype(np.float32),(W,H),interpolation=cv2.INTER_AREA)
        ring=U&(1-er(U,1))
        for p in s.panels:
            m=poly([p])&U;ring|=m&(1-er(m,1))
        cut=np.zeros_like(U)
        for p in s.seams:
            q=np.round((p+.5)*K).astype(np.int32);cv2.polylines(cut,[q],False,1,K)
        for a,b in s.dots:cut[int(a[1]*K):int(b[1]*K),int(a[0]*K):int(b[0]*K)]=1
        cut&=U;ring|=cut
        for p in s.panels:cut|=(poly([p])&(1-er(poly([p]),1)))&U
        aU,aR=dn(U),dn(ring);d1=dn(cv2.dilate(ring,cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(2*K+1,)*2))&U);d2=dn(cv2.dilate(ring,cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(4*K+1,)*2))&U)
        def over(d,rgb,a):
            da=d[...,3]/255;na=a+da*(1-a)
            for c in range(3):d[...,c]=np.where(na>0,(rgb[c]*a+d[...,c]*da*(1-a))/np.maximum(na,1e-6),0)
            d[...,3]=na*255
        o=np.zeros((H,W,4),np.float32);over(o,(0,0,0),np.clip(np.roll(aU,1,0)-aU,0,1)*.45);over(o,IN,aU*25/255);over(o,DARK,np.clip(d2-d1,0,1)*18/255);over(o,DARK,np.clip(d1-aR,0,1)*.42);over(o,PALE,aR)
        f=np.zeros((H,W,4),np.float32);f[...,:3]=PALE;f[...,3]=np.clip(aU-dn(cut),0,1)*255
        return f,o
