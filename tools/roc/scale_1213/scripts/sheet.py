"""Side-view silhouettes at one scale (PX px per metre) with the real length (red) and real height (blue) drawn as boxes.
Input: real.json {unit: {L, W, H}} and roc-models.snapshot.json. Output: sheet-*.png"""
import json,sys,os,numpy as np
from PIL import Image,ImageDraw,ImageFont
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from measure import fam,vanilla
S='/home/sam/tars/work/ba-dev/replicas/codex/work/build-inputs/roc-stage/UserData/FAModels/'
PX=40;R=json.load(open('real.json'));M=json.load(open('roc-models.snapshot.json'))
try:F=ImageFont.truetype('/run/current-system/sw/share/fonts/truetype/DejaVuSans.ttf',15)
except Exception:F=ImageFont.load_default()
def tile(pts,title,real):
    mn=pts.min(0);mx=pts.max(0);Lm=max(mx[2]-mn[2],real.get('L',0))+1.0;Hm=max(mx[1]-mn[1],real.get('H',0))+0.6
    W=int(Lm*PX)+20;H=int(Hm*PX)+40;im=Image.new('RGB',(W,H),(250,250,250));d=ImageDraw.Draw(im)
    x0=10+int(0.5*PX);base=H-10
    zs=((pts[:,2]-mn[2])*PX+x0).astype(int);ys=(base-(pts[:,1]-mn[1])*PX).astype(int)
    a=np.zeros((H,W),bool);ok=(zs>=0)&(zs<W)&(ys>=0)&(ys<H);a[ys[ok],zs[ok]]=True
    im.paste(Image.new('RGB',(W,H),(70,70,70)),mask=Image.fromarray((a*255).astype(np.uint8)))
    if real.get('L'):d.rectangle([x0,base-int(real.get('H',0)*PX),x0+int(real['L']*PX),base],outline=(220,30,30),width=2)
    d.text((10,5),title,fill=(0,0,0),font=F);return im
def sheet(items,out):
    tiles=[tile(p,t,r) for p,t,r in items];W=max(t.width for t in tiles);H=sum(t.height for t in tiles)
    s=Image.new('RGB',(W,H),(255,255,255));y=0
    for t in tiles:s.paste(t,(0,y));y+=t.height
    s.save(out);print(out,s.size)
if __name__=='__main__':
    items=[]
    for k,r in R.items():
        if k.startswith('VAN '):p,_=vanilla(k[4:]);items.append((p,'%s vanilla | red = real %.2f x %.2f m'%(k[4:],r['L'],r.get('H',0)),r));continue
        e=M[k.split(' [')[0]] if k.split(' [')[0] in M else None
        if not e:continue
        f=r.get('file') or e['battle'];p=fam(S+f,e.get('scale',1.0))
        items.append((p,(('%s | red = real %.2f x %.2f m'%(k[4:],r['L'],r['H'])) if r['L'] else '%s | no real spec'%k[4:]),r))
    n=int(sys.argv[1]) if len(sys.argv)>1 else 6
    for i in range(0,len(items),n):sheet(items[i:i+n],'sheet-%d.png'%(i//n+1))
