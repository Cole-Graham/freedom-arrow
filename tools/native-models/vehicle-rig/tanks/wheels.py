"""wheels.py TANK : only for a tank whose road wheels at level 2 are splinters (settings "wheels_l2": sides): every wheel of lab_l2 becomes a plain disc with a rim, its place and size from level 0, its paint from the nearest corners of level 0's wheel. Overwrites lab_l2.npz"""
import sys,json,numpy as np
k=sys.argv[1];C=json.load(open(f'tanks/{k}.json'));n=C['wheels_l2'];A=np.load(k+'/lab_l0.npz');D=dict(np.load(k+'/lab_l2.npz'));nm=[str(x) for x in A['names']];nd=[str(x) for x in D['names']];assert nm==nd
W=[i for i,x in enumerate(nm) if len(x)==5 and x[:2] in('LR','RR') and x[2:].isdigit()];keep=~np.isin(D['bone'],W);out={q:[D[q][D['f'][keep]].reshape(-1,D[q].shape[1])] for q in('v','n','uv')};tx=[D['tex'][keep]];bo=[D['bone'][keep]]
for b in W:
    F=A['f'][A['bone']==b];F=F[np.ptp(A['v'][F],axis=1).max(1)>0]
    if not len(F):continue
    p=A['v'][F].reshape(-1,3);u=A['uv'][F].reshape(-1,2);tt=np.repeat(A['tex'][A['bone']==b],3);lo,hi=p.min(0),p.max(0);c=(lo+hi)/2;R=(hi-lo)[1:].max()/2;out_=np.sign(c[0]);xo,xi=(hi[0],lo[0]) if out_>0 else (lo[0],hi[0]);a=np.linspace(0,2*np.pi,n,endpoint=False)+np.pi/n
    near=np.abs(p[:,0]-xo)<.45*(hi[0]-lo[0])
    def uv(q,m):
        i=np.where(m)[0];j=i[np.argmin(((p[i]-q)**2).sum(1))];return u[j],tt[j]
    ring=lambda x,r:np.c_[np.full(n,x),c[1]+r*np.cos(a),c[2]+r*np.sin(a)];o,m,i_=ring(xo,R),ring(xo-out_*.02,.6*R),ring(xi,R);cc=np.array([xo-out_*.05,c[1],c[2]]);T=[]
    for j in range(n):
        l=(j+1)%n;rad=lambda q:np.array([0,*(q[1:]-c[1:])])/R;ax=np.array([out_,0,0])
        T+=[([o[j],o[l],m[l]],[ax]*3),([o[j],m[l],m[j]],[ax]*3),([m[j],m[l],cc],[ax]*3),([o[j],i_[j],i_[l]],[rad(o[j]),rad(i_[j]),rad(i_[l])]),([o[j],i_[l],o[l]],[rad(o[j]),rad(i_[l]),rad(o[l])]),([i_[j],i_[l],np.array([xi,c[1],c[2]])],[-ax]*3)]
    V=[];N=[];U=[];X=[]
    for v,no in T:
        v,no=np.array(v),np.array(no)
        if np.cross(v[1]-v[0],v[2]-v[0])@no.mean(0)<0:v,no=v[::-1],no[::-1]
        face=abs(no[0][0])>.5;q=[uv(x,near if face and no[0][0]*out_>0 else np.ones(len(p),bool)) for x in v];g=max({z for _,z in q},key=lambda z:sum(y==z for _,y in q));uu=np.array([z for z,_ in q])
        if np.ptp(uu,axis=0).max()>.2 or len({z for _,z in q})>1 or not face:uu=np.repeat(next(z for z,y in q if y==g)[None],3,0)   # across two islands: one paint for the triangle
        V+=list(v);N+=list(no);U+=list(uu);X.append(g)
    out['v'].append(np.array(V));out['n'].append(np.array(N));out['uv'].append(np.array(U));tx.append(np.array(X));bo.append(np.full(len(X),b))
v,nn,uv_=[np.concatenate(out[q]) for q in('v','n','uv')];K=np.c_[v,nn,uv_].round(5);u,inv=np.unique(K,axis=0,return_inverse=True);was=len(D['f']);np.savez(k+'/lab_l2.npz',v=u[:,:3],n=u[:,3:6],uv=u[:,6:8],f=inv.ravel().reshape(-1,3),tex=np.concatenate(tx),bone=np.concatenate(bo),names=D['names'],texn=D['texn']);print('LEV wheels',len(W),'triangles',was,'->',len(inv.ravel())//3)
