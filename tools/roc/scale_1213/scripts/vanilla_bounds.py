"""Read only the named vanilla prefabs from the units bundle and dump every renderer's world-space vertices (LOD info, active flag, names).
Output: ../vanilla/<prefab>.npz (one array per renderer) + ../vanilla/<prefab>.json (renderer list). No textures, no materials."""
import sys,os,json,glob,time
import numpy as np
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from lazybundle import open_bundle
from UnityPy.helpers.MeshHelper import MeshHandler
B=glob.glob('/home/sam/tars/work/ba-dev/game/BrokenArrow_Data/StreamingAssets/aa/PC/units_assets_all_*.bundle')[0]
WANT=sys.argv[1:]
OUT=os.path.join(os.path.dirname(os.path.abspath(__file__)),'..','vanilla');os.makedirs(OUT,exist_ok=True)
t0=time.time();env,bf=open_bundle(B);print('load',round(time.time()-t0,1),'s',flush=True)
objs={}
for sf in bf.files.values():
    if hasattr(sf,'objects'):objs.update(sf.objects)
C=json.load(open(os.path.join(os.path.dirname(os.path.abspath(__file__)),'..','container.json')))
roots={}
for k,p in C:
    b=k.rsplit('/',1)[-1]
    kk=k[len('Assets/Resources_moved/ModelPrefabs/'):-7] if k.endswith('.prefab') else None
    if kk and (b[:-7] in WANT or any(kk.endswith(w) for w in WANT)):roots.setdefault(b[:-7] if b[:-7] in WANT else [w for w in WANT if kk.endswith(w)][0],[]).append(p)
print('roots',roots,round(time.time()-t0,1),'s',flush=True)
def rd(pp):
    if not pp or not pp.path_id or pp.m_FileID!=0:return None
    o=objs.get(pp.path_id);return o.read() if o else None
def trs(t):
    p=t.m_LocalPosition;q=t.m_LocalRotation;s=t.m_LocalScale
    x,y,z,w=q.x,q.y,q.z,q.w
    R=np.array([[1-2*(y*y+z*z),2*(x*y-z*w),2*(x*z+y*w)],[2*(x*y+z*w),1-2*(x*x+z*z),2*(y*z-x*w)],[2*(x*z-y*w),2*(y*z+x*w),1-2*(x*x+y*y)]])
    M=np.eye(4);M[:3,:3]=R*np.array([s.x,s.y,s.z]);M[:3,3]=[p.x,p.y,p.z];return M
for name,gids in roots.items():
    best=None
    for gid in gids:
        go=objs[gid].read();tr=None
        for c in go.m_Component:
            cp=c.component if hasattr(c,'component') else c
            o=objs.get(cp.path_id) if cp.m_FileID==0 else None
            if o and o.type.name=='Transform':tr=o.read()
        if tr is None or (tr.m_Father and tr.m_Father.path_id):continue   # want a prefab root
        rends=[];arrs={};worlds={};names={}
        def prewalk(t,M,path):
            g=rd(t.m_GameObject);W=M@trs(t);pth=path+'/'+g.m_Name;worlds[t.object_reader.path_id]=W;names[pth]=W
            for ch in t.m_Children:
                ct=rd(ch)
                if ct is not None:prewalk(ct,W,pth)
        prewalk(tr,np.eye(4),'')
        def bonew(pp):
            return worlds.get(pp.path_id) if pp and pp.m_FileID==0 else None
        def walk(t,M,path,active):
            g=rd(t.m_GameObject);W=M@trs(t);pth=path+'/'+g.m_Name;act=active and bool(g.m_IsActive)
            mf=mr=None
            for c in g.m_Component:
                cp=c.component if hasattr(c,'component') else c
                o=objs.get(cp.path_id) if cp.m_FileID==0 else None
                if not o:continue
                tn=o.type.name
                if tn=='MeshFilter':mf=o.read()
                elif tn in('MeshRenderer','SkinnedMeshRenderer'):mr=(tn,o.read())
            if mr:
                mp=mr[1].m_Mesh if mr[0]=='SkinnedMeshRenderer' else (mf.m_Mesh if mf else None)
                if mp and mp.path_id and mp.m_FileID==0:
                    try:
                        d=rd(mp);h=MeshHandler(d);h.process();v=np.array(h.m_Vertices,dtype=np.float64).reshape(-1,3)
                        vw=(W@np.c_[v,np.ones(len(v))].T).T[:,:3];skinned=False
                        if mr[0]=='SkinnedMeshRenderer' and h.m_BoneWeights and getattr(d,'m_BindPose',None):
                            bones=[bonew(b) for b in mr[1].m_Bones]
                            if all(b is not None for b in bones):
                                bp=[np.array([[m.e00,m.e01,m.e02,m.e03],[m.e10,m.e11,m.e12,m.e13],[m.e20,m.e21,m.e22,m.e23],[m.e30,m.e31,m.e32,m.e33]]) for m in d.m_BindPose]
                                S=np.stack([bones[i]@bp[i] for i in range(min(len(bones),len(bp)))])
                                bi=np.array(h.m_BoneIndices,dtype=np.int64).reshape(len(v),-1);bw=np.array(h.m_BoneWeights,dtype=np.float64).reshape(len(v),-1)
                                vh=np.c_[v,np.ones(len(v))];acc=np.zeros((len(v),3))
                                for c in range(bi.shape[1]):
                                    acc+=bw[:,c:c+1]*np.einsum('nij,nj->ni',S[np.clip(bi[:,c],0,len(S)-1)],vh)[:,:3]
                                vw=acc;skinned=True
                        k='r%d'%len(rends);arrs[k]=vw.astype(np.float32);arrs[k+'f']=np.concatenate([np.array(t,dtype=np.int32).reshape(-1,3) for t in h.get_triangles()]) if h.get_triangles() else np.zeros((0,3),np.int32)
                        rends.append({'key':k,'path':pth,'mesh':d.m_Name,'type':mr[0],'active':act,'enabled':bool(getattr(mr[1],'m_Enabled',1)),'nv':len(v),'skinned':skinned,
                                      'min':vw.min(0).round(3).tolist(),'max':vw.max(0).round(3).tolist()})
                    except Exception as e:rends.append({'path':pth,'error':str(e)})
            for ch in t.m_Children:
                ct=rd(ch)
                if ct is not None:walk(ct,W,pth,act)
        walk(tr,np.eye(4),'',True)
        root_scale=[tr.m_LocalScale.x,tr.m_LocalScale.y,tr.m_LocalScale.z]
        if best is None or len(rends)>len(best[0]):best=(rends,arrs,gid,root_scale,names)
    rends,arrs,gid,rs,names=best
    name=name.replace('/','__');np.savez_compressed(os.path.join(OUT,name+'.npz'),**arrs)
    json.dump({'transforms':{k:np.round(v,5).tolist() for k,v in names.items()},'prefab':name,'path_id':gid,'root_scale':rs,'renderers':rends},open(os.path.join(OUT,name+'.json'),'w'),indent=1)
    import resource;print(name,'renderers',len(rends),'root_scale',rs,round(time.time()-t0,1),'s','rss MB',resource.getrusage(resource.RUSAGE_SELF).ru_maxrss//1024,flush=True)
