"""comp3.py slug [W CX BY PLATE]: our render on focolate's hangar, framed like his cards (vehicle W px wide, middle CX, lowest point BY)."""
import sys,os,json,numpy as np
from PIL import Image,ImageChops,ImageFilter,ImageEnhance
def make(n,W=590,CX=404,BY=418,plate='foc_ground.png',shadow=0.8,gain=1.0,gamma=1.0,sat=1.0,top=70):
    v=Image.open(f'g/{n}_basic.png').convert('RGBA'); f=Image.open(f'g/{n}.png').convert('RGBA') if os.path.exists(f'g/{n}.png') else v
    bb=v.getchannel('A').point(lambda a:255 if a>128 else 0).getbbox(); K=W/(bb[2]-bb[0])
    body=np.asarray(v.getchannel('A'))>128; cols=body.sum(1)>0.12*(bb[2]-bb[0]); t0=int(np.argmax(cols))      # top of the body, whip antennas left out
    if (bb[3]-t0)*K>BY-top: K=(BY-top)/(bb[3]-t0)
    X=round(CX-K*(bb[0]+bb[2])/2); Y=round(BY-K*bb[3]); z=(round(v.width*K),round(v.height*K))
    sh=ImageChops.subtract(f.getchannel('A'),v.getchannel('A')).resize(z,Image.LANCZOS).filter(ImageFilter.GaussianBlur(2.2)).point(lambda a:int(a*shadow))
    base=Image.open(os.path.join(os.path.dirname(os.path.abspath(__file__)),'plates',plate)).convert('RGBA'); s=Image.new('RGBA',z,(4,5,12,0)); s.putalpha(sh); L=Image.new('RGBA',base.size,(0,0,0,0)); L.paste(s,(X,Y)); base.alpha_composite(L)
    q=v.resize(z,Image.LANCZOS); a=q.getchannel('A'); c=np.asarray(q.convert('RGB')).astype(np.float32)/255; c=np.clip(c*gain,0,1)**gamma
    q=ImageEnhance.Color(Image.fromarray((c*255).astype(np.uint8))).enhance(sat).convert('RGBA'); q.putalpha(a)
    L=Image.new('RGBA',base.size,(0,0,0,0)); L.paste(q,(X,Y)); base.alpha_composite(L); m=Image.new('L',base.size,0); m.paste(a,(X,Y)); return base.convert('RGB'),m
if __name__=='__main__':
    im,m=make(sys.argv[1]); os.makedirs('out',exist_ok=True); im.save(f'out/{sys.argv[1]}.png')
