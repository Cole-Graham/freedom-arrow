"""blender -b ajax_X.blend -P pose.py -- OUT AZ EL ZOOM rest|move [cage] [rws] [lod] [tx ty tz]: turns the turret, raises the gun, moves the wheels and the antennas"""
import bpy,sys,math
from mathutils import Vector,Quaternion,Matrix
a=sys.argv[sys.argv.index('--')+1:];out,az,el,zoom,mode=a[0],float(a[1]),float(a[2]),float(a[3]),a[4];arm='cage' in a;RW='rws' in a;lod=next((x for x in a if x.startswith('LOD')),'LOD0');aim=[float(x) for x in a[-3:]] if a[-1].replace('.','').replace('-','').isdigit() and len(a)>7 else None
s=bpy.context.scene;wreck='Destroyed_Ajax_LOD0' in bpy.data.objects
if not wreck:H,T=bpy.data.objects['UK_Ajax'],bpy.data.objects['UK_Ajax_turret_'+('rws' if RW else 'sight')]
def rot(o,b,ax,deg):p=o.pose.bones[b];p.rotation_mode='QUATERNION';p.rotation_quaternion=Quaternion(ax,math.radians(deg))
if mode=='move' and not wreck:
    rot(T,'turret_0',(0,1,0),-55);rot(T,'weapon_0_1_2',(1,0,0),-20)
    if not RW:rot(T,'scope00',(0,1,0),-60)
    for i,d in enumerate((.16,-.05,.1,0,-.1,.12,-.04)):
        for q in'LR':H.pose.bones[f'{q}{i+1:03d}'].location=(0,d,0)
    T.pose.bones['antenna01'].location=(.35,0,-.3)
for o in bpy.data.objects:
    if o.type=='MESH':n=o.name.split('.')[0];o.hide_render=not n.endswith(lod) or n.startswith('BaseArmor' if arm else 'Brat') or n.startswith('UK_') or n.startswith('sight_' if RW else 'rws_')
w=s.world=bpy.data.worlds.new('w');w.use_nodes=True;w.node_tree.nodes['Background'].inputs[0].default_value=(.75,.8,.88,1);w.node_tree.nodes['Background'].inputs[1].default_value=.7
l=bpy.data.objects.new('sun',bpy.data.lights.new('sun','SUN'));l.data.energy=3.5;l.data.angle=.05;l.rotation_euler=(math.radians(45),math.radians(15),math.radians(az+25));s.collection.objects.link(l)
bpy.ops.mesh.primitive_plane_add(size=60);g=bpy.context.object;gm=bpy.data.materials.new('g');gm.use_nodes=True;gm.node_tree.nodes['Principled BSDF'].inputs[0].default_value=(.32,.31,.28,1);g.data.materials.append(gm)
c=Vector((0,.0,1.25)) if not aim else Vector((-aim[0],-aim[2],aim[1]))
cam=bpy.data.objects.new('cam',bpy.data.cameras.new('cam'));s.collection.objects.link(cam);s.camera=cam;cam.data.lens=60;A,E=math.radians(az),math.radians(el);d=Vector((math.sin(A)*math.cos(E),-math.cos(A)*math.cos(E),math.sin(E)));cam.location=c+d*15/zoom;cam.rotation_euler=(-d).to_track_quat('-Z','Y').to_euler()
s.render.engine='CYCLES';s.cycles.samples=24;s.cycles.use_denoising=True;s.cycles.device='CPU';s.render.threads_mode='FIXED';s.render.threads=8;s.render.resolution_x,s.render.resolution_y=1280,800;s.view_settings.view_transform='Standard';s.render.filepath=out;bpy.ops.render.render(write_still=True)
