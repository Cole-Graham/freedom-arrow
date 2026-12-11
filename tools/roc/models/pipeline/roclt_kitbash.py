"""blender -b -P roclt_kitbash.py -- OUT_STEM [turret_scale]
ROCLT concept preview (Shawn1989 11 Dec 2026 #roc): M41D seller hull (M41D_low.fbx) + vanilla BA M1A1 HC turret, M2 and loader M240
(US_M1A1HC prefab, rebuilt by build_blend.py) on the M41D turret ring, + ERA tiles across the M41D upper glacis (2 rows, like the CM-11 ERA
hull tiles). Abrams parts are tinted to the M41D paint for the preview only. Front = -Y, metres."""
import bpy,bmesh,sys,math,os
from mathutils import Vector,Matrix
a=sys.argv[sys.argv.index('--')+1:];STEM=a[0];TS=float(a[1]) if len(a)>1 else 1.0;BAKED=a[2] if len(a)>2 else ''
HULL_METAL,HULL_ROUGH=0.475,0.51   # M41D_hull1 Metallic / Roughness maps, median over the camo paint
HERE=os.path.dirname(os.path.abspath(__file__));SRC=HERE+'/../../roc-20261125/x/M41D'
bpy.ops.wm.read_factory_settings(use_empty=True);sc=bpy.context.scene
def bake(o,dg):
    m=bpy.data.meshes.new_from_object(o.evaluated_get(dg));m.transform(o.matrix_world)
    n=bpy.data.objects.new(o.name+'_b',m);sc.collection.objects.link(n);return n
# --- M41D hull
bpy.ops.import_scene.fbx(filepath=SRC+'/FBX_x/M41D_low.fbx');dg=bpy.context.evaluated_depsgraph_get()
src=[o for o in bpy.data.objects if o.type=='MESH'];M41={o.name:bake(o,dg) for o in src}
for o in list(bpy.data.objects):
    if not o.name.endswith('_b'):bpy.data.objects.remove(o)
HB=[o for k,o in M41.items() if k in ('M41D_hull','M41D_chassis_1','M41D_chassis_2')];L=max(v.co.y for o in HB for v in o.data.vertices)-min(v.co.y for o in HB for v in o.data.vertices)
S=5.8/L if L<1 else 1.0   # seller file is in hundredths; scale hull length to ~5.8 m (M41 hull 5.82 m)
for o in M41.values():o.data.transform(Matrix.Scale(S,4))
tur=M41['M41D_turret'];tz=min(v.co.z for v in tur.data.vertices)
low=[v.co for v in tur.data.vertices if v.co.z<tz+0.15];ring=sum(low,Vector())/len(low)
_hx=[v.co.x for v in M41['M41D_hull'].data.vertices];HULLX=(min(_hx)+max(_hx))/2
print('ring x',round(ring.x,3),'-> hull centre line',round(HULLX,3));ring.x=HULLX   # Shawn 11 Dec 03:3x: turret on the hull centre line
print('M41D scale',round(S,2),'ring',[round(x,3) for x in ring])
for k in ('M41D_turret','M41D_gun_1','M41D_gun_2'):bpy.data.objects.remove(M41.pop(k))
hull=M41['M41D_hull']
# M41D textures
def pbr(name,stem):
    m=bpy.data.materials.new(name);nt=m.node_tree;b=nt.nodes['Principled BSDF']
    def img(suf,non=False):
        t=nt.nodes.new('ShaderNodeTexImage');t.image=bpy.data.images.load(f'{SRC}/贴图_x/tex/{stem}_{suf}.png')
        if non:t.image.colorspace_settings.name='Non-Color'
        return t
    nt.links.new(img('Base_color').outputs[0],b.inputs['Base Color']);nt.links.new(img('Roughness',1).outputs[0],b.inputs['Roughness'])
    nt.links.new(img('Metallic',1).outputs[0],b.inputs['Metallic'])
    nm=nt.nodes.new('ShaderNodeNormalMap');t=img('Normal_DirectX',1);nt.links.new(t.outputs[0],nm.inputs['Color']);nt.links.new(nm.outputs[0],b.inputs['Normal'])
    return m
MAT={'M41D_chassis':pbr('m41_chassis','M41D_chassis'),'M41D_hull1':pbr('m41_hull','M41D_hull1')}
if BAKED:
    _n=next(x for x in MAT['M41D_hull1'].node_tree.nodes if x.type=='TEX_IMAGE' and 'Base_color' in x.image.name);_n.image=bpy.data.images.load(BAKED+'/FA_ROC_ROCLT_HULL_ALBEDO.png')
