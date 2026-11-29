"""Arsenal-only high-res sheets (Shawn 28 Nov 23:0x: "just specific sheets for the Arsenal model only, just for the 3 models"): Land Sword II,
Tien Kung III, Thunderbolt-2000 Armory sheets below 2048 px go to 2048 by detail transfer, not a plain upscale:
  hi = upscale(current sheet) + (original - original taken down to the current size and back up)
so the current weathering / tone / dust stay and the original 2048 px model texture (x/<slug>/pre-weather/tex_full_*, unweathered) adds back
its fine detail. Normal maps (_n) the same way from tex_full/<name>_n.png when present, else upscaled; masks upscaled.
Battle (_lo_) sheets are not touched (battle texture budget). Run last, after dust_jltv.py; current sheets backed up once to x/<slug>/pre-hires/.
usage: python arsenal_hires.py [SLUG ...] -> PNG list for conv.py"""
import sys,os,shutil,glob,numpy as np
from PIL import Image
V=os.path.dirname(os.path.abspath(__file__))+'/../veh';M=V+'/models';N=2048
SKIP={'m_roc_tb2000_static_tex0'}   # 256 px glass sheet (clear glass): no detail to gain
out=[]
for s in (sys.argv[1:] or ['lsw2','tk3','tb2000']):
    BK=f'{V}/x/{s}/pre-hires';os.makedirs(BK,exist_ok=True)
    for f in sorted(glob.glob(f'{M}/m_roc_{s}_static_tex[0-9].png')+glob.glob(f'{M}/m_roc_{s}_static_tex[0-9][0-9].png')):
        st=os.path.basename(f)[:-4]
        if st in SKIP:continue
        src=lambda n:f'{BK}/{n}' if os.path.exists(f'{BK}/{n}') else f'{M}/{n}'
        cur=Image.open(src(st+'.png'));w=cur.size[0]
        if w>=N:continue
        for suf in ('','_n','_mask'):
            n=st+suf+'.png'
            if not os.path.exists(f'{M}/{n}'):continue
            if not os.path.exists(f'{BK}/{n}'):shutil.copy(f'{M}/{n}',f'{BK}/{n}')
            c=Image.open(f'{BK}/{n}');mode=c.mode;c=c.convert('RGBA');a=np.asarray(c.resize((N,N),Image.LANCZOS),np.float32)
            orig={'':f'{V}/x/{s}/pre-weather/tex_full_{st}.png','_n':f'{M}/tex_full/{st}_n.png'}.get(suf)
            if orig and os.path.exists(orig):
                o=Image.open(orig).convert('RGBA').resize((N,N),Image.LANCZOS);oa=np.asarray(o,np.float32)
                low=np.asarray(o.resize(c.size,Image.LANCZOS).resize((N,N),Image.LANCZOS),np.float32)
                a[...,:3]+=(oa-low)[...,:3]
            Image.fromarray(np.clip(a,0,255).round().astype(np.uint8),'RGBA').convert(mode if mode in ('RGB','RGBA') else 'RGBA').save(f'{M}/{n}');out.append(n)
            print('HIRES',n,w,'->',N,'detail' if orig and os.path.exists(orig) else 'upscale',file=sys.stderr)
print('\n'.join(out))
