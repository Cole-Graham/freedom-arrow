"""fat2png.py TANK : the sheets of in/<armory>* and in/<battle>* as PNG (top row first) in TANK/png. Run with rigging-prep/.venv"""
import sys,json,os,glob,struct;from PIL import Image;import texture2ddecoder as D
H=os.path.dirname(os.path.abspath(__file__))+'/';K=sys.argv[1];C=json.load(open(H+f'tanks/{K}.json'));O=H+K+'/png/';os.makedirs(O,exist_ok=True)
import numpy as np
for f in sorted(glob.glob(H+'../in/'+C['armory']+'_tex*.fat')+glob.glob(H+'../in/'+C['battle']+'_tex*.fat')):
    if '@' in f:continue
    b=open(f,'rb').read();w,h,fmt,mips,lin,n=struct.unpack('<6i',b[4:28]);d=b[28:28+n]
    if fmt in(28,29):d=D.unpack_unity_crunch(d)
    q={25:D.decode_bc7,27:D.decode_bc5,28:D.decode_bc1,10:D.decode_bc1,29:D.decode_bc3,12:D.decode_bc3}[fmt](d,w,h);im=Image.frombytes('RGBA',(w,h),q,'raw','BGRA').transpose(Image.FLIP_TOP_BOTTOM)
    if f.endswith('_n.fat'):
        a=np.array(im).astype('f4')/127.5-1;x,y=(a[...,3],a[...,1]) if fmt in(29,12) and a[...,0].min()>.99 else (a[...,0],a[...,1]);z=np.sqrt(np.clip(1-x*x-y*y,0,1));im=Image.fromarray(np.clip((np.stack([x,y,z],-1)+1)*127.5+.5,0,255).astype('u1'))
    elif not f.endswith('_mask.fat'):im=im.convert('RGB')
    im.save(O+os.path.basename(f)[:-4]+'.png');print(os.path.basename(f),w,h,fmt,'mean',np.array(im).reshape(-1,len(im.getbands())).mean(0).round(1).tolist())
