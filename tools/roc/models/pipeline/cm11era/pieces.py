import sys;sys.path.insert(0,'/home/sam/tars/work/ba-dev/replicas/codex/work/roc-20261125/tools');from famread import read_fam
import numpy as np
def pieces(s):
    P=np.array(s['pos']).reshape(-1,3);I=np.array(s['idx']).reshape(-1,3)
    # union by shared position (welded by rounding) to join split vertices
    key={};rep=np.zeros(len(P),int)
    for i,p in enumerate(np.round(P,4)):rep[i]=key.setdefault(tuple(p),i)
    par=list(range(len(P)))
    def f(a):
        while par[a]!=a:par[a]=par[par[a]];a=par[a]
        return a
    for a,b,c in rep[I]:
        ra,rb,rc=f(a),f(b),f(c);par[rb]=ra;par[f(rc)]=ra
    root=np.array([f(rep[i]) for i in range(len(P))]);tri_root=root[I[:,0]]
    out=[]
    for r in np.unique(tri_root):
        T=I[tri_root==r];V=P[np.unique(T)];out.append((V.min(0),V.max(0),len(T),T))
    return P,out
