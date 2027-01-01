"""Unit icons (ThumbnailFileName) of the launcher teams in the solid style (Lateralus 28 Dec 2026: "Try to make them look how they did but just smaller").
416 x 216 canvas as every unit icon of the game, feet at y 214, nothing under the price (x > 288, y < 76). <name>_SMALL = the same at half size: ChinaUi loads it as mip level 1,
because the game shows the picture at a third to a quarter of its size and does not smooth it.
QLU-11, PF-98 (shoulder) and PF-98T (tripod): the drawings of their weapon icons (photo_icons.py). HJ-73D: the drawing of its weapon icon (gear_icons.py). HJ-8E and HJ-8H: the drawings of make_hj8.py. FHJ-02: the drawing of its weapon icon (tripods.py).
usage: unit_icons.py OUTDIR [NAME ...]"""
import os,sys,tempfile,numpy as np,cv2
from PIL import Image
import draw,tripods,photo_cut,photo_icons,gear_icons
R=os.path.dirname(os.path.dirname(os.path.abspath(__file__)));sys.path+=[R,R+'/euro_weapons']
sys.dont_write_bytecode=True;_a,sys.argv=sys.argv,sys.argv[:1]
import make_hj8
from icons import render
sys.argv=_a
W,H,K=416,216,8
LINE=4.0          # part lines and outline, px
def raster(f,fines):
    """(silhouette, part lines) of a make_hj8 drawing, 936 px wide"""
    with tempfile.TemporaryDirectory() as d:
        def al(cuts,n):
            o=f();o.fines=o.fines[:n];o.cuts=o.cuts if cuts else []
            render(o,'l',d);return np.asarray(Image.open(d+'/l.png').getchannel('A')).astype(np.float32)
        return al(0,0),al(1,fines)
def fit(u,ink,h,cx=208):
    """scale a silhouette and its line mask (0..255) to h px, feet at 214; supersampled bool masks"""
    y,x=np.where(u>127);x0,x1,y0,y1=x.min(),x.max()+1,y.min(),y.max()+1;s=h*K/(y1-y0)
    M=np.float32([[s,0,cx*K-(x0+x1)/2*s],[0,s,214*K-y1*s]]);w=lambda a:cv2.GaussianBlur(cv2.warpAffine(a,M,(W*K,H*K),flags=cv2.INTER_CUBIC),(0,0),.5*K)>127
    return w(u),w(ink),s
def grow(m,px):return cv2.dilate(m.astype(np.uint8),cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(2*int(px*K/2)+1,)*2))>0
def hj(f,fines,h):
    u,c=raster(f,fines);U,_,s=fit(u,u,h);ink=np.clip(u-c,0,255);y,x=np.where(u>127)
    big=cv2.warpAffine(ink,np.float32([[s,0,208*K-(x.min()+x.max()+1)/2*s],[0,s,214*K-(y.max()+1)*s]]),(W*K,H*K),flags=cv2.INTER_LINEAR)>110
    inner=cv2.erode(U.astype(np.uint8),np.ones((3*K,3*K),np.uint8))>0
    return U,big&U,inner
def fhj(h):
    draw.G=.5;i=tripods.FHJ02();draw.G=1.;i.seams+=[np.array([(26.5,a),(26.5,b)]) for a,b in((6.5,14),(17.5,25))]
    p=np.concatenate(i.add);y0,y1,x0,x1=p[:,1].min(),p[:,1].max(),p[:,0].min(),p[:,0].max();s=h/(y1-y0);T=lambda q:[np.round(((q-[(x0+x1)/2,y1])*s+[208,214])*K).astype(np.int32)]
    U=np.zeros((H*K,W*K),np.uint8);C=U.copy()
    for q in i.add:cv2.fillPoly(U,T(q),1)
    for q in i.sub:cv2.fillPoly(U,T(q),0)
    for q in i.seams:cv2.polylines(C,T(q+.5),False,1,int(LINE*.85*K))
    return U>0,(C>0)&(U>0),None
def picture(ink):
    """white over its own soft shadow, at full and at half size"""
    out=[]
    for d in(1,2):
        a=cv2.resize(ink.astype(np.float32),(W//d,H//d),interpolation=cv2.INTER_AREA);b=cv2.GaussianBlur(a,(0,0),1.4/d);sh=np.zeros_like(b);y,x=2//d,1//d;sh[y:,x:]=b[:H//d-y,:W//d-x]*.55;al=a+sh*(1-a);rgb=np.where(al>0,a/np.maximum(al,1e-6),0)*255
        out.append(np.dstack([rgb,rgb,rgb,al*255]).round().astype(np.uint8))
    return out
def icons(U,C):
    fill=U&~C;er=cv2.erode(fill.astype(np.uint8),cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(2*3*K+1,)*2))>0
    return picture(fill),picture(fill&~er),fill
def gun(n,w):
    """a unit icon from the weapon icon of photo_icons.py or gear_icons.py, w px wide"""
    p=getattr(photo_icons,n)() if hasattr(photo_icons,n) else getattr(gear_icons,'WP_'+n)(tip=False);y,x=np.where(p.m);z=w/((x.max()+1-x.min())/photo_cut.S);k=z*K/photo_cut.S;M=np.float32([[k,0,208*K-(x.min()+x.max()+1)/2*k],[0,k,214*K-(y.max()+1)*k]])
    f=lambda a:cv2.GaussianBlur(cv2.warpAffine(a.astype(np.float32),M,(W*K,H*K),flags=cv2.INTER_LINEAR),(0,0),.9*K)>.5
    return f(p.m),f(p.ink(LINE*.8/z,LINE*.5/z)),None
GUNS={'QLU11':344,'PF98T':302,'PF98':352,'HJ73D':262,'SPEAR_SHORTY':344}   # width, px
def make(n,w=2.6):
    if n in GUNS:return icons(*gun(n,GUNS[n])[:2])
    if n=='FHJ02':U,C,_=fhj(138)
    else:
        U,C,inner=hj(getattr(make_hj8,n),4 if n=='HJ8E' else 0,152 if n=='HJ8E' else 142);C=grow(C,w-1.6)&U
    return icons(U,C)
if __name__=='__main__':
    for n in sys.argv[2:] or('HJ8E','HJ8H','FHJ02',*GUNS):
        fill,outline,_=make(n)
        for state,levels in(('',fill),('_OUTLINE',outline)):
            for end,a in zip(('','_SMALL'),levels):Image.fromarray(a,'RGBA').save(f'{sys.argv[1]}/FA_PLA_INF_WPN_{n}{state}{end}.png',optimize=True)
