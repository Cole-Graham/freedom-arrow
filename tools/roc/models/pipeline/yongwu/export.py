"""blender -b yw_v14.blend -P export.py -- OUT.glb
The Yongwu game model (variant of the ROC M60A3 TTS card): every mesh of v14 as one GLB (Y-up), in the same frame as the M60A3 model.
famconv centres a model on its bounding box (x, z centre, lowest y) and scales its length to --length, so the Yongwu gets one 1 cm
triangle at each end of the box that makes it centre on the M60A3's centre, and the printed LENGTH keeps the M60A3's scale
(measured: the M60A3 .fam spans the GLB box at scale 1). Then the two models sit and scale the same on the same stand-in."""
import bpy,sys,mathutils
from mathutils import Vector
OUT=sys.argv[sys.argv.index('--')+1];M60='/home/sam/tars/work/ba-dev/replicas/codex/work/roc-20261125/veh/x/m60a3/m60a3.glb';L60=7.3
sc=bpy.context.scene;mine=[o for o in sc.objects if o.type=='MESH']
def box(objs):
    p=[o.matrix_world@Vector(c) for o in objs for c in o.bound_box];return Vector([min(v[i] for v in p) for i in range(3)]),Vector([max(v[i] for v in p) for i in range(3)])
before=set(bpy.data.objects);bpy.ops.import_scene.gltf(filepath=M60);new=[o for o in bpy.data.objects if o not in before]
lo,hi=box([o for o in new if o.type=='MESH']);lo*=100;hi*=100   # the kitbash frame is the M60A3 GLB x100 (yongwu_kitbash.py)
for o in new:bpy.data.objects.remove(o)
ylo,yhi=box(mine);c=(lo+hi)/2
print('M60A3 box',[round(v,3) for v in lo],[round(v,3) for v in hi],'| Yongwu box',[round(v,3) for v in ylo],[round(v,3) for v in yhi])
# pad x (width) and y (length, Blender) symmetric about the M60A3 centre; z (height) lowest point must already match
ex=max(c.x-ylo.x,yhi.x-c.x);ey=max(c.y-ylo.y,yhi.y-c.y)
assert abs(ylo.z-lo.z)<0.01,('lowest point differs',ylo.z,lo.z)
body=bpy.data.objects['M60A3_body_b'];me=body.data;inv=body.matrix_world.inverted()
pts=[Vector((c.x-ex,c.y-ey,ylo.z+0.3)),Vector((c.x+ex,c.y+ey,ylo.z+0.3))]
import bmesh
bm=bmesh.new();bm.from_mesh(me)
for p in pts:
    q=inv@p;vs=[bm.verts.new(q),bm.verts.new(inv@(p+Vector((0.01 if p.x<c.x else -0.01,0,0)))),bm.verts.new(inv@(p+Vector((0,0,0.01))))];f=bm.faces.new(vs);f.material_index=0
bm.to_mesh(me)
vb=[o.matrix_world@v.co for o in mine for v in o.data.vertices]   # vertices, not bound_box: bound_box is stale after the edit
plo=Vector([min(v[i] for v in vb) for i in range(3)]);phi=Vector([max(v[i] for v in vb) for i in range(3)]);pc=(plo+phi)/2
LEN=(phi.y-plo.y)   # the M60A3 .fam is at scale 1 (its length 9.44 = the GLB box); --length = own length keeps scale 1
print('padded centre x %.4f y %.4f (M60A3 %.4f %.4f) | length %.3f vs M60A3 %.3f -> LENGTH %.3f'%(pc.x,pc.y,c.x,c.y,phi.y-plo.y,hi.y-lo.y,LEN))
print('tris',sum(len(o.data.loop_triangles) if (o.data.calc_loop_triangles() or True) else 0 for o in mine))
for o in sc.objects:o.select_set(o in mine)
bpy.ops.export_scene.gltf(filepath=OUT,use_selection=True,export_format='GLB',export_yup=True,export_apply=True)
print('EXPORTED',OUT,'LENGTH %.3f'%LEN)
