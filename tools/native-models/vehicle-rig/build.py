"""blender -b --python build.py -- battle|armory : hull and turret of the Ares, each with its own skeleton and skinned levels. Writes FBX + .blend + report."""
import sys;sys.path.insert(0,'/home/sam/tars/work/ba-dev/replicas/codex/work/ares-native')
from common import *
import json
KIND=sys.argv[-1];bpy.ops.wm.read_factory_settings(use_empty=True);bpy.context.scene.unit_settings.scale_length=1
J=json.load(open(A+'joints.json'));Z=np.load(A+'parts.npz');names=[str(x) for x in Z['names']];OUT=A+'fbx/';os.makedirs(OUT,exist_ok=True)
T={b:BVHTree.FromPolygons(Z['v'].tolist(),Z['f'][Z['l']==i].tolist()) for i,b in enumerate(names)}
BODY=[0,.85,.36];wheels=[f'{s}R{i:03d}' for s in'LR' for i in range(12)]
hinge=[.515,1.6,-2.93];X=lambda *p:list(p)
HB=[('root',None,[0,0,0]),('body','root',BODY)]+[(f'{s}{i:03d}','root',J[f'{s}{i:03d}']) for s in'LR' for i in range(1,8)]
HB+=[(w,w[0]+w[2:] if 1<=int(w[2:])<=7 else 'body',J[w]) for w in wheels]+[('door','body',hinge),('antenna_0','body',J['antenna_0']),('antenna_1','body',J['antenna_1'])]
tz=J['turret']=[.63,2.582,.1837]
HB+=[(n,'body',p,False) for n,p in(('dust_point_left',X(-1.34,0,-1.9)),('dust_point_right',X(1.34,0,-1.9)),('death',X(0,2.0,.2)),('exhaust',X(1.75,1.9,1.0)),('VFXPoint_OnSmokeAbility',X(0,4.76,8.46)),('Entrance_door',X(0,1.0,-3.4)))]
TB=[('root',None,[0,0,0]),('body','root',BODY),('turret_0','body',tz),('weapon_0','turret_0',[.63,3.247,.2037]),('shell_spawn_0','weapon_0',J['muzzle'],False)]
def label(m,allow):
    """bone per vertex: the nearest seller part, one answer for each connected piece"""
    c=comps(m['v'],m['f']);D=np.array([[T[b].find_nearest(p)[3] for b in allow] for p in m['v'].tolist()]);L=np.empty(len(c),object);worst=0
    for k in np.unique(c):
        i=c==k;n=np.bincount(D[i].argmin(1),minlength=len(allow));q=n.argmax();L[i]=allow[q];worst=max(worst,float(np.median(D[i][:,q])))
    return L,worst
sm=lambda x:np.clip(x,0,1)
def weights(m,L):
    W_={};n=len(L);v=m['v']
    def add(b,i,w):W_.setdefault(b,np.zeros(n))[i]+=w
    for b in set(L):
        i=np.where(L==b)[0]
        if b.endswith('_Track'):
            s=b[0];z=np.array([J[f'{s}{k:03d}'][2] for k in range(1,8)]);p=v[i];t=np.clip(np.interp(-p[:,2],-z,np.arange(7.)),0,6);a=np.minimum(t.astype(int),5);u=t-a
            low=p[:,1]<.60*1;run=np.where((p[:,2]<=z[0])&(p[:,2]>=z[-1]),p[:,1]<.45,True)
            up=np.where((p[:,2]>z[0])|(p[:,2]<z[-1]),sm((.75-p[:,1])/.63),1.)*(low&run|((p[:,2]>z[0])|(p[:,2]<z[-1])))      # full on the ground, fading to the sprocket and the idler
            up=np.where((p[:,2]>z[0]+.55)|(p[:,2]<z[-1]-.55),0,up)
            end=(p[:,2]>z[0])|(p[:,2]<z[-1])
            for k in range(7):
                w=np.where(a==k,1-u,0)+np.where(a+1==k,u,0);add(f'{s}{k+1:03d}',i,np.where(end,w*up,w*(up>0)))
            add('body',i,np.where(end,1-up,(up<=0)*1.))
        elif len(b)==4 and b[0] in'LR' and b[1]!='R':                                                    # arm: lower end with the wheel, upper end with the hull
            w=sm((.62-v[i,1])/.2);add(b,i,w);add('body',i,1-w)
        elif b.startswith('antenna'):
            lo=v[i,1].min();w=sm((v[i,1]-lo-.15)/(J[b][1]-lo-.15))**2;add(b,i,w);add('body',i,1-w)
        else:add('body' if b=='kit' else b,i,1)
    return {b:w for b,w in W_.items() if w.max()>0}
