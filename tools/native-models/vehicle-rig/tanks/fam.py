"""read our .fam files and number the loose pieces. No Blender"""
import numpy as np,struct,os
def fam(f):
    d=open(f,'rb').read();o=4;assert d[:4]==b'FAM1'
    def I():
        nonlocal o;v=struct.unpack_from('<i',d,o)[0];o+=4;return v
    def S():
        nonlocal o;n=I();s=d[o:o+n].decode();o+=n;return s
    def F(n,k):
        nonlocal o;a=np.frombuffer(d,'<f4',n*k,o).reshape(n,k).astype(float);o+=4*n*k;return a
    R=[]
    for _ in range(I()):
        b=S()
        for _ in range(I()):
            t=S();c=F(1,4)[0];n=I();v=F(n,3);nr=F(n,3);uv=F(n,2);ni=I();ix=np.frombuffer(d,'<i4',ni,o).reshape(-1,3).astype(int);o+=4*ni;R.append(dict(bone=b,tex=t,col=c,v=v,n=nr,uv=uv,f=ix))
    assert o==len(d);return R
def comps(v,f,tol=4):
    """piece number per triangle; points at one place count as one"""
    _,q=np.unique(v.round(tol),axis=0,return_inverse=True);q=q.ravel();g=q[f];n=q.max()+1
    l=np.arange(n)
    while 1:
        m=l[g].min(1);r=l.copy()
        for k in range(3):np.minimum.at(r,g[:,k],m)
        r=r[r]
        if (r==l).all():return np.unique(l[g[:,0]],return_inverse=True)[1].ravel()
        l=r
def load(f,scale=1):
    """whole file as one mesh: v n uv, f, tex and group per triangle, piece per triangle (pieces never cross a group)"""
    R=fam(f);V=[];N=[];U=[];F=[];T=[];G=[];C=[];k=c0=0;tx=[];
    for i,s in enumerate(R):
        t=os.path.splitext(s['tex'])[0]
        if t not in tx:tx.append(t)
        v=s['v']*scale if scale!=1 else s['v'];c=comps(v,s['f']);V.append(v);N.append(s['n']);U.append(s['uv']);F.append(s['f']+k);T+=[tx.index(t)]*len(s['f']);G+=[i]*len(s['f']);C.append(c+c0);k+=len(s['v']);c0+=c.max()+1
    return dict(v=np.concatenate(V),n=np.concatenate(N),uv=np.concatenate(U),f=np.concatenate(F),tex=np.array(T),group=np.array(G),piece=np.concatenate(C),texn=tx,gname=[s['bone'] for s in R])
def boxes(m):
    n=m['piece'].max()+1;lo=np.full((n,3),9e9);hi=-lo
    for k in range(3):np.minimum.at(lo,m['piece'],m['v'][m['f'][:,k]]);np.maximum.at(hi,m['piece'],m['v'][m['f'][:,k]])
    return lo,hi,np.bincount(m['piece'],minlength=n)
