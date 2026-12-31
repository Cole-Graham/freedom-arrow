"""Shared by the Ajax v2 scripts (from the Ares ones). All positions are Unity metres: x right, y up, z forward (left-handed). In Blender every object keeps its data in FBX space (-x, y, z)
under a holder turned +90 about X, so the exported nodes have no rotation and Unity shows the same numbers as below."""
import bpy,bmesh,struct,numpy as np,os
from mathutils import Matrix,Vector
from mathutils.bvhtree import BVHTree
W='/home/sam/tars/work/ba-dev/replicas/codex/work/';A=W+'ajax-native/';SRC=W+'uk-packs-1229/fin_ai/ajaxv2/';STAGE=W+'build-inputs/model-stage/UserData/FAModels/';SH=(-0.02322483,0.002)
def b2u(p):p=np.asarray(p,float);return np.stack([-p[...,1],p[...,2]+SH[1],p[...,0]+SH[0]],-1)      # seller's Blender space -> Unity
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
            t=S();c=F(1,4)[0];n=I();v=F(n,3);nr=F(n,3);uv=F(n,2);ni=I();ix=np.frombuffer(d,'<i4',ni,o).reshape(-1,3);o+=4*ni;R.append(dict(bone=b,tex=t,col=c,v=v,n=nr,uv=uv,f=ix))
    assert o==len(d),(o,len(d));return R
def join(L):
    k=0;V=[];N=[];U=[];Fc=[];M=[]
    for m,s in enumerate(L):
        lo=s['uv'].min(0);s['uv']=s['uv']-np.floor(lo+1e-4) if (np.ptp(s['uv'],axis=0)<=1.001).all() else s['uv']      # the .fam sheets sit a whole tile off; a bake needs them inside 0..1
        V.append(s['v']);N.append(s['n']);U.append(s['uv']);Fc.append(s['f']+k);M+=[m]*len(s['f']);k+=len(s['v'])
    T=list(dict.fromkeys(s['tex'] for s in L))                                  # one sheet = one material = one draw
    return dict(v=np.concatenate(V),n=np.concatenate(N),uv=np.concatenate(U),f=np.concatenate(Fc),mi=np.array([T.index(L[m]['tex']) for m in M]),tex=T,bone=np.concatenate([[s['bone']]*len(s['v']) for s in L]))
def comps(v,f):
    """component number per vertex, vertices at one place count as one"""
    _,inv=np.unique(np.round(v,4),axis=0,return_inverse=True);inv=inv.ravel();p=np.arange(inv.max()+1)
    def r(a):
        while p[a]!=a:p[a]=p[p[a]];a=p[a]
        return a
    for a,b,c in inv[f]:
        x=r(a)
        for q in(b,c):p[r(q)]=x
    return np.array([r(i) for i in inv])
HOLD=Matrix.Rotation(np.pi/2,4,'X')
def tofbx(v):return np.asarray(v,float)*[-1,1,1]
def rig(name,B):
    """B: list of (bone, parent, world position in Unity[, deform])"""
    ad=bpy.data.armatures.new(name);o=bpy.data.objects.new(name,ad);bpy.context.scene.collection.objects.link(o);o.matrix_world=HOLD;bpy.context.view_layer.objects.active=o;bpy.ops.object.mode_set(mode='EDIT')
    for n,p,w,*d in B:
        b=ad.edit_bones.new(n);b.head=tofbx(w).tolist();b.tail=(tofbx(w)+[0,.1,0]).tolist();b.align_roll(Vector((0,0,1)));b.use_deform=not d or d[0]
        if p:b.parent=ad.edit_bones[p]
    bpy.ops.object.mode_set(mode='OBJECT')
    for b in ad.bones:assert np.allclose(np.array(b.matrix_local)[:3,:3],np.eye(3),atol=1e-5),b.name
    return o
def mesh(name,m,arm,wt,mats):
    """wt: {bone: weight per vertex}"""
    me=bpy.data.meshes.new(name);me.from_pydata(tofbx(m['v']).tolist(),[],m['f'][:,[0,2,1]].tolist())
    u=me.uv_layers.new(name='UVMap');u.data.foreach_set('uv',m['uv'][m['f'][:,[0,2,1]].ravel()].ravel())
    for x in mats:me.materials.append(x)
    me.polygons.foreach_set('material_index',m['mi'].tolist());me.polygons.foreach_set('use_smooth',[True]*len(me.polygons));me.normals_split_custom_set_from_vertices((m['n']*[-1,1,1]).tolist());me.update()
    o=bpy.data.objects.new(name,me);bpy.context.scene.collection.objects.link(o);o.parent=arm;tot=np.zeros(len(m['v']))
    for b,w in wt.items():
        assert b in arm.data.bones,b;g=o.vertex_groups.new(name=b);q=np.round(w,3);tot+=q
        for x in np.unique(q[q>0]):g.add(np.where(q==x)[0].tolist(),float(x),'REPLACE')
    assert abs(tot-1).max()<.01,(name,tot.min(),tot.max());k=sum((np.round(w,3)>0).astype(int) for w in wt.values());assert k.max()<=2,(name,k.max())
    o.modifiers.new('Armature','ARMATURE').object=arm;return o
def material(name,c,n=None,orm=None):
    m=bpy.data.materials.new(name);m.use_nodes=True;t=m.node_tree;b=t.nodes['Principled BSDF']
    def im(f,nc=False):
        x=t.nodes.new('ShaderNodeTexImage');x.image=bpy.data.images.load(f,check_existing=True)
        if nc:x.image.colorspace_settings.name='Non-Color'
        return x
    t.links.new(im(c).outputs[0],b.inputs['Base Color'])
    if n:q=t.nodes.new('ShaderNodeNormalMap');t.links.new(im(n,1).outputs[0],q.inputs['Color']);t.links.new(q.outputs[0],b.inputs['Normal'])
    if orm:s=t.nodes.new('ShaderNodeSeparateColor');t.links.new(im(orm,1).outputs[0],s.inputs[0]);t.links.new(s.outputs[1],b.inputs['Roughness']);t.links.new(s.outputs[2],b.inputs['Metallic'])
    return m
def only_used_bones():
    """each mesh names just the bones that hold it: the exporter would give every mesh a link to all bones, and the game would follow 45 where an armour kit needs one"""
    import io_scene_fbx.export_fbx_bin as X
    if getattr(X,'_trim',0):return
    was=X.fbx_skeleton_from_armature
    def f(*a,**k):
        r=was(*a,**k);D=next(x for x in list(a)[::-1] if isinstance(x,dict) and x and all(isinstance(v,dict) and all(isinstance(t,tuple) and len(t)==3 for t in v.values()) for v in x.values()))
        for d in D.values():
            for me,(key,ob,cl) in list(d.items()):
                names={g.name for g in ob.bdata.vertex_groups};d[me]=(key,ob,{b:c for b,c in cl.items() if b.bdata.name in names})
        return r
    X.fbx_skeleton_from_armature=f;X._trim=1
