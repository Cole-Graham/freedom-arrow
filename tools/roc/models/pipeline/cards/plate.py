"""plate.py CARD BASIC OUT [DOWN] [SIDE] [OFF] - hangar plate: remove the vanilla vehicle (its _BASIC alpha, which lines up with the card,
grown DOWN px below and SIDE px sideways for the floor shadow) by push-pull fill plus floor detail borrowed OFF px further down."""
import numpy as np,sys
from PIL import Image,ImageFilter
card,basic,out=sys.argv[1:4];DOWN,SIDE,OFF=[int(x) for x in (sys.argv[4:7]+['24','20','150'][len(sys.argv[4:7]):])]
img=np.asarray(Image.open(card).convert('RGB')).astype(np.float32)
from align import find
_,S,DX,DY=find(card,basic);print('align',S,DX,DY)
ba=Image.open(basic).getchannel('A').resize((round(816*S),round(img.shape[0]*S)),Image.LANCZOS);mk=Image.new('L',(816,img.shape[0]),0)
mk.paste(ba,(DX-round((816*S-816)/2),DY-round((img.shape[0]*S-img.shape[0])/2)))
m=np.asarray(mk.point(lambda v:255 if v>8 else 0).filter(ImageFilter.MaxFilter(7)))>0
sh=m.copy()
for dy in range(1,DOWN+1): sh[dy:]|=m[:-dy]
s0=sh.copy()
for dx in range(1,SIDE+1): sh[:,:-dx]|=s0[:,dx:]; sh[:,dx:]|=s0[:,:-dx]
hole=sh
def pushpull(im,known):
    if min(im.shape[:2])<=2:
        return np.broadcast_to(im[known].mean(0) if known.any() else im.reshape(-1,3).mean(0),im.shape).copy()
    H,W=im.shape[:2];h,w=(H+1)//2,(W+1)//2
    p=np.zeros((h*2,w*2,3),np.float32);kk=np.zeros((h*2,w*2),np.float32)
    p[:H,:W]=im*known[...,None];kk[:H,:W]=known
    ps=p.reshape(h,2,w,2,3).sum((1,3));ks=kk.reshape(h,2,w,2).sum((1,3))
    lo=pushpull(np.where(ks[...,None]>0,ps/np.maximum(ks,1e-6)[...,None],0),ks>0)
    up=np.asarray(Image.fromarray(np.clip(lo.repeat(2,0).repeat(2,1)[:H,:W],0,255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(1.5))).astype(np.float32)
    return np.where(known[...,None],im,up)
blur0=None
blur=lambda x,r:np.asarray(Image.fromarray(np.clip(x,0,255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(r))).astype(np.float32)
fill=img.copy()                                    # row-wise linear fill: each row keeps its own floor/wall tone
xs=np.arange(img.shape[1])
for y in range(img.shape[0]):
    k=~hole[y]
    if k.all() or not k.any(): continue
    for c in range(3): fill[y,:,c]=np.interp(xs,xs[k],img[y,k,c])
fill=np.where(hole[...,None],blur(fill,2),img)
det=(img-blur(img,6))*(~hole)[...,None]
src=np.roll(det,-OFF,0)
fill=np.where(hole[...,None],fill+src*0.9,img)
soft=np.asarray(Image.fromarray((hole*255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(4))).astype(np.float32)[...,None]/255
Image.fromarray(np.clip(img*(1-soft)+fill*soft,0,255).astype(np.uint8)).save(out);print(out,'hole px',int(hole.sum()))
