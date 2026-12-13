"""One before/after sheet per changed unit: side + top view, grey = before, blue = after, same scale, 1 m grid, model origin shared."""
import sys,json,os,numpy as np;sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from measure import fam,dims
from PIL import Image,ImageDraw,ImageFont
S='/home/sam/tars/work/ba-dev/replicas/codex/work/build-inputs/roc-stage/UserData/FAModels/';F='fixed/UserData/FAModels/'
M=json.load(open('roc-models.snapshot.json'))
FT=ImageFont.truetype('/run/current-system/sw/share/fonts/truetype/DejaVuSans.ttf',15);FB=ImageFont.truetype('/run/current-system/sw/share/fonts/truetype/DejaVuSans-Bold.ttf',18)
PX=40;GREY=(150,150,150);BLUE=(25,85,200)
def view(pb,pa,u,v,lab_u,lab_v):
    P=np.concatenate([pb,pa]);umin,umax=np.floor(P[:,u].min())-1,np.ceil(P[:,u].max())+1;vmin,vmax=np.floor(P[:,v].min())-0.5,np.ceil(P[:,v].max())+0.5
    W=int((umax-umin)*PX)+50;H=int((vmax-vmin)*PX)+40;im=Image.new('RGB',(W,H),(255,255,255));d=ImageDraw.Draw(im)
    X=lambda x:int(40+(x-umin)*PX);Y=lambda y:int(H-25-(y-vmin)*PX)
    for g in range(int(umin),int(umax)+1):
        d.line([X(g),Y(vmin),X(g),Y(vmax)],fill=(225,225,225) if g%5 else (180,180,180))
        if g%2==0:d.text((X(g)-6,H-22),str(g),fill=(90,90,90),font=FT)
    for g in range(int(vmin),int(vmax)+1):
        d.line([X(umin),Y(g),X(umax),Y(g)],fill=(225,225,225) if g%5 else (180,180,180));d.text((4,Y(g)-8),str(g),fill=(90,90,90),font=FT)
    a=np.zeros((H,W,3),np.uint8);a[:]=np.array(im)
    for p,c in ((pb,GREY),(pa,BLUE)):
        xs=np.clip([X(x) for x in p[:,u]],0,W-1);ys=np.clip([Y(y) for y in p[:,v]],0,H-1);a[ys,xs]=c
    im=Image.fromarray(a);d=ImageDraw.Draw(im);d.text((W-260,2),'grid 1 m, axes in metres',fill=(90,90,90),font=FT);return im
def sheet(unit,rows,out,note=''):
    tiles=[]
    for lab,f,sc in rows:
        pb=fam(S+f,sc);pa=fam((F if os.path.exists(F+f) else S)+f,sc);b=dims(pb);a=dims(pa)
        side=view(pb,pa,2,1,'length','height');top=view(pb,pa,2,0,'length','width')
        t=Image.new('RGB',(side.width+top.width+20,max(side.height,top.height)+52),(255,255,255));d=ImageDraw.Draw(t)
        d.text((6,4),'%s   (%s)'%(lab,f),fill=(0,0,0),font=FT)
        d.text((6,26),'before %.2f x %.2f m'%(b['L_all'],b['W_body']),fill=(110,110,110),font=FT);d.text((230,26),'after %.2f x %.2f m (length x width)'%(a['L_all'],a['W_body']),fill=BLUE,font=FT)
        t.paste(side,(0,50));t.paste(top,(side.width+20,50));d.text((side.width//2-40,50),'side',fill=(0,0,0),font=FT);d.text((side.width+20+top.width//2-30,50),'top',fill=(0,0,0),font=FT);tiles.append(t)
    W=max(t.width for t in tiles);H=sum(t.height+10 for t in tiles)+60
    s=Image.new('RGB',(W,H),(255,255,255));d=ImageDraw.Draw(s);d.text((8,6),unit+' - grey = before, blue = after, 1 m grid',fill=(0,0,0),font=FB);d.text((8,32),note,fill=(60,60,60),font=FT);y=60
    for t in tiles:s.paste(t,(0,y));y+=t.height+10
    s.save(out);print(out,s.size)
U=[('CM-11 Brave Tiger',[('Armory','m_roc_cm11_static.fam',1),('Battle','m_roc_cm11_lo_static.fam',1),('ERA option, battle','m_roc_cm11era_lo_static.fam',1)],'Width only x0.953 (real 3.63 m). ERA option Armory file and LODs l1/l2 get the same factor.'),
   ('M110A2',[('Armory = battle','m_roc_m110a2_lo_static.fam',1)],'Width only x0.958 (real 3.15 m). Armory file and LODs same factor.'),
   ('CM-32 / CM-33 / CM-34 (+AACV)',[('CM-32 battle','m_roc_cm32_lo_static.fam',1),('CM-33 battle','m_roc_cm33_lo_static.fam',1),('CM-34 / AACV battle','m_roc_cm34_lo_static.fam',1)],'Width only x0.922 (real 2.70 m). Armory files and LODs same factor.'),
   ('MTWV',[('Armory = battle','m_roc_mtwv_lo_static.fam',1)],'Width only x0.841 (2.42 m, low-confidence source). Armory file and LODs same factor.'),
   ('Thunderbolt-2000',[('Armory = battle','m_roc_tb2000_lo_static.fam',1)],'Length x0.920 (MAN TGS 8x8 9.57 m), width x0.938 (2.55 m). Dust point -> [0.891, 0.276, 3.129].'),
   ('Cheetah 105',[('Armory = battle','m_roc_cheetah105_lo_static.fam',1)],'Length/height x0.918, width x0.869: CM-32 hull 6.97 x 2.70 m.'),
   ('Kung Feng VI',[('Battle','m_roc_kf6_lo_static.fam',1),('Armory','m_roc_kf6_static.fam',1),('v2 Armory','m_roc_kf6v2_static.fam',1)],'M813 truck 8.10 x 2.49 m. Battle/Armory: length x1.066, width x0.979. v2 Armory x1.209.'),
   ('Land Sword II',[('Battle','m_roc_lsw2_lo_static.fam',1),('Armory','m_roc_lsw2v2_static.fam',1)],'MAN TGM 4x4 8.42 x 2.49 m. Battle x0.823 to the Armory length, width 2.49.'),
   ('Tien Kung III',[('Battle','m_roc_tk3_lo_static.fam',1),('Armory','m_roc_tk3_static.fam',1),('v2 Armory','m_roc_tk3v2_static.fam',1)],'Length = vanilla Patriot 16.09 m, width 2.50 m (Actros).'),
   ('Hsiung Feng IIE',[('Battle','m_roc_hf2e_lo_static.fam',1),('Armory','m_roc_hf2ev2_static.fam',1)],'Battle length kept (Patriot 16.09 m), width 2.49 m (DAF). Armory grown to 16.00 m.')]
for i,(u,rows,note) in enumerate(U):sheet(u,rows,'compare/%02d-%s.png'%(i+1,u.split()[0].replace('/','')),note)
