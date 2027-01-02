"""uvsame.py TANK : do the battle sheets of today fit the Armory layout? Correlation of every sheet with the Armory one, at 256 px"""
import sys,glob,os,struct,json,numpy as np
from PIL import Image
H=os.path.dirname(os.path.abspath(__file__))+'/';sys.path.insert(0,H)
import texture2ddecoder as td
def rd(f):
    b=open(f,'rb').read();w,h,fm,mi,li,n=struct.unpack('<6i',b[4:28]);d=b[28:]
    if fm in(28,29):d=td.unpack_unity_crunch(d);fm={28:10,29:12}[fm]
    a=dict([(10,td.decode_bc1),(12,td.decode_bc3),(25,td.decode_bc7),(27,td.decode_bc5)])[fm](d,w,h);return Image.frombytes('RGBA',(w,h),a,'raw','BGRA'),(w,h,struct.unpack('<i',b[12:16])[0],mi,li)
if __name__=='__main__':
    for t in sys.argv[1:]:
        C=json.load(open(H+f'tanks/{t}.json'));A=C['armory'];L=A.replace('_static','_lo_static')
        for f in sorted(glob.glob(H+f'../in/{A}_tex?.fat')):
            g=f.replace(A,L);r=[]
            for e in('','_n','_mask'):
                x,y=f[:-4]+e+'.fat',g[:-4]+e+'.fat'
                if os.path.exists(x) and os.path.exists(y):
                    (a,ha),(b,hb)=rd(x),rd(y);p,q=[np.asarray(i.resize((256,256)).convert('RGB'),float).ravel() for i in(a,b)];r.append(f'{e or "colour"} {ha[:3]}->{hb[:3]} {np.corrcoef(p,q)[0,1]:.3f} mean {p.mean():.0f}/{q.mean():.0f}')
            print(t,f.split('_')[-1],*r,sep=' | ')
