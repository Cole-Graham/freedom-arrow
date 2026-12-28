"""[LOD=0|1|2 in the environment: a battle level] work.blend + the new sheets -> GLB with 'body' (hull + running gear) and 'turret', one UV layer, three materials."""
import bpy,sys,os,numpy as np,mathutils
src,sheets,out=sys.argv[sys.argv.index('--')+1:]
bpy.ops.wm.open_mainfile(filepath=src,load_ui=False); S=bpy.context.scene
TUR=('Crown','Hatch','Barrel','Cradle','AerialL','AerialR','Head','OpticMount','Console','ConsoleSides','UpperFront','TopCase')
base=lambda o:o.name.split('__')[0]; ms=[o for o in S.objects if o.type=='MESH']; assert len(ms)==47
grp=lambda n:'run' if n.startswith(('Wheel','Track')) else 'turret' if n in TUR else 'hull'
occ=bpy.data.node_groups.new('glTF Material Output','ShaderNodeTree'); occ.interface.new_socket('Occlusion',in_out='INPUT',socket_type='NodeSocketFloat')
M={}
for g in ('hull','turret','run'):
    m=bpy.data.materials.new('M1E3_'+g); m.use_nodes=True; nt=m.node_tree; b=nt.nodes['Principled BSDF']
    def tex(k,cs):
        t=nt.nodes.new('ShaderNodeTexImage'); t.image=bpy.data.images.load(f'{sheets}/{g}_{k}.png'); t.image.colorspace_settings.name=cs; return t
    nt.links.new(tex('color','sRGB').outputs[0],b.inputs['Base Color']); o=tex('orm','Non-Color'); sp=nt.nodes.new('ShaderNodeSeparateColor'); nt.links.new(o.outputs[0],sp.inputs[0])
    nt.links.new(sp.outputs[1],b.inputs['Roughness']); nt.links.new(sp.outputs[2],b.inputs['Metallic']); q=nt.nodes.new('ShaderNodeGroup'); q.node_tree=occ; nt.links.new(sp.outputs[0],q.inputs[0])
    n=nt.nodes.new('ShaderNodeNormalMap'); nt.links.new(tex('normal','Non-Color').outputs[0],n.inputs['Color']); nt.links.new(n.outputs[0],b.inputs['Normal']); M[g]=m
for o in ms:
    me=o.data; me.materials.clear(); me.materials.append(M[grp(base(o))])
    for u in [u.name for u in me.uv_layers if u.name!='clean']: me.uv_layers.remove(me.uv_layers[u])
    me.uv_layers['clean'].name='UVMap'; me.uv_layers[0].active_render=True; me.attributes.remove(me.attributes['rep'])
def pieces(me):
    n=len(me.vertices); p=np.arange(n); e=np.empty(len(me.edges)*2,int); me.edges.foreach_get('vertices',e); e=e.reshape(-1,2)
    while True:
        m=np.minimum(p[e[:,0]],p[e[:,1]]); q=p.copy(); np.minimum.at(q,e[:,0],m); np.minimum.at(q,e[:,1],m); q=q[q]
        if (q==p).all(): return p
        p=q
def arrays(me):
    v=np.empty(len(me.vertices)*3); me.vertices.foreach_get('co',v); f=np.empty(len(me.loops),int); me.loops.foreach_get('vertex_index',f); u=np.empty(len(me.loops)*2); me.uv_layers[0].data.foreach_get('uv',u); return v.reshape(-1,3),f.reshape(-1,3),u.reshape(-1,3,2)
def boxes(o,keep):   # track: every piece of a link as its own box, with the picture of the piece's largest face on that side
    me=o.data; v,f,u=arrays(me); pc=pieces(me); V=[];F=[];UV=[]
    for r in np.unique(pc):
        idx=np.flatnonzero(pc==r); n=len(idx)
        if n not in keep: continue
        P=v[idx]; c=P.mean(0); t=np.isin(f[:,0],idx); T=f[t]; TU=u[t]
        N=np.cross(v[T[:,1]]-v[T[:,0]],v[T[:,2]]-v[T[:,0]]); A=np.linalg.norm(N,axis=1); N=N/np.maximum(A,1e-9)[:,None]
        d0=N[A.argmax()]; ang=np.abs(N@d0)<.1; d1=N[ang][A[ang].argmax()] if ang.any() else np.cross(d0,[1,0,0]); d1=d1-d0*(d1@d0); d1/=np.linalg.norm(d1); R=np.stack([d0,d1,np.cross(d0,d1)])
        q=(P-c)@R.T; lo,hi=q.min(0),q.max(0); k=len(V)*1; b=len(V)
        for ax in range(3):
            for sg in (0,1):
                i,j=[a for a in range(3) if a!=ax]; cs=[]
                for a,b_ in ((0,0),(1,0),(1,1),(0,1)):
                    x=np.zeros(3); x[ax]=(lo,hi)[sg][ax]; x[i]=(lo,hi)[a][i]; x[j]=(lo,hi)[b_][j]; cs.append(x)
                nn=np.cross(cs[1]-cs[0],cs[2]-cs[0]); out=np.zeros(3); out[ax]=1 if sg else -1
                if nn@out<0: cs=cs[::-1]
                w=(N@R.T)[:,ax]*(1 if sg else -1)*A; h=w.argmax(); tri=(v[T[h]]-c)@R.T; m=np.stack([tri[1]-tri[0],tri[2]-tri[0]])[:,[i,j]]; uu=np.stack([TU[h][1]-TU[h][0],TU[h][2]-TU[h][0]])
                try: M=np.linalg.inv(m)@uu
                except np.linalg.LinAlgError: M=np.zeros((2,2))
                mid=TU[h].mean(0); ext=np.ptp(TU[h],axis=0); b=len(V)
                for x in cs: V.append(x@R+c); 
                z=[np.clip(TU[h][0]+((x-tri[0])[[i,j]])@M,mid-ext*.55,mid+ext*.55) for x in cs]
                F+= [(b,b+1,b+2),(b,b+2,b+3)]; UV+=[z[0],z[1],z[2],z[0],z[2],z[3]]
    nm=bpy.data.meshes.new(o.name+'_b'); nm.from_pydata([list(x) for x in V],[],F); nm.uv_layers.new(name='UVMap').data.foreach_set('uv',np.array(UV).ravel()); nm.materials.append(me.materials[0]); o.data=nm