for o in M41.values():
    if o.name in bpy.data.objects:
        for i,s in enumerate(o.material_slots):
            k=s.material.name.split('.')[0] if s.material else ''
            if k in MAT:o.material_slots[i].material=MAT[k]
# paint colour = mean of the hull albedo
im=bpy.data.images.load(f'{SRC}/贴图_x/tex/M41D_hull1_Base_color.png');px=im.pixels[:];n=len(px)//4;st=max(1,n//20000)
PAINT=[sum(px[i*4+c] for i in range(0,n,st))/len(range(0,n,st)) for c in range(3)];print('paint',[round(c,3) for c in PAINT])
# --- M41D camo (colours sampled from M41D_hull1_Base_color turret-roof patches, sRGB): green base, brown, blue-grey; flat patches
def lin(c):return tuple(((x/12.92) if x<=0.04045 else ((x+0.055)/1.055)**2.4) for x in c)+(1,)
GREEN,BROWN,BLUE=[tuple(c*0.62 for c in lin(x)[:3])+(1,) for x in ((0.39,0.46,0.36),(0.349,0.278,0.243),(0.224,0.216,0.231))]
def camo(src):
    m=src.copy() if src else bpy.data.materials.new('camo');m.name=(src.name if src else 'era')+'_roc';nt=m.node_tree
    b=next(x for x in nt.nodes if x.type=='BSDF_PRINCIPLED');N=nt.nodes.new;L=nt.links.new
    tc=N('ShaderNodeTexCoord');mp=N('ShaderNodeMapping');mp.inputs['Scale'].default_value=(0.9,0.45,0.9);mp.inputs['Rotation'].default_value=(0,0,0.6)
    L(tc.outputs['Object'],mp.inputs[0])
    def field(seed,thr):
        nz=N('ShaderNodeTexNoise');nz.inputs['Scale'].default_value=0.62;nz.inputs['Detail'].default_value=1.5;nz.inputs['Distortion'].default_value=0.4
        nz.noise_dimensions='4D';nz.inputs['W'].default_value=seed;L(mp.outputs[0],nz.inputs['Vector'])
        cr=N('ShaderNodeValToRGB');cr.color_ramp.interpolation='CONSTANT';cr.color_ramp.elements[1].position=thr;L(nz.outputs['Fac'],cr.inputs[0]);return cr
    fb,fu=field(3.1,0.55),field(7.7,0.585)
    m1=N('ShaderNodeMix');m1.data_type='RGBA';m1.inputs[6].default_value=GREEN;m1.inputs[7].default_value=BROWN;L(fb.outputs[0],m1.inputs[0])
    m2=N('ShaderNodeMix');m2.data_type='RGBA';L(m1.outputs[2],m2.inputs[6]);m2.inputs[7].default_value=BLUE;L(fu.outputs[0],m2.inputs[0])
    out=m2.outputs[2]
    lk=b.inputs['Base Color'].links
    if lk:   # keep the Abrams surface detail: albedo luminance / its mean, 0.55..1.35
        bw=N('ShaderNodeRGBToBW');L(lk[0].from_socket,bw.inputs[0]);mr=N('ShaderNodeMapRange');mr.inputs[1].default_value=0;mr.inputs[2].default_value=2*AMEAN
        mr.inputs[3].default_value=0.3;mr.inputs[4].default_value=1.7;mr.clamp=True;L(bw.outputs[0],mr.inputs[0])
        mu=N('ShaderNodeMix');mu.data_type='RGBA';mu.blend_type='MULTIPLY';mu.inputs[0].default_value=1;L(out,mu.inputs[6]);L(mr.outputs[0],mu.inputs[7]);out=mu.outputs[2]
    L(out,b.inputs['Base Color']);return m
# --- M1A1 HC turret + MGs
before=set(bpy.data.objects);bpy.ops.import_scene.gltf(filepath=HERE+'/m1a1hc.glb');dg=bpy.context.evaluated_depsgraph_get()
new=[o for o in bpy.data.objects if o not in before];AB=[]
for o in new:
    if o.type=='MESH' and o.name.split('.')[0] in ('turret','M2','box','M240C_box'):AB.append(bake(o,dg))
