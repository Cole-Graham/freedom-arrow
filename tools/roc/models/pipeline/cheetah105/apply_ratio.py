"""tex12 (V24 hull): carry the 1024 5-step bake to the 2048 sheets. effect = baked / source (per channel, from the Default colour), upscaled
bicubic and applied to the 2048 Default, Dust and Mosaic sheets; the 1024 raw mask is upscaled for mkmask.py."""
import numpy as np
from PIL import Image
T='m_roc_cheetah105_static_tex12'
src=np.asarray(Image.open(f'half/{T}.png').convert('RGB')).astype(np.float32);lk=np.asarray(Image.open(f'half/{T}_look.png').convert('RGB')).astype(np.float32)
r=np.clip((lk+2)/(src+2),0,2.5)
R=np.dstack([np.asarray(Image.fromarray(r[...,c].astype(np.float32),'F').resize((2048,2048),Image.BICUBIC)) for c in range(3)])
for s in ('','@Dust','@Mosaic'):
    im=Image.open(f'in/{T}{s}.png');a=np.asarray(im.convert('RGB')).astype(np.float32)
    o=np.clip((a+2)*R-2,0,255).astype(np.uint8);Image.fromarray(o).save(f'out/{T}{s}.png')
    print(s or 'Default','mean ratio %.3f'%R.mean(),'src %.1f -> %.1f'%(a.mean(),o.mean()))
m=Image.open(f'half/{T}_mraw.png');m.resize((2048,2048),Image.BICUBIC).save(f'mraw/{T}.png');print('mraw',m.mode,m.size)
