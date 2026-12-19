import sys,json,os,numpy as np;sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from measure import fam
from PIL import Image,ImageDraw,ImageFont
S='/home/sam/tars/work/ba-dev/replicas/codex/work/build-inputs/roc-stage/UserData/FAModels/';F='fixed/UserData/FAModels/'
FT=ImageFont.truetype('/run/current-system/sw/share/fonts/truetype/DejaVuSans.ttf',14);PX=22
def img(p,ax,W,H,col,mnz):
    a=np.zeros((H,W),bool);mn=p.min(0);u=((p[:,2]-mnz)*PX+5).astype(int)
    v=(H-5-(p[:,1]-mn[1])*PX).astype(int) if ax==1 else (H//2+p[:,0]*PX).astype(int)
    ok=(u>=0)&(u<W)&(v>=0)&(v<H);a[v[ok],u[ok]]=True
    im=Image.new('RGB',(W,H),(250,250,250));im.paste(Image.new('RGB',(W,H),col),mask=Image.fromarray((a*255).astype(np.uint8)));return im
def row(title,ps,labels,cols,ax,ref=None):
    W=int(max(np.ptp(p[:,2]) for p in ps)*PX)+12+(0 if ref is None else 0);W=max(W,int((ref or 0)*PX)+12)
    H=int(max(np.ptp(p[:,ax]) for p in ps)*PX)+12
    r=Image.new('RGB',(len(ps)*(W+20),H+40),(255,255,255));d=ImageDraw.Draw(r);d.text((4,2),title,fill=(0,0,0),font=FT)
    for i,(p,l,c) in enumerate(zip(ps,labels,cols)):
        r.paste(img(p,ax,W,H,c,p.min(0)[2]),(i*(W+20),20));d.text((i*(W+20)+4,H+22),l,fill=c,font=FT)
        if ref:x0=i*(W+20)+5;d.line([x0,22,x0+int(ref*PX),22],fill=(220,30,30),width=3)
    return r
def stack(rows,out):
    W=max(r.width for r in rows);s=Image.new('RGB',(W,sum(r.height+6 for r in rows)),(255,255,255));y=0
    for r in rows:s.paste(r,(0,y));y+=r.height+6
    s.save(out);print(out,s.size)
G,B=(110,110,110),(30,90,170)
rows=[]
for name,arm,bat,ref in [('Tien Kung III','m_roc_tk3v2_static.fam','m_roc_tk3_lo_static.fam',16.09),('Hsiung Feng IIE','m_roc_hf2ev2_static.fam','m_roc_hf2e_lo_static.fam',16.09),('Land Sword II','m_roc_lsw2v2_static.fam','m_roc_lsw2_lo_static.fam',8.42),('Kung Feng VI','m_roc_kf6v2_static.fam','m_roc_kf6_lo_static.fam',8.10),('Thunderbolt-2000','m_roc_tb2000_static.fam','m_roc_tb2000_lo_static.fam',9.57),('Cheetah 105','m_roc_cheetah105_static.fam','m_roc_cheetah105_lo_static.fam',None)]:
    pb=fam(S+bat);pa=fam(F+arm);pc=fam(F+bat)
    rows.append(row(name+' side view (red line = target %s m)'%ref if ref else name+' side view',[pb,pa,pc],['battle before %.2f m'%np.ptp(pb[:,2]),'Armory after %.2f m'%np.ptp(pa[:,2]),'battle after %.2f m'%np.ptp(pc[:,2])],[G,B,B],1,ref))
stack(rows,'fix2-side.png')
rows=[]
for name,f in [('Tien Kung III','m_roc_tk3_lo_static.fam'),('Hsiung Feng IIE','m_roc_hf2e_lo_static.fam'),('Land Sword II','m_roc_lsw2_lo_static.fam'),('Cheetah 105','m_roc_cheetah105_lo_static.fam')]:
    a=fam(S+f);b=fam(F+f);rows.append(row(name+' top view',[a,b],['before %.2f m wide'%np.ptp(a[:,0]),'after %.2f m wide'%np.ptp(b[:,0])],[G,B],0))
stack(rows,'fix2-top.png')
