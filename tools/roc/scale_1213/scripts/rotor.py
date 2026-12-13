import json,sys,os,numpy as np
from PIL import Image,ImageDraw,ImageFont
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from measure import fam,vanilla
S='/home/sam/tars/work/ba-dev/replicas/codex/work/build-inputs/roc-stage/UserData/FAModels/'
M=json.load(open('roc-models.snapshot.json'));F=ImageFont.truetype('/run/current-system/sw/share/fonts/truetype/DejaVuSans.ttf',15)
def rotor(p):
    q=p[np.abs(p[:,0])>2.8]                     # outer blade parts only (fuselage, tail, stub wings are inside 2.8 m)
    if len(q)<50:return float('nan'),0.0,0.0
    best=None
    for zh in np.linspace(q[:,2].min()-3,q[:,2].max()+3,601):
        rr=np.hypot(q[:,0],q[:,2]-zh).max()
        if best is None or rr<best[0]:best=(rr,zh)
    return 2*best[0],best[1],float(np.median(q[:,1]))
items=[]
names=[('VAN US_AH64E',None),('VAN US_UH60M',None),('VAN US_AH-1W Super_Cobra',None),('ROC AH-64E','battle'),('ROC UH-60M','battle'),('ROC AH-1W','battle'),('ROC EC225','battle')]
res={}
for k,role in names:
    if k.startswith('VAN'):p,_=vanilla(k[4:])
    else:e=M[k];p=fam(S+e[role],e.get('scale',1.0))
    D,zh,yr=rotor(p);res[k]=dict(rotor=D,hub_z=zh,plane_y=yr,L=float(np.ptp(p[:,2])));print('%-28s rotor %.2f hub_z %.2f plane_y %.2f'%(k,D,zh,yr))
    PX=25;mn=p.min(0);mx=p.max(0);W=int((max(mx[2]-mn[2],D)+2)*PX);H=int((max(mx[0]-mn[0],D)+2)*PX)+25
    im=Image.new('RGB',(W,H),(250,250,250));dr=ImageDraw.Draw(im);cx=lambda z:int((z-mn[2]+1)*PX);cy=lambda x:int(25+(x+ (max(mx[0]-mn[0],D)+2)/2)*PX)
    a=np.zeros((H,W),bool);zs=np.clip([cx(z) for z in p[::3,2]],0,W-1);xs=np.clip([cy(x) for x in p[::3,0]],0,H-1);a[xs,zs]=True
    im.paste(Image.new('RGB',(W,H),(70,70,70)),mask=Image.fromarray((a*255).astype(np.uint8)))
    r=(D/2*PX if D==D else 0);dr.ellipse([cx(zh)-r,cy(0)-r,cx(zh)+r,cy(0)+r],outline=(220,30,30),width=2);dr.text((5,3),'%s | top view | red circle = measured rotor %.2f m'%(k.replace('VAN ','vanilla '),D),fill=(0,0,0),font=F)
    items.append(im)
json.dump(res,open('rotor.json','w'),indent=1)
Wt=max(i.width for i in items);s=Image.new('RGB',(Wt,sum(i.height for i in items)),(255,255,255));y=0
for i in items:s.paste(i,(0,y));y+=i.height
s.save('sheet-rotors.png');print(s.size)
