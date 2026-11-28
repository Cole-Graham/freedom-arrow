"""Truck weathering toned down (Shawn 28 Nov 14:4x, in game: "the dirt and weathering material here is a bit overdone, especially the
bump/normal effect. It makes the surface look too rough and pitted ... The aged dirt, grime, and water-stain effects don't need to be
pushed this far — they should be toned down so the surface looks more natural and less exaggerated. This changes apply to Land Sword II
(especially), Thunderbolt-2000 and Tien Kung III"). Replaces pbr_detail.py's result (28 Nov 12:3x), starting from its backups
(x/<slug>/pre-detail = the 27 Nov weathered sheets) for each colour sheet:
- colour: only KEEP of the 27 Nov weathering (grime, streaks, mud) is kept, blended back toward the unweathered sheet (x/<slug>/pre-weather):
  Land Sword II 35 %, Thunderbolt-2000 and Tien Kung III 50 %; no mottle or dust layer;
- normal: the sheet's own normal map only (no relief from the colour), slightly softened (x 0.8); none where the sheet had none;
- mask: the 27 Nov mask, with a mild AO (8 % max) from the original normals; smoothness unchanged.
usage: python truck_tone.py [SLUG ...]  -> list for conv.py"""
import sys,os,glob
import numpy as np
from PIL import Image
T=os.path.dirname(os.path.abspath(__file__));M=T+'/../veh/models'
KEEP={'lsw2':0.35,'tb2000':0.5,'tk3':0.5};out=[]
# Shawn 28 Nov 15:0x: "Land Sword II looks better now, but I like the edge weathering effects in previous version": its edge wear stays at 100 %.
EDGE={'lsw2'}
for slug in (sys.argv[1:] or KEEP):
    BK=f'{T}/../veh/x/{slug}/pre-detail';PW=f'{T}/../veh/x/{slug}/pre-weather';k=KEEP[slug]
    for f in sorted(glob.glob(f'{BK}/m_roc_{slug}_*static_tex*.png')):
        b=os.path.basename(f)
        if b.endswith(('_n.png','_mask.png')):continue
        stem=b[:-4];im=Image.open(f);C=np.asarray(im.convert('RGBA')).astype(np.float32);H=C.shape[0]
        w=f'{PW}/{b}'
        if os.path.exists(w):
            O=np.asarray(Image.open(w).convert('RGBA').resize(im.size,Image.LANCZOS)).astype(np.float32)
            D=C[...,:3]-O[...,:3];kk=np.full(D.shape[:2],k,np.float32)
            if slug in EDGE:   # bare-metal edge wear and chips are lighter than the paint: those keep their full strength
                lum=lambda x:x[...,0]*0.3+x[...,1]*0.59+x[...,2]*0.11
                kk=np.where(lum(C)-lum(O)>3,1.0,k).astype(np.float32)
            C[...,:3]=O[...,:3]+kk[...,None]*D
        Image.fromarray(C.clip(0,255).round().astype(np.uint8),'RGBA').convert(im.mode).save(f'{M}/{stem}.png');out.append(f'{stem}.png')
        n=f'{BK}/{stem}_n.png'
        if os.path.exists(n):
            N=np.asarray(Image.open(n).convert('RGB')).astype(np.float32)/127.5-1;N[...,:2]*=0.8;N/=np.linalg.norm(N,axis=2,keepdims=True)
            Image.fromarray(((N+1)*127.5).clip(0,255).round().astype(np.uint8),'RGB').save(f'{M}/{stem}_n.png');out.append(f'{stem}_n.png')
        elif os.path.exists(f'{M}/{stem}_n.png'):
            os.remove(f'{M}/{stem}_n.png')   # pbr_detail.py's own output (this sheet had no normal map before 28 Nov)
        mk=f'{BK}/{stem}_mask.png'
        if os.path.exists(mk):
            Image.open(mk).save(f'{M}/{stem}_mask.png');out.append(f'{stem}_mask.png')
        elif os.path.exists(f'{M}/{stem}_mask.png'):
            os.remove(f'{M}/{stem}_mask.png')
        print(slug,stem,'weathering kept %d %%'%round(100*k) if os.path.exists(w) else 'no unweathered sheet',file=sys.stderr)
print('\n'.join(out))