def lod(k):
    import bmesh
    total=(41000,17500,6200)[k]; small=(2.7,9,17)[k]; tr=[o for o in ms if base(o).startswith('Track')]
    for o in tr: boxes(o,((25,24,32,12),(24,32),(32,))[k])
    nt=sum(len(o.data.polygons) for o in tr); W={}
    for o in [o for o in ms if o not in tr]:   # every loose piece on its own: a piece that cannot be reduced must not eat the budget of the turret shell
        me=o.data; g=grp(base(o)); v,f,u=arrays(me); pc=pieces(me); lo=np.full((len(v),3),1e9); hi=-lo; np.minimum.at(lo,pc,v); np.maximum.at(hi,pc,v); d=np.linalg.norm(hi-lo,axis=1)
        a=np.linalg.norm(np.cross(v[f[:,1]]-v[f[:,0]],v[f[:,2]]-v[f[:,0]]),axis=1)/2; fp=pc[f[:,0]]; sm=np.empty(len(me.polygons),bool); me.polygons.foreach_get('use_smooth',sm); sh=np.empty(len(me.edges),bool); me.edges.foreach_get('use_edge_sharp',sh); ev=np.empty(len(me.edges)*2,int); me.edges.foreach_get('vertices',ev); ev=ev.reshape(-1,2); sharp={tuple(sorted(e)) for e in ev[sh]}
        o['drop']=1
        for r in np.unique(pc):
            if d[r]<small: continue
            t=np.flatnonzero(fp==r); vi,inv=np.unique(f[t],return_inverse=True); m=bpy.data.meshes.new('p'); m.from_pydata(v[vi].tolist(),[],inv.reshape(-1,3).tolist()); m.uv_layers.new(name='UVMap').data.foreach_set('uv',u[t].ravel()); m.materials.append(M[g]); m.polygons.foreach_set('use_smooth',sm[t])
            for e in m.edges: e.use_edge_sharp=tuple(sorted((int(vi[e.vertices[0]]),int(vi[e.vertices[1]])))) in sharp
            q=bpy.data.objects.new(base(o)+'__p',m); q.matrix_world=o.matrix_world.copy(); S.collection.objects.link(q); W[q]=(a[t].sum(),len(t))
    left=total-nt; todo={o:(a**.62)*(n**.38) for o,(a,n) in W.items()}; T={}
    while todo:   # pieces that need less than their share pass the rest on
        s_=sum(todo.values()); full=[o for o in todo if W[o][1]<=max(10,left*todo[o]/s_)]
        if not full: [T.__setitem__(o,left*todo[o]/s_) for o in todo]; break
        for o in full: T[o]=W[o][1]; left-=W[o][1]; todo.pop(o)
    for o in W:
        if W[o][1]>T[o]+2:
            bpy.context.view_layer.objects.active=o; m=o.modifiers.new('d','DECIMATE'); m.ratio=max(10,T[o])/W[o][1]; m.use_collapse_triangulate=True
    dg=bpy.context.evaluated_depsgraph_get()
    for o in W:
        if o.modifiers: n=bpy.data.meshes.new_from_object(o.evaluated_get(dg)); o.modifiers.clear(); o.data=n
    for o in [o for o in ms if o.get('drop')]: ms.remove(o); bpy.data.objects.remove(o,do_unlink=True)
    ms.extend(W); print('LOD',k,'track',nt,'pieces',len(W),sum(n for a,n in W.values()),'->',sum(len(o.data.polygons) for o in W))
if os.environ.get('LOD'): lod(int(os.environ['LOD']))
def join(name,objs):
    for o in S.objects: o.select_set(False)
    for o in objs: o.hide_set(False); o.select_set(True)
    bpy.context.view_layer.objects.active=objs[0]; bpy.ops.object.parent_clear(type='CLEAR_KEEP_TRANSFORM'); bpy.ops.object.transform_apply(location=True,rotation=True,scale=True); bpy.ops.object.join(); objs[0].name=objs[0].data.name=name; return objs[0]
t=join('turret',[o for o in ms if grp(base(o))=='turret']); b=join('body',[o for o in S.objects if o.type=='MESH' and o.name!='turret'])
print('EXPORT',len(b.data.polygons),len(t.data.polygons),[m.name for m in b.data.materials],[m.name for m in t.data.materials])
for o in S.objects: o.select_set(o in (b,t))
bpy.ops.export_scene.gltf(filepath=out,export_format='GLB',export_apply=True,export_animations=False,use_selection=True,export_image_format='AUTO'); print('DONE',out)
