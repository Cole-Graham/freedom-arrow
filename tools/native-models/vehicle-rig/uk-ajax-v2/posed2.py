"""a vehicle made the vanilla way, from its BUILT files, posed as the game poses it: turret_0 of the turret file onto the hull's body bone at its own place, turret_0 about y, weapon about x, wheel arms up and down. Skinned with the bones and weights in the file."""
import sys,re,os,numpy as np,UnityPy
sys.path[:0]=['/home/sam/tars/work/ba-dev/replicas/codex/work/rig-1230','/home/sam/tars/work/ba-dev/replicas/codex/work/unrig-1230'];import posed
from UnityPy.helpers.MeshHelper import MeshHandler
from posed import N,loc
KITS=('BaseArmor','Brat')
def load(f,shared=()):
    e=UnityPy.load(f);O={o.path_id:o for o in e.objects};R={i:o.read_typetree() for i,o in O.items() if o.type.name in('Transform','GameObject','SkinnedMeshRenderer','MeshRenderer','MeshFilter','LODGroup')};at={}
    ns={i:N(R[t['m_GameObject']['m_PathID']]['m_Name'],loc(t),R[t['m_GameObject']['m_PathID']]['m_IsActive']) for i,t in R.items() if O[i].type.name=='Transform'}
    for i in ns:
        at[R[i]['m_GameObject']['m_PathID']]=ns[i]
        for c in R[i]['m_Children']:ns[i].kids.append(ns[c['m_PathID']]);ns[c['m_PathID']].up=ns[i]
    M={o.path_id:o.read().m_Name for o in e.objects if o.type.name=='Material'}
    for q in shared:M.update({o.path_id:o.read().m_Name for o in UnityPy.load(q).objects if o.type.name=='Material'})
    tops=[n for n in ns.values() if n.up is None];lv={}
    for i,o in O.items():
        if o.type.name=='LODGroup':
            for k,l in enumerate(R[i]['m_LODs']):
                for x in l['renderers']:lv.setdefault(x['renderer']['m_PathID'],[]).append(k)
    MF={R[i]['m_GameObject']['m_PathID']:R[i]['m_Mesh']['m_PathID'] for i,o in O.items() if o.type.name=='MeshFilter'}
    for i,o in O.items():
        if o.type.name not in('SkinnedMeshRenderer','MeshRenderer'):continue
        r=R[i];go=r['m_GameObject']['m_PathID'];sk='m_Bones' in r;mid=r['m_Mesh']['m_PathID'] if sk else MF.get(go,0)
        if mid not in O:continue
        m=O[mid].read();h=MeshHandler(m);h.process()
        if not h.m_VertexCount:continue
        v=np.array(h.m_Vertices).reshape(-1,3);bp=[np.array([[getattr(b,f'e{a}{c}') for c in range(4)] for a in range(4)]) for b in (m.m_BindPose or [])]
        T=[np.array(x).reshape(-1,3)+(s.baseVertex or 0) for s,x in zip(m.m_SubMeshes,h.get_triangles())]
        at[go].R.append(dict(level=lv.get(i,[]),bones=[ns[b['m_PathID']] for b in r['m_Bones']] if sk else None,bind=bp,v=v,n=np.array(h.m_Normals).reshape(len(v),-1)[:,:3],uv=np.array(h.m_UV0).reshape(len(v),-1)[:,:2],tri=T,bi=np.array(h.m_BoneIndices).reshape(len(v),-1) if h.m_BoneIndices else np.zeros((len(v),1),int),bw=np.array(h.m_BoneWeights).reshape(len(v),-1) if h.m_BoneWeights else np.ones((len(v),1)),mats=[M.get(x['m_PathID'],'?') for x in r['m_Materials']],root=ns.get(r.get('m_RootBone',{}).get('m_PathID')),box=r.get('m_AABB')))
    return tops
def find(n,name):return next(x for x in n.all() if x.name==name)
def rx(a):c,s=np.cos(a),np.sin(a);M=np.eye(4);M[1:3,1:3]=[[c,-s],[s,c]];return M
def ry(a):c,s=np.cos(a),np.sin(a);M=np.eye(4);M[0,0]=c;M[0,2]=s;M[2,0]=-s;M[2,2]=c;return M
def draw(tops,level,kit='BaseArmor'):
    out=[]
    for t in tops:
        for n in t.all():
            if n.name in KITS:n.on=n.name==kit
    for t in tops:
        for n in t.all():
            if not n.shown():continue
            for r in n.R:
                if level not in r['level']:continue
                if r['bones']:
                    B=np.stack([b.world()@p for b,p in zip(r['bones'],r['bind'])]);X=(B[r['bi']]*r['bw'][...,None,None]).sum(1)
                    v=np.einsum('nij,nj->ni',X[:,:3,:3],r['v'])+X[:,:3,3];nr=np.einsum('nij,nj->ni',X[:,:3,:3],r['n'])
                else:M=n.world();v=r['v']@M[:3,:3].T+M[:3,3];nr=r['n']@M[:3,:3].T
                for m,tri in zip(r['mats'],r['tri']):out.append((m,v,nr,r['uv'],tri,n.name))
    return out
def vehicle(D,hull,turret,yaw=0,pitch=0,level=0,kit='BaseArmor',arms=None,shared=()):
    P=D+'fa_ukv_assets_fa_ukv_';tops=load(P+hull+'.bundle',shared);h=next(t for t in tops if t.name.startswith('FA_UKV'));tops=[h]
    if turret:
        t=next(x for x in load(P+turret+'.bundle',shared) if x.name.startswith('FA_UKV'));j=find(t,'turret_0');j.put(find(h,'body'));tops.append(t);J=j
        J.L=J.L@ry(np.radians(yaw));w=find(J,'weapon_0_1_2');w.L=w.L@rx(np.radians(-pitch))
    for k,d in (arms or {}).items():
        a=find(h,k);a.L=a.L.copy();a.L[1,3]+=d
    return draw(tops,level,kit),tops
