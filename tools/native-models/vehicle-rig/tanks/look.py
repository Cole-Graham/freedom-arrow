"""blender -b TANK/battle.blend --python look.py -- TANK : quick look at levels 1, 2 and the last one before a Unity run: TANK/look.png"""
import sys,os,math;sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from rc import *
C,O,IN=tank(args[0]);s=bpy.context.scene;s.render.engine='BLENDER_EEVEE';w=bpy.data.worlds.new('w');s.world=w;w.use_nodes=True;w.node_tree.nodes['Background'].inputs[0].default_value=(.75,.8,.9,1);l=bpy.data.objects.new('sun',bpy.data.lights.new('sun','SUN'));l.data.energy=3;l.rotation_euler=(.8,0,.5);s.collection.objects.link(l);c=bpy.data.objects.new('c',bpy.data.cameras.new('c'));s.collection.objects.link(c);s.camera=c;c.data.lens=60;s.render.resolution_x,s.render.resolution_y=1000,620;T=Vector((0,-.6,1.3))
for n in(1,2,3):
    for o in bpy.data.objects:
        if o.type=='MESH':o.hide_render=not o.name.endswith(f'LOD{n}')
    a,e=-.7,.28;c.location=T+13*Vector((math.cos(a)*math.cos(e),math.sin(a)*math.cos(e),math.sin(e))) if 0 else T+Vector((9,-9,3.6));c.rotation_euler=(T-c.location).to_track_quat('-Z','Y').to_euler();s.render.filepath=O+f'look_{n}.png';bpy.ops.render.render(write_still=True)
