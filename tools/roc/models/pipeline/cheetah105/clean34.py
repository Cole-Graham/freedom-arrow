"""Cheetah 105: clean the 10 Dec CM-34 finish (Shawn1989 11 Dec 01:51 #roc: "Fix the strange spots and shadow on the hull and turret").
Cause: match34.py drove metal/smoothness half from paint lightness, stretched the look5 bake AO (with its sampling specks) to the CM-34 spread,
and added a detail normal from paint lightness, which tilted whole panels. Here, per own sheet:
- AO G: look5 AO, 5 px median (removes bake specks), then a light stretch only (darkest 150); no paint input.
- metal R / smoothness A: the 10 Dec values, blurred over 9 px and half contrast, so no specks or blotches; mean kept (the CM-34-matched shine stays).
- normal: the look5 normal (no paint-lightness detail)."""
import sys,os,numpy as np
from PIL import Image,ImageFilter
Image.MAX_IMAGE_PIXELS=None
W='/home/sam/tars/work/ba-dev/replicas/codex/work';L=W+'/look5/cheetah105/png/';P=W+'/cheetah105-model-1209/pbr34/';O=sys.argv[1];os.makedirs(O,exist_ok=True)
for k in ('tex0','tex1','tex2','tex9','tex12'):
    T=f'm_roc_cheetah105_static_{k}'
    new=Image.open(P+T+'_mask.png').convert('RGBA');w,h=new.size
    old=Image.open(L+T+'_mask.png').convert('RGBA')
    if old.size!=new.size:old=old.resize(new.size,Image.LANCZOS)
    r,_,_,a=new.split();g=old.split()[1].filter(ImageFilter.MedianFilter(5))
    ga=np.asarray(g).astype(float);ga=255-(255-ga)*0.41   # 0 -> 150
    soft=lambda c:Image.fromarray((lambda x:(x.mean()+0.5*(x-x.mean())).round().clip(0,255).astype(np.uint8))(np.asarray(c.filter(ImageFilter.BoxBlur(4))).astype(float)))
    r=soft(r);a=soft(a)   # blur + half contrast: no blotches, same mean
    Image.merge('RGBA',(r,Image.fromarray(ga.round().astype(np.uint8)),Image.fromarray(np.zeros((h,w),np.uint8)) if False else new.split()[2],a)).save(f'{O}/{T}_mask.png')
    n=Image.open(L+T+'_n.png').convert('RGB')
    if n.size!=new.size:n=n.resize(new.size,Image.LANCZOS)
    n.save(f'{O}/{T}_n.png')
    print(k,'AO mean %.0f min %.0f'%(ga.mean(),ga.min()),'metal',np.asarray(r).mean().round(),'smooth',np.asarray(a).mean().round(),flush=True)