def sub(m,i):
    """triangles i of m as a mesh of their own"""
    f=m['f'][i];u,q=np.unique(f,return_inverse=True);mi=m['mi'][i];k,mm=np.unique(mi,return_inverse=True)
    return dict(v=m['v'][u],n=m['n'][u],uv=m['uv'][u],f=q.reshape(-1,3),mi=mm.ravel(),tex=[m['tex'][x] for x in k])
def belt(s,n,sides):
    """one closed belt of n segments on the pins of the seller's track; two links = one repeat of the sheet"""
    B=np.load(A+'belt.npz');p=B['p'];k=np.linspace(0,82,n,endpoint=False);q=np.vstack([p,p[:1]]);c=np.stack([np.interp(k,np.arange(83),q[:,i]) for i in(0,1)],1)
    t_=np.roll(c,-1,0)-np.roll(c,1,0);t_/=np.linalg.norm(t_,axis=1,keepdims=True);o=np.stack([t_[:,1],-t_[:,0]],1);m=c.mean(0)
    if ((c-m)*o).sum()<0:o=-o
    x0,x1=B['x'];x0,x1=(x0,x1) if s=='L' else (-x1,-x0);O=c+o*float(B['outer']);I=c-o*.035;V=[];NR=[];U=[];F_=[]
    lowest=int(c[:,0].argmin());dz=c[(lowest+1)%n,1]-c[lowest,1];sv=-1. if dz>0 else 1.                       # as vanilla: v falls toward the front on the ground side
    def quad(a,b,na,nb,ua,ub,i,flip):
        j=i+1;l=len(V);V.extend([a[i],b[i],b[j%n],a[j%n]]);NR.extend([na[i],nb[i],nb[j%n],na[j%n]]);v0,v1=sv*i*82/n/2,sv*j*82/n/2;U.extend([(ua,v0),(ub,v0),(ub,v1),(ua,v1)]);f=[(l,l+1,l+2),(l,l+2,l+3)];F_.extend([x[::-1] for x in f] if flip else f)
    P3=lambda x,c2:np.c_[np.full(n,x),c2];N3=lambda x,o2:np.c_[np.full(n,x),o2]
    for i in range(n):
        quad(P3(x0,O),P3(x1,O),N3(0,o),N3(0,o),0,.5,i,0);quad(P3(x0,I),P3(x1,I),N3(0,-o),N3(0,-o),.5,1,i,1)
        if sides:quad(P3(x0,O),P3(x0,I),N3(-1,o*0),N3(-1,o*0),0,.03,i,1);quad(P3(x1,O),P3(x1,I),N3(1,o*0),N3(1,o*0),.5,.47,i,0)
    V,NR,U,F_=map(np.array,(V,NR,U,F_));g=np.cross(V[F_[:,1]]-V[F_[:,0]],V[F_[:,2]]-V[F_[:,0]]);w=(g*NR[F_[:,0]]).sum(1)<0;F_[w]=F_[w][:,::-1]      # Unity: seen from the side the normal points to
    return dict(v=V,n=NR,uv=U,f=F_,mi=np.zeros(len(F_),int),tex=['TRACK'])
M={};G=SRC+'game/';rep={}
def mat(tex):
    k=tex.replace('.fat','').replace('.png','')
    if k not in M:
        if tex=='TRACK':M[k]=material('UK_Ares_Track',*[A+f'tex/UK_Ares_Track_{x}.png' for x in('c','n')]);return M[k]
        k0={'m_ares_lo_static_tex0':('bt_Default_c.png','bt_n.png','bt_orm.png')}.get(k)
        if k0:M[k]=material('UK_Ares_battle',*[SRC+x for x in k0])
        else:
            q={'m_ares_static_tex0':'Body','m_ares_static_tex1':'Kits','m_ares_static_tex2':'Running'}[k];g=A+f'unity/Assets/FreedomArrow/Vehicles/UK_Ares/Textures/UK_Ares_{q}_'
            M[k]=material('UK_Ares_'+q,g+'c.png',g+'n.png',None);M[k].node_tree.nodes['Principled BSDF'].inputs['Roughness'].default_value=.6      # preview; the mask goes on in Unity
    return M[k]
hull=[b for b in names if b not in('kit','turret_0','weapon_0')];TRK=('L_Track','R_Track')
Hr,Tr=rig('UK_Ares',HB),rig('UK_Ares_station',TB);made={'h':[],'t':[]}
def put(which,name,m,L,arm):
    o=mesh(name,m,arm,weights(m,L),[mat(x) for x in m['tex']]);made[which].append(o);rep[name]=len(m['f']);return o
