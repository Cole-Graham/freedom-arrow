import json,sys,os
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from measure import fam,dims
S='/home/sam/tars/work/ba-dev/replicas/codex/work/build-inputs/roc-stage/UserData/FAModels/'
M=json.load(open('roc-models.snapshot.json'))
SKIP={'ROC F-16V','ROC F-5F','ROC UH-60M','ROC AH-64E','ROC F-CK-1','ROC C-130HE','ROC Chung Hsiang II','ROC F-16A','ROC Mirage 2000-5','ROC AH-1W','ROC EC225','ROC F-CK-1 A MLU'}
out={}
for k,e in M.items():
    if k in SKIP:continue
    jobs=[('',e)]+[(' ['+v['options'][0]+']',v) for v in e.get('variants',[])]
    for tag,v in jobs:
        for role in ('file','battle'):
            f=v.get(role) or e.get(role)
            sc=e.get('scale',1.0)
            if not os.path.exists(S+f):print('MISSING',k,f);continue
            d=dims(fam(S+f,sc));d.update(file=f,scale=sc);out[k+tag+' |'+role]=d
            print('%-44s %-6s %-30s x%.3f L_all %.2f L_hull %.2f | W_all %.2f W_body %.2f | H_all %.2f H_body %.2f'%(k+tag,role,f,sc,d['L_all'],d['L_hull'],d['W_all'],d['W_body'],d['H_all'],d['H_body']),flush=True)
json.dump(out,open('roc-dims.json','w'),indent=1)