for o in new:bpy.data.objects.remove(o)
_t=next(o for o in AB if o.name.startswith('turret'));_n=next(x for x in _t.material_slots[0].material.node_tree.nodes if x.type=='TEX_IMAGE');_p=_n.image.pixels[:];_k=len(_p)//4;_st=max(1,_k//40000)
AMEAN=sum(0.2126*_p[i*4]+0.7152*_p[i*4+1]+0.0722*_p[i*4+2] for i in range(0,_k,_st))/len(range(0,_k,_st));print('abrams albedo mean',round(AMEAN,3),_n.image.name)
R=Vector((0.005,-0.229,1.529))   # turret_0 bone (Abrams ring) from m1a1hc.blend
abmin=min(v.co.z for o in AB if o.name.startswith('turret') for v in o.data.vertices)
from mathutils.bvhtree import BVHTree as _BV
_b=bmesh.new()
for _o in M41.values():
    _t=bmesh.new();_t.from_mesh(_o.data);_m=bpy.data.meshes.new('t');_t.to_mesh(_m);_b.from_mesh(_m)
_bv=_BV.FromBMesh(_b);_hz=[]
for dx,dy in((0.6,0),(-0.6,0),(0,0.6),(0,-0.6)):
    _l=_bv.ray_cast(Vector((ring.x+dx,ring.y+dy,10)),Vector((0,0,-1)),20)[0]
    if _l:_hz.append(_l.z)
DECK=max(_hz) if _hz else tz;print('deck z at ring',round(DECK,3),[round(z,3) for z in _hz])
T=Matrix.Translation(Vector((ring.x,ring.y,DECK)))@Matrix.Scale(TS,4)@Matrix.Translation(-R)
for o in AB:
    o.data.transform(T)
    if o.name.startswith('turret'):
        for s_ in o.material_slots:
            m=s_.material
            if not m:continue
            if BAKED:
                nt=m.node_tree;b=next(x for x in nt.nodes if x.type=='BSDF_PRINCIPLED');lk=b.inputs['Base Color'].links
                n=lk[0].from_node if lk else None
                while n is not None and n.type!='TEX_IMAGE':n=n.inputs[0].links[0].from_node if n.inputs and n.inputs[0].links else None
                if n is not None and 'Abrams_1M' in n.image.name:n.image=bpy.data.images.load(BAKED+'/FA_ROC_ROCLT_TURRET_ALBEDO.png');print('turret albedo ->',n.image.name)
                for k_,v_ in (('Metallic',HULL_METAL),('Roughness',HULL_ROUGH)):
                    for l_ in list(b.inputs[k_].links):nt.links.remove(l_)
                    b.inputs[k_].default_value=v_
            else:s_.material=camo(m)

_tw=[v.co.x for o in AB if o.name.startswith('turret') for v in o.data.vertices];_hw=[v.co.x for o in M41.values() for v in o.data.vertices];print('turret width %.2f hull width %.2f'%(max(_tw)-min(_tw),max(_hw)-min(_hw)))
print('abrams parts',[o.name for o in AB])
# --- ERA tiles on the upper glacis: ray-cast down a grid in front of the ring, keep hits whose normal faces front-up
bm=bmesh.new();bm.from_mesh(hull.data);from mathutils.bvhtree import BVHTree;bv=BVHTree.FromBMesh(bm)
xs=[v.co.x for v in hull.data.vertices];ys=[v.co.y for v in hull.data.vertices];zs=[v.co.z for v in hull.data.vertices]
yfront=min(ys);HW=(max(xs)-min(xs))/2
pts=[]
for iy in range(60):
    y=yfront+iy*0.03
    loc,nrm,fi,d=bv.ray_cast(Vector((0,y,max(zs)+1)),Vector((0,0,-1)),5)
    if loc and nrm.y<-0.35 and nrm.z>0.3:pts.append((loc,nrm))
