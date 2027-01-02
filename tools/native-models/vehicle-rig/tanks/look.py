"""blender -b TANK/battle.blend --python look.py -- TANK : quick look at levels 1, 2 and the last one before a Unity run: TANK/look.png"""
import sys,os,math;sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from rc import *
C,O,IN=tank(args[0]);s=bpy.context.scene;s.render.engine='BLENDER_EEVEE';w=bpy.data.worlds.new('w');s.world=w;w.use_nodes=True;w.node_tree.nodes['Background'].inputs[0].default_value=(.75,.8,.9,1);l=bpy.data.objects.new('sun',bpy.data.lights.new('sun','SUN'));l.data.energy=3;l.rotation_euler=(.8,0,.5);s.collection.objects.link(l);c=bpy.data.objects.new('c',bpy.data.cameras.new('c'));s.collection.objects.link(c);s.camera=c;c.data.lens=60;s.render.resolution_x,s.render.resolution_y=1000,620
pts=[o.matrix_world@Vector(b) for o in bpy.data.objects if o.type=='MESH' and o.name.endswith('LOD1') for b in o.bound_box]
if pts:
    lo=Vector([min(p[i] for p in pts) for i in range(3)]);hi=Vector([max(p[i] for p in pts) for i in range(3)]);T=(lo+hi)/2;vd=Vector((9,-9,3.6)).normalized()
    q=(-vd).to_track_quat('-Z','Y');rx=q@Vector((1,0,0));ry=q@Vector((0,1,0))
    mx=max(abs((p-T).dot(rx)) for p in pts);my=max(abs((p-T).dot(ry)) for p in pts);mz=max((p-T).dot(vd) for p in pts)
    dist=max(13.2,mz+1.12*max(mx/(18./60.),my/(11.16/60.)));off=vd*dist
else:T=Vector((0,-.6,1.3));off=Vector((9,-9,3.6))
for n in(1,2,3):
    for o in bpy.data.objects:
        if o.type=='MESH':o.hide_render=not o.name.endswith(f'LOD{n}')
    c.location=T+off;c.rotation_euler=(T-c.location).to_track_quat('-Z','Y').to_euler();s.render.filepath=O+f'look_{n}.png';bpy.ops.render.render(write_still=True)
