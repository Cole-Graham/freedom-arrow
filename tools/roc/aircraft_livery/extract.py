"""Extract vanilla aircraft prefabs (hierarchy, meshes with UVs, materials, textures) from the units bundle, reading only the touched objects
(lazybundle). Also extracts the skin materials listed in the container under each prefab's model folder. Output: vanilla/<prefab>/"""
import sys,os,json,glob,re,time
import numpy as np
from lazybundle import open_bundle
from UnityPy.helpers.MeshHelper import MeshHandler
B=os.environ.get('BUNDLE') or glob.glob('/home/sam/tars/work/ba-dev/game/BrokenArrow_Data/StreamingAssets/aa/PC/units_assets_all_*.bundle')[0]
H=os.path.dirname(os.path.abspath(__file__));OUT=os.environ.get('OUT') or H+'/../vanilla'
C=None
JOBS={'US_F16block52':'Assets/Models/US/US_F16/','US_F16block70':'Assets/Models/US/US_F16/','US_UH60M':'Assets/Models/US/US_UH-60M/',
      'US_AH-1W Super_Cobra':'Assets/Models/US/US_AH_1W/','US_Ch47':'Assets/Models/US/US_CH47_2024/','US_OH58Kiowa':'Assets/Models/US/US_OH58KIOWA/','US_AH64E':'Assets/Models/US/US_AH_64/'}
WANT=sys.argv[1:] or list(JOBS)
t0=time.time();env,bf=open_bundle(B);objs={}
for sf in bf.files.values():
    if hasattr(sf,'objects'):objs.update(sf.objects)
print('load',round(time.time()-t0,1),flush=True)
if os.environ.get('BUNDLE'):
    for o in objs.values():
        if o.type.name=='AssetBundle':C=[(k,v.asset.path_id) for k,v in o.read().m_Container];break
else:C=json.load(open('/home/sam/tars/work/ba-dev/replicas/codex/work/roc-scale-1213/container.json'))
print('container',len(C),flush=True)
def rd(pp):
    if not pp or not pp.path_id or pp.m_FileID!=0:return None
    o=objs.get(pp.path_id);return o.read() if o else None