lev=[('m_ares_lo_static%s.fam','m_ares_x_O_%s'+x+'.fam',x) for x in('','_l1','_l2')] if KIND=='battle' else [('m_ares_static%s.fam','m_ares_xa_O_%s.fam','')]
for n,(hf,kf,x) in enumerate(lev):
    m=join(fam(G+hf%x));L,w=label(m,hull+['turret_0','weapon_0']);tl=L[m['f'][:,0]];sfx=f'_LOD{n}';print('REP',hf%x,'tris',len(m['f']),'furthest piece from its part %.3f m'%w)
    st=np.isin(tl,['turret_0','weapon_0'])
    if KIND=='battle':
        for s in'LR':q=belt(s,(82,41,18)[n],n<2);put('h',f'{s}_Track'+sfx,q,np.array([f'{s}_Track']*len(q['v']),object),Hr)
    for nm,i in(('Chassis',~st&~np.isin(tl,TRK)),)+((('L_Track',tl=='L_Track'),('R_Track',tl=='R_Track')) if KIND!='battle' else ()):
        q=sub(m,i);k=np.unique(m['f'][i]);put('h',nm+sfx,q,L[k],Hr)
    q=sub(m,st);put('t','turret_0'+sfx,q,L[np.unique(m['f'][st])],Tr)
    for kit in('BaseArmor','Armored'):q=join(fam(G+kf%kit));put('h',kit+sfx,q,np.array(['kit']*len(q['v']),object),Hr)
if KIND=='battle':                                                                                         # last level: one closed shape for hull and running gear
    q=join(fam(G+'m_ares_lo_static_l2.fam'));L,_=label(q,hull+['turret_0','weapon_0']);p=q['v'][np.isin(L,['body']+list(TRK))];p=p[p[:,1]<2.75]
    bm=bmesh.new();[bm.verts.new(x) for x in tofbx(p)];bmesh.ops.convex_hull(bm,input=bm.verts);bmesh.ops.delete(bm,geom=[v for v in bm.verts if not v.link_faces],context='VERTS');me=bpy.data.meshes.new('hullshape');bm.to_mesh(me)
    t=bpy.data.objects.new('t',me);bpy.context.scene.collection.objects.link(t);d=t.modifiers.new('d','DECIMATE');d.ratio=60/max(60,len(me.polygons));dg=bpy.context.evaluated_depsgraph_get();e=t.evaluated_get(dg).to_mesh();e.calc_loop_triangles()
    v=np.array([x.co for x in e.vertices])*[-1,1,1];f=np.array([x.vertices for x in e.loop_triangles])[:,[0,2,1]];bpy.data.objects.remove(t)
    v=v[f.ravel()];f=np.arange(len(v)).reshape(-1,3);nr=np.cross(v[1::3]-v[::3],v[2::3]-v[::3]);nr/=np.linalg.norm(nr,axis=1,keepdims=True)+1e-9;nr=np.repeat(nr,3,0)
    a=q['f'][np.isin(L[q['f'][:,0]],['body'])];ar=np.linalg.norm(np.cross(q['v'][a[:,1]]-q['v'][a[:,0]],q['v'][a[:,2]]-q['v'][a[:,0]]),axis=1);uv=np.tile(q['uv'][a[ar.argmax()]].mean(0),(len(v),1))
    put('h','LOD3',dict(v=v,n=nr,uv=uv,f=f,mi=np.zeros(len(f),int),tex=q['tex'][:1]),np.array(['body']*len(v),object),Hr)
sfx='' if KIND=='battle' else '_armory'
for arm,k,nm in((Hr,'h','UK_Ares'),(Tr,'t','UK_Ares_station')):
    bpy.ops.object.select_all(action='DESELECT');[o.select_set(True) for o in[arm]+made[k]];bpy.context.view_layer.objects.active=arm
    bpy.ops.export_scene.fbx(filepath=OUT+nm+sfx+'.fbx',use_selection=True,object_types={'ARMATURE','MESH'},apply_scale_options='FBX_SCALE_ALL',axis_forward='-Z',axis_up='Y',add_leaf_bones=False,primary_bone_axis='Y',secondary_bone_axis='X',use_armature_deform_only=False,mesh_smooth_type='OFF',use_tspace=True,bake_anim=False,path_mode='STRIP')
bpy.ops.wm.save_as_mainfile(filepath=A+f'ares_{KIND}.blend');print('REP',KIND,rep);print('REP level 0 with base armour',sum(v for k,v in rep.items() if k.endswith('LOD0') and 'Armored' not in k))
