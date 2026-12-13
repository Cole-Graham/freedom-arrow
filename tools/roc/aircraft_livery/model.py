"""Load an extracted vanilla prefab as world-space triangles of the paint material (LOD0 or a given mesh name)."""
import json,numpy as np,os
H=os.path.dirname(os.path.abspath(__file__))+'/..'
def q2m(q):
    x,y,z,w=q;return np.array([[1-2*(y*y+z*z),2*(x*y-z*w),2*(x*z+y*w)],[2*(x*y+z*w),1-2*(x*x+z*z),2*(y*z-x*w)],[2*(x*z-y*w),2*(y*z+x*w),1-2*(x*x+y*y)]])
def load(prefab,paint,mesh_names=None):
    S=json.load(open(f'{H}/vanilla/{prefab}/scene.json'));N=S['nodes'];W=[None]*len(N)
    for i,n in enumerate(N):
        M=np.eye(4);M[:3,:3]=q2m(n['rot'])*np.array(n['scale']);M[:3,3]=n['pos']
        W[i]=M if n['parent']<0 else W[n['parent']]@M
    V=[];UV=[];F=[];NN=[];off=0;used=[]
    for i,n in enumerate(N):
        if 'mesh' not in n or paint not in (n.get('materials') or []):continue
        if mesh_names and n['mesh_name'] not in mesh_names:continue
        if not mesh_names and n['mesh_name'][:3] in ('02_','03_'):continue
        d=np.load(f'{H}/vanilla/{prefab}/mesh/{n["mesh"]}');v=d['v'].astype(np.float64)
        if n.get('renderer')=='SkinnedMeshRenderer' and 'bp' in d and 'bi' in d:
            bones=[W[b] if b>=0 else np.eye(4) for b in n['bones']];bp=d['bp']
            S4=np.stack([bones[k]@bp[k] for k in range(min(len(bones),len(bp)))])
            bi=d['bi'].reshape(len(v),-1);bw=d['bw'].reshape(len(v),-1);vh=np.c_[v,np.ones(len(v))];acc=np.zeros((len(v),3))
            for c in range(bi.shape[1]):acc+=bw[:,c:c+1]*np.einsum('nij,nj->ni',S4[np.clip(bi[:,c],0,len(S4)-1)],vh)[:,:3]
            vw=acc
        else:vw=(W[i]@np.c_[v,np.ones(len(v))].T).T[:,:3]
        k=n['materials'].index(paint);f=d['f%d'%k]
        V.append(vw);UV.append(d['uv']);F.append(f.reshape(-1,3)+off);off+=len(v);used.append(n['mesh_name'])
    V=np.concatenate(V);UV=np.concatenate(UV);F=np.concatenate(F)
    a,b,c=V[F[:,0]],V[F[:,1]],V[F[:,2]];fn=np.cross(b-a,c-a);ar=np.linalg.norm(fn,axis=1);fn=fn/np.maximum(ar,1e-12)[:,None]
    return dict(V=V,UV=UV,F=F,FN=fn,area=ar/2,used=used)
