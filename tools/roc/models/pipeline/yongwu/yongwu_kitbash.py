"""blender -b -P yongwu_kitbash.py -- OUT_STEM [turret_scale]
Yongwu Project preview (Tim Gery 11 Dec 2026 04:2x #roc): ROC M60A3 TTS hull (roc-20261125/veh/x/m60a3/m60a3.glb, turret parts removed)
+ Cheetah 105 turret, XT112 105 mm gun and RWS M2 (cheetah105-model-1209/glb/cheetah105.glb: CM105_D2_Turret/Barrel/RWS), turned to face
the M60's front (-Y) and seated on the M60A3 turret ring on the hull centre line. Metres, front -Y."""
import bpy,bmesh,sys,math,os
from mathutils import Vector,Matrix
a=sys.argv[sys.argv.index('--')+1:];STEM=a[0];TS=float(a[1]) if len(a)>1 else 1.0
W='/home/sam/tars/work/ba-dev/replicas/codex/work';HERE=os.path.dirname(os.path.abspath(__file__))
bpy.ops.wm.read_factory_settings(use_empty=True);sc=bpy.context.scene
def bake(o,dg):
    m=bpy.data.meshes.new_from_object(o.evaluated_get(dg));m.transform(o.matrix_world)
    n=bpy.data.objects.new(o.name+'_b',m);sc.collection.objects.link(n);return n
def load(path,keep):
    before=set(bpy.data.objects);bpy.ops.import_scene.gltf(filepath=path);dg=bpy.context.evaluated_depsgraph_get()
    new=[o for o in bpy.data.objects if o not in before];out={}
    for o in new:
        if o.type=='MESH' and keep(o.name):out[o.name.split('.')[0]+'_b']=bake(o,dg)
    for o in new:bpy.data.objects.remove(o)
    return out
TURRET_PARTS=('alpha','bag','barrel','gasoline','glass','m85','mg','net','rifled','turret')
m60all=load(W+'/roc-20261125/veh/x/m60a3/m60a3.glb',lambda n:n.startswith('M60A3_'))
S=100.0
for o in m60all.values():o.data.transform(Matrix.Scale(S,4))
tur=m60all['M60A3_turret_b'];tz=min(v.co.z for v in tur.data.vertices);low=[v.co for v in tur.data.vertices if v.co.z<tz+0.12];ring=sum(low,Vector())/len(low)
hull=[o for k,o in m60all.items() if k[:-2].split('_',1)[1] not in TURRET_PARTS]
hx=[v.co.x for o in hull for v in o.data.vertices];ring.x=(min(hx)+max(hx))/2
for k in list(m60all):
    if k[:-2].split('_',1)[1] in TURRET_PARTS:bpy.data.objects.remove(m60all.pop(k))
# hull deck height at the ring
from mathutils.bvhtree import BVHTree
bm=bmesh.new()
for o in hull:bm.from_mesh(o.data)
bv=BVHTree.FromBMesh(bm);hz=[]
for dx,dy in((0.7,0),(-0.7,0),(0,0.7),(0,-0.7)):
    l=bv.ray_cast(Vector((ring.x+dx,ring.y+dy,10)),Vector((0,0,-1)),20)[0]
    if l:hz.append(l.z)
DECK=tz   # turret bottoms meet: the ring hole lets deck rays fall through
ch=load(W+'/cheetah105-model-1209/glb/cheetah105.glb',lambda n:n in ('CM105_D2_Turret','CM105_D2_Barrel','CM105_D2_RWS','CM105_D2_Hull'))
chh=ch.pop('CM105_D2_Hull_b');ct=ch['CM105_D2_Turret_b']
cz=min(v.co.z for v in ct.data.vertices);cl=[v.co for v in ct.data.vertices if v.co.z<cz+0.12];cring=sum(cl,Vector())/len(cl)
# Cheetah deck height under its own ring
bm2=bmesh.new();bm2.from_mesh(chh.data);bv2=BVHTree.FromBMesh(bm2);ch_z=[]
for dx,dy in((0.6,0),(-0.6,0),(0,0.6),(0,-0.6)):
    l=bv2.ray_cast(Vector((cring.x+dx,cring.y+dy,10)),Vector((0,0,-1)),20)[0]
    if l:ch_z.append(l.z)
CDECK=cz
bpy.data.objects.remove(chh)
SHIFT=float(os.environ.get('SHIFT','0'))   # Tim Gery 11 Dec 04:3x: 'shift the turret slightly toward the front' (front = -Y)
T=Matrix.Translation(Vector((ring.x,ring.y-SHIFT,DECK)))@Matrix.Rotation(math.pi,4,'Z')@Matrix.Scale(TS,4)@Matrix.Translation(-Vector((0,cring.y,CDECK)))
for o in ch.values():o.data.transform(T)
print('M60 ring',[round(x,2) for x in ring],'deck %.2f'%DECK,'| Cheetah ring',[round(x,2) for x in cring],'deck %.2f'%CDECK)
tw=[v.co.x for o in ch.values() for v in o.data.vertices];print('turret width %.2f hull width %.2f'%(max(tw)-min(tw),max(hx)-min(hx)))
bpy.ops.wm.save_as_mainfile(filepath=HERE+f'/{STEM}.blend')
sc.render.engine='CYCLES';sc.cycles.samples=48;sc.render.resolution_x=1280;sc.render.resolution_y=800
w=bpy.data.worlds.new('w');sc.world=w;w.node_tree.nodes['Background'].inputs[0].default_value=(0.55,0.58,0.62,1);w.node_tree.nodes['Background'].inputs[1].default_value=0.9
sun=bpy.data.objects.new('sun',bpy.data.lights.new('sun','SUN'));sun.data.energy=3.5;sun.rotation_euler=(math.radians(50),0,math.radians(-40));sc.collection.objects.link(sun)
gm=bpy.data.meshes.new('g');gb=bmesh.new();bmesh.ops.create_grid(gb,x_segments=1,y_segments=1,size=30);gb.to_mesh(gm);g=bpy.data.objects.new('ground',gm);sc.collection.objects.link(g)
gmat=bpy.data.materials.new('gm');gmat.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value=(0.32,0.31,0.28,1);gm.materials.append(gmat)
cam=bpy.data.objects.new('cam',bpy.data.cameras.new('cam'));sc.collection.objects.link(cam);sc.camera=cam;cam.data.lens=50
for i,(az,el,dist) in enumerate([(-35,22,14),(-90,8,15),(30,35,13),(140,28,14)]):
    a_=math.radians(az);e=math.radians(el);tgt=Vector((0,0,1.5))
    cam.location=tgt+Vector((math.sin(a_)*math.cos(e),-math.cos(a_)*math.cos(e),math.sin(e)))*dist
    cam.rotation_euler=(tgt-cam.location).to_track_quat('-Z','Y').to_euler()
    sc.render.filepath=HERE+f'/{STEM}_{i}.png';bpy.ops.render.render(write_still=True)
print('DONE')
