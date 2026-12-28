import numpy as np
from PIL import Image,ImageFilter
D='/home/sam/tars/work/ba-dev/replicas/codex/work/virgil-sas-wt/mod/source/runtime-qa/icons/'
bl=lambda q,r:np.asarray(Image.fromarray(np.clip(q,0,255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(r))).astype(np.float32)
a=np.asarray(Image.open(D+'FA_FOC_1248-Portrait.jpg').convert('RGB').resize((816,548),Image.LANCZOS)).astype(np.float32)
m=np.asarray(Image.open(D+'FA_FOC_1248-Portrait.mask.png').convert('L').resize((816,548)).point(lambda v:255 if v>10 else 0).filter(ImageFilter.MaxFilter(11)))>0
s=m.copy()
for d in range(1,27): s[d:]|=m[:-d]
b=s.copy()
for d in range(1,31): s[:,:-d]|=b[:,d:]; s[:,d:]|=b[:,:-d]
ant=np.zeros_like(s)
for x0,x1 in ((495,512),(568,585)): ant[85:280,x0:x1]=True
p=a.copy(); xs=np.arange(816)
for y in range(548):                                          # antennas: straight across, the wall and floor there are smooth
    k=~ant[y]
    for c in range(3): p[y,ant[y],c]=np.interp(xs[ant[y]],xs[k],a[y,k,c])
q=p.copy(); ys=np.arange(548)
low=bl(p,7); A=np.zeros_like(p);B=np.zeros_like(p);wa=np.zeros((548,816,1));wb=np.zeros((548,816,1))
for y in range(548):
    k=~s[y]
    if s[y].any():
        for c in range(3): A[y,:,c]=np.interp(xs,xs[k],low[y,k,c])
        dist=np.minimum.accumulate(np.where(k,0,1e9)); L=np.maximum.accumulate(np.where(k,xs,-1)); R=np.minimum.accumulate(np.where(k,xs,9999)[::-1])[::-1]; wa[y,:,0]=1/(1+np.minimum(xs-L,R-xs))
for x in range(816):
    k=~s[:,x]
    if s[:,x].any():
        for c in range(3): B[:,x,c]=np.interp(ys,ys[k],low[k,x,c])
        L=np.maximum.accumulate(np.where(k,ys,-1)); R=np.minimum.accumulate(np.where(k,ys,9999)[::-1])[::-1]; wb[:,x,0]=1/(1+np.minimum(ys-L,R-ys))
sm=bl((A*wa+B*wb)/np.maximum(wa+wb,1e-6),10); hi=p-bl(p,6); src=hi[438:544]                 # floor grain: the clean band at the bottom, mirrored upward
tex=np.concatenate([src[::-1],src]*3)[:548]; f=sm+tex*.85
w=np.asarray(Image.fromarray((s*255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(6))).astype(np.float32)[...,None]/255
Image.fromarray(np.clip(p*(1-w)+f*w,0,255).astype(np.uint8)).save('foc_ground.png')
# aircraft: the game's own empty jet hangar, toned like focolate's J-10C card
j=np.asarray(Image.open('plate_jet.png').convert('RGB').resize((816,548))).astype(np.float32); r=np.asarray(Image.open(D+'FA_FOC_917-Portrait.jpg').convert('RGB').resize((816,548))).astype(np.float32); mm=np.asarray(Image.open(D+'FA_FOC_917-Portrait.mask.png').convert('L').resize((816,548)).filter(ImageFilter.MaxFilter(61)))<10
for c in range(3):
    for y0,y1 in ((0,548),):
        jm,js=j[...,c][mm].mean(),j[...,c][mm].std(); rm,rs=r[...,c][mm].mean(),r[...,c][mm].std(); j[...,c]=(j[...,c]-jm)*min(1.3,rs/js)+rm


# aircraft: focolate's J-36 card, the floor band under the wing and its shadow rebuilt from the floor above and below
a=np.asarray(Image.open(D+'FA_FOC_929-Portrait.jpg').convert('RGB').resize((816,548),Image.LANCZOS)).astype(np.float32)
m=np.asarray(Image.open(D+'FA_FOC_929-Portrait.mask.png').convert('L').resize((816,548)).point(lambda v:255 if v>10 else 0).filter(ImageFilter.MaxFilter(17)))>0
s=m.copy()
for d in range(1,42): s[d:]|=m[:-d]
s[255:385,0:816]=True
B=a.copy()
low=bl(a,9)
for x in range(816):
    k=~s[:,x]
    for c in range(3): B[:,x,c]=np.interp(ys,ys[k],low[k,x,c])
hi=a-bl(a,6); src=hi[410:544]; tex=np.concatenate([src[::-1],src]*3)[:548]; f=bl(B,12)+tex*.85
w=np.asarray(Image.fromarray((s*255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(7))).astype(np.float32)[...,None]/255
Image.fromarray(np.clip(a*(1-w)+f*w,0,255).astype(np.uint8)).save('foc_air.png')
