"""M1E3: a clean texture layout. Seller .blend -> work.blend with UV layer 'clean' (seller UV kept as 'M1E3A_UV'), three sheets.
Pieces that are copies of one another (bolts, track links, wheels) share one island. Prints area, pieces, stretch."""
import bpy,sys,numpy as np,collections
src,out=sys.argv[sys.argv.index('--')+1:]
bpy.ops.wm.open_mainfile(filepath=src,load_ui=False)
S=bpy.context.scene
ms=[o for o in S.objects if o.type=='MESH']
for o in list(S.objects):
    if o.type!='MESH': bpy.data.objects.remove(o,do_unlink=True)
base=lambda o:o.name.split('__')[0]
HULL=('Bow','Aft','CoverL','CoverR','BracketL','BracketR','ApronLFront','ApronLRear','ApronRFront','ApronRRear','RearTrim','AftLights','BowLights')
RUN=lambda n:n.startswith('Wheel') or n.startswith('Track')
grp=lambda n:'run' if RUN(n) else 'hull' if n in HULL else 'turret'
def pieces(me):
    n=len(me.vertices); p=np.arange(n); e=np.empty(len(me.edges)*2,int); me.edges.foreach_get('vertices',e); e=e.reshape(-1,2)
    while True:
        m=np.minimum(p[e[:,0]],p[e[:,1]]); q=p.copy(); np.minimum.at(q,e[:,0],m); np.minimum.at(q,e[:,1],m); q=q[q]
        if (q==p).all(): break
        p=q
    return p
reps={}   # signature -> (object, loop index array)
copies=[]
for o in sorted(ms,key=lambda o:(grp(base(o)),o.name)):
    me=o.data; bpy.context.view_layer.objects.active=o
    me.uv_layers.new(name='clean',do_init=False)
    v=np.empty(len(me.vertices)*3); me.vertices.foreach_get('co',v); v=v.reshape(-1,3)
    f=np.empty(len(me.loops),int); me.loops.foreach_get('vertex_index',f); f=f.reshape(-1,3); pc=pieces(me)[f[:,0]]
    sel=np.zeros(len(f),bool); g=grp(base(o))
    order=np.argsort(pc,kind='stable'); cuts=np.flatnonzero(np.diff(pc[order]))+1
    for idx in np.split(order,cuts):
        t=f[idx]; lo=t.min(); rel=t-lo; p=v[t.ravel()]; ext=p.max(0)-p.min(0)
        el=np.linalg.norm(v[t]-v[np.roll(t,-1,1)],axis=2)
        big=np.linalg.norm(ext)>8 and g!='run'
        key=(g,rel.tobytes()); e=el.ravel(); loops=(idx[:,None]*3+np.arange(3)).ravel(); hit=None
        if not big:
            for ro,rl,re_ in reps.setdefault(key,[]):
                k=e.sum()/re_.sum()
                if .8<k<1.25 and abs(e/k-re_).max()<.06*re_.max(): hit=(ro,rl); break
            if hit: copies.append((o,loops)+hit); continue
            reps[key].append((o,loops,e))
        sel[idx]=True
    o['rep']=int(sel.sum()); me.attributes.new('rep','BOOLEAN','FACE').data.foreach_set('value',sel)
print('KEYS',{g:(sum(1 for k in reps if k[0]==g),sum(len(v) for k,v in reps.items() if k[0]==g)) for g in('hull','turret','run')}); print('REPS faces',{g:sum(o['rep'] for o in ms if grp(base(o))==g) for g in('hull','turret','run')},'copied pieces',len(copies))
for g in ('hull','turret','run'):
    os_=[o for o in ms if grp(base(o))==g]
    for o in S.objects: o.select_set(False)
    for o in os_:
        o.select_set(True); me=o.data; me.uv_layers.active=me.uv_layers['clean']; me.uv_layers['clean'].active_render=True
        s=np.empty(len(me.polygons),bool); me.attributes['rep'].data.foreach_get('value',s); me.polygons.foreach_set('select',s)
        me.vertices.foreach_set('select',np.zeros(len(me.vertices),bool)); me.edges.foreach_set('select',np.zeros(len(me.edges),bool)); me.polygons.foreach_set('select',s)
    bpy.context.view_layer.objects.active=os_[0]
    bpy.context.tool_settings.mesh_select_mode=(False,False,True)
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.uv.smart_project(angle_limit=1.22,island_margin=0.0,area_weight=0.0,correct_aspect=True,scale_to_bounds=False)
    bpy.ops.uv.select_all(action='SELECT'); bpy.ops.uv.average_islands_scale()
    bpy.ops.uv.pack_islands(udim_source='CLOSEST_UDIM',rotate=True,rotate_method='CARDINAL',scale=True,merge_overlap=False,margin_method='FRACTION',margin=0.001 if g!='run' else 0.002,shape_method='CONCAVE')
    bpy.ops.object.mode_set(mode='OBJECT')
for (o,l,ro,rl) in copies:
    a=ro.data.uv_layers['clean'].data; b=o.data.uv_layers['clean'].data
    for i,j in zip(l,rl): b[int(i)].uv=a[int(j)].uv
for g in ('hull','turret','run'):
    A3=A2=0; sc=[]
    for o in ms:
        if grp(base(o))!=g: continue
        me=o.data; v=np.empty(len(me.vertices)*3); me.vertices.foreach_get('co',v); v=v.reshape(-1,3); f=np.empty(len(me.loops),int); me.loops.foreach_get('vertex_index',f); f=f.reshape(-1,3)
        u=np.empty(len(me.loops)*2); me.uv_layers['clean'].data.foreach_get('uv',u); u=u.reshape(-1,3,2)
        a3=np.linalg.norm(np.cross(v[f[:,1]]-v[f[:,0]],v[f[:,2]]-v[f[:,0]]),axis=1)/2; d1=u[:,1]-u[:,0]; d2=u[:,2]-u[:,0]; a2=abs(d1[:,0]*d2[:,1]-d1[:,1]*d2[:,0])/2
        s=np.empty(len(me.polygons),bool); me.attributes['rep'].data.foreach_get('value',s); A3+=a3[s].sum(); A2+=a2[s].sum(); sc.append((a2.sum()/max(a3.sum(),1e-9)))
    px=4096*np.sqrt(A2/A3)/0.0348; print('SHEET',g,'area m2 %.1f'%(A3*0.0348**2),'fill %.2f'%A2,'px per m at 4096: %.0f'%px)
for i in bpy.data.images: i.filepath=bpy.path.abspath(i.filepath)
bpy.ops.wm.save_as_mainfile(filepath=out,compress=False); print('SAVED')