for name in WANT:
    od=OUT+'/'+name;os.makedirs(od+'/mesh',exist_ok=True);os.makedirs(od+'/tex',exist_ok=True)
    gid=[p for k,p in C if k.endswith('/'+name+'.prefab') and 'ModelPrefabs/' in k][0]
    texdone={};nodes=[];mats={};tidx={};meshdone={}
    def tex(pp):
        if not pp or not pp.path_id:return None
        if pp.m_FileID!=0:return 'external:%d:%d'%(pp.m_FileID,pp.path_id)
        if pp.path_id in texdone:return texdone[pp.path_id]
        d=rd(pp);fn=None
        if d is not None and type(d).__name__=='Texture2D':
            fn=re.sub(r'[^\w.-]','_',d.m_Name)+'_%d.png'%(pp.path_id%100000)
            if not os.path.exists(od+'/tex/'+fn):
                try:d.image.save(od+'/tex/'+fn)
                except Exception as e:print('tex fail',d.m_Name,e);fn=None
        texdone[pp.path_id]=fn;return fn
    def matd(d,pid):
        sp=d.m_SavedProperties
        return {'name':d.m_Name,'pid':pid,'tex':{k:tex(v.m_Texture) for k,v in sp.m_TexEnvs if v.m_Texture and v.m_Texture.path_id},
           'st':{k:[v.m_Scale.x,v.m_Scale.y,v.m_Offset.x,v.m_Offset.y] for k,v in sp.m_TexEnvs if v.m_Texture and v.m_Texture.path_id},
           'col':{k:[v.r,v.g,v.b,v.a] for k,v in sp.m_Colors},'float':{k:v for k,v in sp.m_Floats}}
    def mat(pp):
        if not pp or not pp.path_id:return None
        if pp.path_id not in mats:
            d=rd(pp)
            if d is None:return None
            mats[pp.path_id]=matd(d,pp.path_id)
        return mats[pp.path_id]['name']
    def mesh(pp):
        if pp.path_id in meshdone:return meshdone[pp.path_id]
        d=rd(pp);h=MeshHandler(d);h.process()
        fn=re.sub(r'[^\w.-]','_',d.m_Name)+'_%d.npz'%(pp.path_id%100000)
        arr={'v':np.array(h.m_Vertices,dtype=np.float32)}
        if h.m_BoneIndices and h.m_BoneWeights:arr['bi']=np.array(h.m_BoneIndices,dtype=np.int32);arr['bw']=np.array(h.m_BoneWeights,dtype=np.float32)
        bp=getattr(d,'m_BindPose',None)
        if bp:arr['bp']=np.array([[[m.e00,m.e01,m.e02,m.e03],[m.e10,m.e11,m.e12,m.e13],[m.e20,m.e21,m.e22,m.e23],[m.e30,m.e31,m.e32,m.e33]] for m in bp],dtype=np.float64)
        if h.m_Normals:arr['n']=np.array([x[:3] for x in h.m_Normals],dtype=np.float32)
        if h.m_UV0:arr['uv']=np.array([x[:2] for x in h.m_UV0],dtype=np.float32)
        for i,tri in enumerate(h.get_triangles()):arr['f%d'%i]=np.array(tri,dtype=np.int32)
        np.savez_compressed(od+'/mesh/'+fn,**arr);meshdone[pp.path_id]=(fn,d.m_Name,len(h.m_Vertices),sum(len(a) for k,a in arr.items() if k.startswith('f')))
        return meshdone[pp.path_id]
    def walk(tr,parent):
        go=rd(tr.m_GameObject);i=len(nodes);tidx[tr.object_reader.path_id]=i
        n={'name':go.m_Name,'parent':parent,'active':bool(go.m_IsActive),'pos':[tr.m_LocalPosition.x,tr.m_LocalPosition.y,tr.m_LocalPosition.z],
           'rot':[tr.m_LocalRotation.x,tr.m_LocalRotation.y,tr.m_LocalRotation.z,tr.m_LocalRotation.w],'scale':[tr.m_LocalScale.x,tr.m_LocalScale.y,tr.m_LocalScale.z],'comps':[]}
        nodes.append(n);mf=None;mr=None
        for c in go.m_Component:
            cp=c.component if hasattr(c,'component') else c
            o=objs.get(cp.path_id) if cp.m_FileID==0 else None
            if not o:continue
            tn=o.type.name;n['comps'].append(tn)
            if tn=='MeshFilter':mf=o.read()
            elif tn in('MeshRenderer','SkinnedMeshRenderer'):mr=o.read();n['renderer']=tn;n['enabled']=bool(getattr(mr,'m_Enabled',1))
        mp=None
        if mr is not None and n['renderer']=='SkinnedMeshRenderer':mp=mr.m_Mesh
        elif mf is not None:mp=mf.m_Mesh
        if mp and mp.path_id and mp.m_FileID==0:
            try:
                fn,mn,nv,nt=mesh(mp);n.update(mesh=fn,mesh_name=mn,verts=nv,tris=nt)
                if mr is not None:n['materials']=[mat(m) for m in mr.m_Materials]
                if n['renderer']=='SkinnedMeshRenderer':n['bones_pid']=[b.path_id for b in mr.m_Bones];n['root_bone_pid']=mr.m_RootBone.path_id if mr.m_RootBone else 0
            except Exception as e:print('mesh fail',go.m_Name,e)
        for ch in tr.m_Children:walk(rd(ch),i)
    go=objs[gid].read()
    for c in go.m_Component:
        cp=c.component if hasattr(c,'component') else c
        o=objs.get(cp.path_id)
        if o and o.type.name=='Transform':walk(o.read(),-1)
    for n in nodes:
        if 'bones_pid' in n:n['bones']=[tidx.get(p,-1) for p in n.pop('bones_pid')];n['root_bone']=tidx.get(n.pop('root_bone_pid'),-1)
    skins={}
    for k,p in C:
        if k.startswith(JOBS[name]) and k.endswith('.mat') and p in objs:skins[k.rsplit('/',1)[-1][:-4]]=matd(objs[p].read(),p)
    json.dump({'prefab':name,'bundle':os.path.basename(B),'nodes':nodes,'materials':list(mats.values()),'skins':skins},open(od+'/scene.json','w'),indent=1)
    import resource
    print(name,'nodes',len(nodes),'meshes',len(meshdone),'mats',len(mats),'skins',len(skins),'tex',len(os.listdir(od+'/tex')),round(time.time()-t0,1),'s rss MB',resource.getrusage(resource.RUSAGE_SELF).ru_maxrss//1024,flush=True)
