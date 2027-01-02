"""blender -b --python label.py -- TANK : every loose piece of the match levels l0 l1 l2 gets the joint of the Armory piece it lies on. Writes TANK/lab_<level>.npz"""
import sys,os;sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from rc import *
C,O,IN=tank(args[0]);J=json.load(open(O+'joints.json'));Z=np.load(O+'parts.npz');names=[str(x) for x in Z['names']];SC=C.get('scale',1);LV=C.get('levels',{})
T=None
for tag,f in(('l0',C['battle']),('l1',C['battle']+'_l1'),('l2',C['battle']+'_l2')):
    if not os.path.exists(IN+f+'.fam') and tag in LV:print('LAB',tag,'skip (made by levels)');continue
    m=load(IN+f+'.fam',SC);V,F,c=m['v'],m['f'],m['piece']
    if tag=='l0' and f==C['armory']:
        B=Z['l'];np.savez(O+f'lab_{tag}.npz',v=V,n=m['n'],uv=m['uv'],f=F,tex=m['tex'],bone=B,names=np.array(names),texn=np.array(m['texn']));print('LAB',tag,len(F),{names[i]:int((B==i).sum()) for i in np.unique(B)},'from parts');continue
    if T is None:T=[BVHTree.FromPolygons(Z['v'].tolist(),Z['f'][Z['l']==i].tolist()) for i in range(len(names))]
    mid=V[F].mean(1);ar=np.linalg.norm(np.cross(V[F[:,1]]-V[F[:,0]],V[F[:,2]]-V[F[:,0]]),axis=1)+1e-9
    D=np.array([[(lambda d:9. if d is None else d)(t.find_nearest(p)[3]) for t in T] for p in mid.tolist()]);near=D.argmin(1);B=near.copy();split=0;far=0.
    for q in np.unique(c):
        i=np.where(c==q)[0];w=np.bincount(near[i],weights=ar[i],minlength=len(names));g=w.argmax();B[i]=g;far=max(far,float(np.median(D[i,g])))
        if w[g]/w.sum()<=.8 and w.sum()>.02:split+=1;print('LAB',tag,'piece of',len(i),'lies on several parts',{names[x]:round(float(w[x]/w.sum()),2) for x in np.argsort(-w)[:3]},'-> ',names[g],'box',V[F[i]].reshape(-1,3).min(0).round(2).tolist(),V[F[i]].reshape(-1,3).max(0).round(2).tolist())
    for q in np.unique(c):      # a track link beside a sprocket or idler is no part of the wheel: its middle lies outside the wheel's edge
        i=np.where(c==q)[0];b=names[B[i[0]]]
        if len(b)==5 and b[1]=='R' and b[0]+'_Track' in names:
            x=V[F[i]].reshape(-1,3);e=(x.min(0)+x.max(0))/2;h=J[b];t=names.index(b[0]+'_Track')
            if np.hypot(e[1]-h[1],e[2]-h[2])>.97*J[b+'_r'] and np.median(D[i,t])<.05:B[i]=t
    np.savez(O+f'lab_{tag}.npz',v=V,n=m['n'],uv=m['uv'],f=F,tex=m['tex'],bone=B,names=np.array(names),texn=np.array(m['texn']));print('LAB',tag,len(F),{names[i]:int((B==i).sum()) for i in np.unique(B)},'furthest %.3f'%far,'on several',split)
    miss=[b for i,b in enumerate(names) if not (B==i).any()]
    if miss:print('LAB',tag,'NOT THERE',miss)
print('LAB DONE')
