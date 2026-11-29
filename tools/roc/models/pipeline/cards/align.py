"""align.py CARD BASIC -> best (scale, dx, dy) mapping the _BASIC sprite onto the card (min mean |L| difference over the sprite's opaque pixels)."""
import numpy as np,sys
from PIL import Image
def find(card,basic):
    M=np.asarray(Image.open(card).convert('L')).astype(np.float32)
    B=Image.open(basic).convert('RGBA');best=None
    for s in np.arange(0.86,1.15,0.02):
        b=B.resize((round(B.width*s),round(B.height*s)),Image.LANCZOS);A=np.asarray(b)[...,3];G=np.asarray(b.convert('L')).astype(np.float32)
        yy,xx=np.nonzero(A>250);
        if len(yy)>6000: k=np.linspace(0,len(yy)-1,6000).astype(int);yy,xx=yy[k],xx[k]
        g=G[yy,xx]
        for dy in range(-80,81,2):
            for dx in range(-80,81,2):
                y2,x2=yy+dy-round((B.height*s-B.height)/2),xx+dx-round((B.width*s-B.width)/2);ok=(y2>=0)&(y2<M.shape[0])&(x2>=0)&(x2<M.shape[1])
                if ok.sum()<len(yy)*0.9:continue
                e=np.abs(M[y2[ok],x2[ok]]-g[ok]).mean()
                if best is None or e<best[0]:best=(float(e),round(float(s),2),dx,dy)
    return best
if __name__=='__main__':print(find(sys.argv[1],sys.argv[2]))
