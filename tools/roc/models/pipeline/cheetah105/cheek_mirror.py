"""Cheetah 105: repair the bake streaks on the turret front cheeks (Shawn1989 11 Dec 08:2x #roc: "very strange shadow on both front side armor").
The turret sheet tex9 is laid out mirror-symmetric (left half = right half flipped; median difference 2-3 levels). The look5 bake left smooth
normal-map streaks on one side only: on the +x cheek plate (14 deg mean tilt; its Default/Dust colour baked 11-15 levels darker and its
smoothness 123 vs 147) and on the -x front plate beside the cheek. Where one side's low-frequency normal tilt is over 6 deg and 4 deg more
than its mirror texel, copy the mirror texel (normal with X flipped, mask, Default and Dust colour), feathered over 4 px.
Mosaic colour is kept (its camo is not symmetric and its cheek is not darker).
usage: cheek_mirror.py NORMAL.png MASK.png DEFAULT.png DUST.png OUTDIR"""
import sys,os,numpy as np
from PIL import Image,ImageFilter
Image.MAX_IMAGE_PIXELS=None
fn,fm,fc,fd,O=sys.argv[1:6];os.makedirs(O,exist_ok=True)
L=lambda p,m:np.asarray(Image.open(p).convert(m)).astype(np.float32)
n=L(fn,'RGB');h,w,_=n.shape
def lowtilt(n):
    b=[np.asarray(Image.fromarray(n[...,i].astype(np.uint8)).filter(ImageFilter.GaussianBlur(12))).astype(np.float32)/127.5-1 for i in (0,1)]
    return np.degrees(np.arcsin(np.clip(np.hypot(*b),0,1)))
t=lowtilt(n);tm=t[:,::-1]
band=np.zeros((h,w),bool);band[90:430,220:w-220]=True   # turret front (rows 90-430 of 1536), both cheeks
bad=band&(t>6)&(t-tm>4)
k=Image.fromarray((bad*255).astype(np.uint8)).filter(ImageFilter.MaxFilter(13)).filter(ImageFilter.GaussianBlur(4))
a=(np.asarray(k).astype(np.float32)/255)[...,None]
print('repaired texels %d (%.2f%% of sheet); left half %d, right half %d'%((a[...,0]>0.5).sum(),100*(a[...,0]>0.5).mean(),(a[:,:w//2,0]>0.5).sum(),(a[:,w//2:,0]>0.5).sum()))
nm=n[:,::-1].copy();nm[...,0]=255-nm[...,0]
mix=lambda x,y:np.clip(np.round(x*(1-a)+y*a),0,255).astype(np.uint8)
Image.fromarray(mix(n,nm)).save(f'{O}/'+os.path.basename(fn))
for p,mode in ((fm,'RGBA'),(fc,'RGBA'),(fd,'RGBA')):
    x=L(p,mode);Image.fromarray(mix(x,x[:,::-1])).save(f'{O}/'+os.path.basename(p))
t2=lowtilt(L(f'{O}/'+os.path.basename(fn),'RGB'))
print('max low-freq tilt in band before %.0f deg, after %.0f deg; texels over 8 deg before %d, after %d'%(t[band].max(),t2[band].max(),(t[band]>8).sum(),(t2[band]>8).sum()))
