import json,sys,os,numpy as np
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from measure import fam,vanilla
S='/home/sam/tars/work/ba-dev/replicas/codex/work/build-inputs/roc-stage/UserData/FAModels/'
M=json.load(open('roc-models.snapshot.json'))
AIR=['ROC F-16V','ROC F-5F','ROC UH-60M','ROC AH-64E','ROC F-CK-1','ROC C-130HE','ROC Chung Hsiang II','ROC F-16A','ROC Mirage 2000-5','ROC AH-1W','ROC EC225','ROC F-CK-1 A MLU']
def d(p):
    mn=p.min(0);mx=p.max(0);return dict(L=float(mx[2]-mn[2]),W=float(mx[0]-mn[0]),H=float(mx[1]-mn[1]),x=[float(mn[0]),float(mx[0])],z=[float(mn[2]),float(mx[2])])
out={}
for n in ['US_AH64E','US_UH60M','US_AH-1W Super_Cobra','US_F16block52','US_F16block70','US_C130_SuperHercules','US_MQ9','RU_Forpost']:
    p,_=vanilla(n);r=d(p);out['VAN '+n]=r;print('%-34s L %.2f  span/rotor(x) %.2f  H %.2f'%(n,r['L'],r['W'],r['H']))
for k in AIR:
    e=M[k];sc=e.get('scale',1.0)
    for role in ('file','battle'):
        r=d(fam(S+e[role],sc));r.update(file=e[role],scale=sc);out[k+' |'+role]=r
        print('%-34s %-6s x%.3f L %.2f  span/rotor(x) %.2f  H %.2f  %s'%(k,role,sc,r['L'],r['W'],r['H'],e[role]))
json.dump(out,open('air-dims.json','w'),indent=1)
