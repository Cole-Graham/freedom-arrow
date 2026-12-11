"""blender -b yw_v4.blend -P render4.py -- STEM : 4 standard preview views (same cameras/lights as yongwu_kitbash.py).
v4 = v2 (turret 0.4 m forward) + Tim Gery 11 Dec 04:4x: gunner's sight moved from the front-left armour notch to the roof beside the RWS
(steps: /tmp/yw3/move.py, patch.py; notch capped with an armour plate, sight housing in turret green)."""
import bpy,bmesh,sys,math,os
from mathutils import Vector
STEM=sys.argv[sys.argv.index('--')+1];HERE=os.path.dirname(os.path.abspath(__file__));sc=bpy.context.scene
sc.render.engine='CYCLES';sc.cycles.samples=48;sc.render.resolution_x=1280;sc.render.resolution_y=800
w=bpy.data.worlds.new('w');sc.world=w;w.use_nodes=True;w.node_tree.nodes['Background'].inputs[0].default_value=(0.55,0.58,0.62,1);w.node_tree.nodes['Background'].inputs[1].default_value=0.9
sun=bpy.data.objects.new('sun',bpy.data.lights.new('sun','SUN'));sun.data.energy=3.5;sun.rotation_euler=(math.radians(50),0,math.radians(-40));sc.collection.objects.link(sun)
gm=bpy.data.meshes.new('g');gb=bmesh.new();bmesh.ops.create_grid(gb,x_segments=1,y_segments=1,size=30);gb.to_mesh(gm);g=bpy.data.objects.new('ground',gm);sc.collection.objects.link(g)
gmat=bpy.data.materials.new('gm');gmat.use_nodes=True;gmat.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value=(0.32,0.31,0.28,1);gm.materials.append(gmat)
cam=bpy.data.objects.new('cam',bpy.data.cameras.new('cam'));sc.collection.objects.link(cam);sc.camera=cam;cam.data.lens=50
for i,(az,el,dist) in enumerate([(-35,22,14),(-90,8,15),(30,35,13),(140,28,14)]):
    a_=math.radians(az);e=math.radians(el);tgt=Vector((0,0,1.5))
    cam.location=tgt+Vector((math.sin(a_)*math.cos(e),-math.cos(a_)*math.cos(e),math.sin(e)))*dist
    cam.rotation_euler=(tgt-cam.location).to_track_quat('-Z','Y').to_euler()
    sc.render.filepath=HERE+f'/{STEM}_{i}.png';bpy.ops.render.render(write_still=True)
