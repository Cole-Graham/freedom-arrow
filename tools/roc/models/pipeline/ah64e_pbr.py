"""ROC AH-64E shine map (Shawn1989 7 Dec: "AH-64E: too flat and a bit plastic"; 16:39 "matches the vanilla AH-64E").
The quality-1202 mask had one value everywhere (R metallic 0.10, A smoothness 0.30), so the whole airframe had the same plastic sheen.
Vanilla BA paints wear and grime into the albedo and reads as matte paint with worn edges. This builds the mask from our own colour sheet:
paint matte (smoothness ~0.30), grime and panel gaps rougher, bright worn chips smoother and part metallic, crevices (mask G = AO) rougher.
G (AO from texlayers.py) and B are kept. Writes OUT/m_roc_ah64e_static_tex0_mask.png (4096) and m_roc_ah64e_lo_static_tex0_mask.png (1024).
usage: ah64e_pbr.py OUT"""
import sys,os,numpy as np
from PIL import Image
Image.MAX_IMAGE_PIXELS=None
A='/home/sam/tars/work/ba-dev/replicas/codex/work/roc-quality-1202/asm/ah64e/m_roc_ah64e_static_tex0';out=sys.argv[1];os.makedirs(out,exist_ok=True)
def box(x,r):
    for ax in (0,1):
        c=np.cumsum(np.concatenate([np.take(x,range(-r-1,0),axis=ax,mode='wrap'),x,np.take(x,range(0,r),axis=ax,mode='wrap')],axis=ax),axis=ax)
        k=x.shape[ax];x=(np.take(c,range(2*r+1,2*r+1+k),axis=ax)-np.take(c,range(0,k),axis=ax))/(2*r+1)
    return x
c=np.asarray(Image.open(A+'.png').convert('RGB')).astype(np.float32)/255
m=np.asarray(Image.open(A+'_mask.png').convert('RGBA')).astype(np.float32)/255
L=c@np.float32([0.2126,0.7152,0.0722]);sat=c.max(2)-c.min(2)
loc=box(box(L,24),24);d=L-loc
wear=np.clip((d-0.035)/0.09,0,1)*np.clip(1-(sat-0.06)/0.12,0,1)   # bright, grey chips above the local paint
grime=np.clip((-d-0.025)/0.10,0,1)                                   # darker streaks and gaps below it
big=box(box(L,96),96);chalk=np.clip((big-np.median(big))/0.12,-1,1)  # broad light (sun-faded) areas are chalkier
ao=m[...,1]
R=0.03+0.47*wear
S=(0.33+0.20*wear-0.14*grime-0.05*chalk)*(0.55+0.45*ao)
m=m.copy();m[...,0]=np.clip(R,0,1);m[...,3]=np.clip(S,0.10,0.60)
print('metal mean %.3f  p95 %.3f | smooth mean %.3f p5 %.3f p95 %.3f | wear>0.5 %.1f%% grime>0.5 %.1f%%'%(m[...,0].mean(),np.percentile(m[...,0],95),m[...,3].mean(),np.percentile(m[...,3],5),np.percentile(m[...,3],95),100*(wear>0.5).mean(),100*(grime>0.5).mean()))
im=Image.fromarray((m*255).round().astype(np.uint8),'RGBA')
im.save(f'{out}/m_roc_ah64e_static_tex0_mask.png');im.resize((1024,1024),Image.LANCZOS).save(f'{out}/m_roc_ah64e_lo_static_tex0_mask.png')