print('glacis hits',len(pts))
era=bpy.data.materials.new('era');era.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value=(0.10,0.12,0.085,1)
era.node_tree.nodes['Principled BSDF'].inputs['Roughness'].default_value=0.6;era.node_tree.nodes['Principled BSDF'].inputs['Metallic'].default_value=0.1
if pts:
    p0,n0=pts[0];p1,n1=pts[-1];nrm=(n0+n1).normalized();up=(p1-p0).normalized();rt=up.cross(nrm).normalized()
    span=(p1-p0).length;rows=2;cols=8;W=min(HW*1.5,2.3);tw=W/cols;th=min(0.34,span*0.85/rows);gap=0.02;dep=0.09
    ebm=bmesh.new()
    for r in range(rows):
        for c in range(cols):
            if c in (0,cols-1) and r==1:continue
            cen=p0+up*(span*0.12+(r+0.5)*th)+rt*(-W/2+(c+0.5)*tw)
            loc,nn,fi,d=bv.ray_cast(cen+nrm*0.5,-nrm,2)
            base=loc if loc else cen
            q=[base+rt*sx*(tw/2-gap)+up*sy*(th/2-gap) for sx,sy in((-1,-1),(1,-1),(1,1),(-1,1))]
            vs=[ebm.verts.new(p+nrm*0.005) for p in q]+[ebm.verts.new(p+nrm*dep) for p in q]
            for f in((0,1,2,3),(7,6,5,4),(0,4,5,1),(1,5,6,2),(2,6,7,3),(3,7,4,0)):ebm.faces.new([vs[i] for i in f])
    me=bpy.data.meshes.new('ERA');ebm.to_mesh(me);eo=bpy.data.objects.new('ERA',me);sc.collection.objects.link(eo);me.materials.append(camo(None))
    if BAKED:
        em=bpy.data.materials.new('era_baked');nt=em.node_tree;b=nt.nodes['Principled BSDF'];ti=nt.nodes.new('ShaderNodeTexImage');ti.image=bpy.data.images.load(BAKED+'/FA_ROC_ROCLT_ERA_ALBEDO.png')
        nt.links.new(ti.outputs[0],b.inputs['Base Color']);b.inputs['Roughness'].default_value=HULL_ROUGH;b.inputs['Metallic'].default_value=HULL_METAL;me.materials[0]=em
        uvl=me.uv_layers.new(name='UVMap')
        for poly in me.polygons:
            for li in poly.loop_indices:
                co=me.vertices[me.loops[li].vertex_index].co;uvl.data[li].uv=((co.x+2)/4,(co.y+2)/4)
    for p in me.polygons:p.use_smooth=False
    print('era tiles',len(me.polygons)//6,'width',round(W,2),'rows',rows)
bpy.ops.wm.save_as_mainfile(filepath=HERE+f'/{STEM}.blend')
if os.environ.get('EXPORT'):   # the game model: hull + turret + MGs + ERA as one GLB (Y-up, metres)
    import mathutils
    keep=[o for o in sc.objects if o.type=='MESH']
    for o in sc.objects:o.select_set(o in keep)
    bb=[o.matrix_world@mathutils.Vector(c) for o in keep for c in o.bound_box]
    print('EXPORT bbox x %.2f y %.2f z %.2f'%tuple(max(v[i] for v in bb)-min(v[i] for v in bb) for i in range(3)),'objects',[o.name for o in keep])
    bpy.ops.export_scene.gltf(filepath=os.environ['EXPORT'],use_selection=True,export_format='GLB',export_yup=True,export_apply=True)
    print('EXPORTED',os.environ['EXPORT']);sys.exit(0)
# --- render 3 views
sc.render.engine='CYCLES';sc.cycles.samples=48;sc.cycles.device='CPU';sc.render.resolution_x=1280;sc.render.resolution_y=800
w=bpy.data.worlds.new('w');sc.world=w;w.node_tree.nodes['Background'].inputs[0].default_value=(0.55,0.58,0.62,1);w.node_tree.nodes['Background'].inputs[1].default_value=0.9
sun=bpy.data.objects.new('sun',bpy.data.lights.new('sun','SUN'));sun.data.energy=3.5;sun.rotation_euler=(math.radians(50),0,math.radians(-40));sc.collection.objects.link(sun)
gm=bpy.data.meshes.new('g');gb=bmesh.new();bmesh.ops.create_grid(gb,x_segments=1,y_segments=1,size=30);gb.to_mesh(gm);g=bpy.data.objects.new('ground',gm);sc.collection.objects.link(g)
gmat=bpy.data.materials.new('gm');gmat.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value=(0.32,0.31,0.28,1);gm.materials.append(gmat)
cam=bpy.data.objects.new('cam',bpy.data.cameras.new('cam'));sc.collection.objects.link(cam);sc.camera=cam;cam.data.lens=50
for i,(az,el,dist) in enumerate([(-35,22,13),(-90,8,13),(30,35,12),(140,28,12),(90,8,13)]):
    a_=math.radians(az);e=math.radians(el);tgt=Vector((0,0.2,1.3))
    cam.location=tgt+Vector((math.sin(a_)*math.cos(e),-math.cos(a_)*math.cos(e),math.sin(e)))*dist
    cam.rotation_euler=(tgt-cam.location).to_track_quat('-Z','Y').to_euler()
    sc.render.filepath=HERE+f'/{STEM}_{i}.png';bpy.ops.render.render(write_still=True)
print('DONE')
