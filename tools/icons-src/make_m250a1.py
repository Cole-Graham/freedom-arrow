"""M250A1 of the Navy SEALs (Osama 1 Jan 2027 17:00: "same icon as the m250 but shorter barrel"): the game's own MG250 picture with 20 of the 24 pixels of bare barrel between suppressor and bipod taken out. Fill muzzle right, outline muzzle left, as every weapon icon of ours.
usage: make_m250a1.py FOLDER_WITH_fill_AND_outline OUT (the game's pictures: unitweaponicons bundle, not in the repo)"""
import sys,numpy as np
from PIL import Image
A,B=43,63
for src,e,flip in(('fill','',1),('outline','_OUTLINE',0)):
    a=np.asarray(Image.open(f'{sys.argv[1]}/{src}/MG250.png').convert('RGBA'));assert a.shape==(90,234,4);pad=np.zeros((90,(B-A)//2,4),'u1');o=np.concatenate([pad,a[:,:A],a[:,B:],pad],1);o=o[:,::-1] if flip else o
    i=Image.fromarray(np.ascontiguousarray(o));i.save(f'{sys.argv[2]}/FA_PLA_WP_M250A1{e}.png');p=np.asarray(i).astype('f4');p[...,:3]*=p[...,3:]/255;s=p.reshape(45,2,117,2,4).mean((1,3));k=s[...,3:]>0;s[...,:3]=np.where(k,s[...,:3]*255/np.maximum(s[...,3:],1e-3),0);Image.fromarray(np.clip(s+.5,0,255).astype('u1')).save(f'{sys.argv[2]}/FA_PLA_WP_M250A1{e}_SMALL.png')
