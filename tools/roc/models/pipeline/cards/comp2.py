"""comp2.py NAME [K X Y PLATE] - card set from g/NAME.png (+ g/NAME_basic.png): render scaled by K, pasted at (X,Y) on PLATE. Ground default = one fixed
camera + K/X/Y calibrated on the M41D (8.12 m in game -> 374 px, like the vanilla M1A2 SEP v3 card: 9.77 m -> ~450 px)."""
import sys,os
from PIL import Image
n=sys.argv[1];K=float(sys.argv[2]) if len(sys.argv)>2 else 0.377;X=int(sys.argv[3]) if len(sys.argv)>3 else 98;Y=int(sys.argv[4]) if len(sys.argv)>4 else 36
PL=sys.argv[5] if len(sys.argv)>5 else 'plate_ground.png'
FIT=os.environ.get('FIT')   # 'W,CX,BY': scale the vehicle's bbox to W px wide, bottom-centre at (CX,BY) (aircraft, framed like their vanilla parent card)
if FIT:
    W_,CX_,BY_=[float(x) for x in FIT.split(',')]
    bb=Image.open(f'g/{n}_basic.png').getchannel('A').point(lambda a:255 if a>128 else 0).getbbox()
    K=W_/(bb[2]-bb[0]);X=round(CX_-K*(bb[0]+bb[2])/2);Y=round(BY_-K*bb[3]);print(n,'fit K',round(K,4),'X',X,'Y',Y)
HOV=Image.open('Texture2D_M1A2_SEP_V3_HOVER.png').getchannel('A')
def lay(f,base):
    v=Image.open(f).convert('RGBA');v=v.resize((round(v.width*K),round(v.height*K)),Image.LANCZOS);base.alpha_composite(v,(X,Y));return base
SH=float(os.environ.get('SHADOW','1.0'))
full=Image.open(f'g/{n}.png').convert('RGBA');veh=Image.open(f'g/{n}_basic.png').convert('RGBA')
from PIL import ImageChops
sa=ImageChops.subtract(full.getchannel('A'),veh.getchannel('A')).point(lambda a:int(a*SH))   # catcher shadow only, softened
shadow=Image.new('RGBA',full.size,(0,0,0,0));shadow.putalpha(sa)
WD=float(os.environ.get('WIDE','1'))
if not FIT: X=round(X-1632*(WD-1)/2*K);Y=round(Y-1096*(WD-1)/2*K)   # wide frames: keep the frame centre where the normal frame's centre goes
def put(im,base):
    im=im.resize((round(im.width*K),round(im.height*K)),Image.LANCZOS);base.alpha_composite(im,(X,Y));return base
card=Image.open(PL).convert('RGBA').crop((0,0,816,548));put(shadow,card);put(veh,card)
os.makedirs('out',exist_ok=True)
card.save(f'out/{n}.png');h=card.copy();h.putalpha(HOV);h.save(f'out/{n}_HOVER.png')
if os.path.exists(f'g/{n}_basic.png'):lay(f'g/{n}_basic.png',Image.new('RGBA',(816,548),(0,0,0,0))).save(f'out/{n}_BASIC.png')
print(n,'ok')
