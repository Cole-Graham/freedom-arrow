import sys;sys.path.insert(0,'/home/sam/tars/work/ba-dev/replicas/codex/work/roc-20261125/tools');from famread import read_fam;import numpy as np
def nn(B,A):
    k={tuple(x) for x in np.round(B,3)};return np.array([0.0 if tuple(x) in k else 1.0 for x in np.round(A,3)])
a=read_fam('conv/m_roc_cm11era_raw.fam');b=read_fam('../roc-20261125/stage/UserData/FAModels/m_roc_cm11_static.fam')
for bn,ss in a:
    for s in ss:
        p=np.array(s['pos']).reshape(-1,3);print(s['tex'],len(s['idx'])//3,p.min(0).round(3),p.max(0).round(3))
A=np.concatenate([np.array(s['pos']).reshape(-1,3) for _,ss in a for s in ss if 'tex0' not in s['tex']])
Bp=np.concatenate([np.array(s['pos']).reshape(-1,3) for _,ss in b for s in ss])
print('conv root bbox',A.min(0).round(3),A.max(0).round(3));print('stage bbox',Bp.min(0).round(3),Bp.max(0).round(3))
d=nn(Bp,A);print("verts not found in stage (1 mm grid):",int(d.sum()),"of",len(A))
