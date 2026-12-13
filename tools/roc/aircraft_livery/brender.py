"""Blender (background) preview: blender -b -P brender.py -- MESH.npz ALBEDO.png OUTPREFIX [views] [res]
views: comma list of left,right,top,q3 (3/4 front-left), q3r (3/4 front-right), bottom. Unity (x,y,z) -> Blender (x,z,y). Nose = +z."""
import bpy,sys,numpy as np,math,os
from mathutils import Vector
a=sys.argv[sys.argv.index('--')+1:];mesh,alb,out=a[0],a[1],a[2];views=(a[3] if len(a)>3 else 'left,right,top,q3').split(',');res=int(a[4]) if len(a)>4 else 1400
bpy.ops.wm.read_factory_settings(use_empty=True);sc=bpy.context.scene
def obj(npz,mat):
    d=np.load(npz);V=d['V'].astype(float);V=V[:,[0,2,1]];F=d['F'];UV=d['UV']
    me=bpy.data.meshes.new('m');me.from_pydata(V.tolist(),[],F[:,::-1].tolist());me.update()
    uvl=me.uv_layers.new();uvl.data.foreach_set('uv',UV[F[:,::-1]].reshape(-1).astype(np.float32))
    o=bpy.data.objects.new('o',me);sc.collection.objects.link(o);o.data.materials.append(mat)
    for p in me.polygons:p.use_smooth=True
    return o,V
m=bpy.data.materials.new('paint');m.use_nodes=True;nt=m.node_tree;b=nt.nodes['Principled BSDF']
t=nt.nodes.new('ShaderNodeTexImage');t.image=bpy.data.images.load(os.path.abspath(alb));t.interpolation='Cubic'
nt.links.new(t.outputs['Color'],b.inputs['Base Color']);b.inputs['Roughness'].default_value=0.55;b.inputs['Metallic'].default_value=0.0
o,V=obj(mesh,m)
g=mesh.replace('.npz','_glass.npz')
if os.path.exists(g):
    gm=bpy.data.materials.new('glass');gm.use_nodes=True;gb=gm.node_tree.nodes['Principled BSDF'];gb.inputs['Base Color'].default_value=(0.05,0.07,0.09,1);gb.inputs['Roughness'].default_value=0.08;gb.inputs['Metallic'].default_value=0.6
    obj(g,gm)
lo,hi=V.min(0),V.max(0);c=(lo+hi)/2;ext=hi-lo;L=max(ext)
w=bpy.data.worlds.new('w');sc.world=w;w.use_nodes=True;w.node_tree.nodes['Background'].inputs['Color'].default_value=(0.62,0.66,0.7,1);w.node_tree.nodes['Background'].inputs['Strength'].default_value=0.9
sd=bpy.data.lights.new('sun','SUN');sd.energy=3.2;sun=bpy.data.objects.new('sun',sd);sc.collection.objects.link(sun);sun.rotation_euler=(math.radians(40),math.radians(15),math.radians(35))
sc.render.engine='CYCLES';sc.cycles.samples=int(os.environ.get('SAMPLES','24'));sc.cycles.use_denoising=True;sc.cycles.device='CPU';sc.render.threads_mode='FIXED';sc.render.threads=int(os.environ.get('THREADS','4'))
sc.view_settings.view_transform='Standard';sc.render.film_transparent=False
cd=bpy.data.cameras.new('c');cam=bpy.data.objects.new('c',cd);sc.collection.objects.link(cam);sc.camera=cam
V3={'left':((-1,0,0),'ORTHO',(ext[1],ext[2])),'right':((1,0,0),'ORTHO',(ext[1],ext[2])),'top':((0,0,1),'ORTHO',(ext[0],ext[1])),'bottom':((0,0,-1),'ORTHO',(ext[0],ext[1])),
    'q3':((-1,0.9,0.45),'PERSP',None),'q3r':((1,0.9,0.45),'PERSP',None),'tail':((-1,-0.25,0.15),'PERSP',None),'tailr':((1,-0.25,0.15),'PERSP',None)}
for v in views:
    d,typ,fit=V3[v];dv=Vector(d).normalized();cam.location=Vector(c)+dv*L*2.2
    up=Vector((0,1,0)) if v in('top','bottom') else Vector((0,0,1))
    cam.rotation_euler=(-dv).to_track_quat('-Z','Y' if v in('top','bottom') else 'Y').to_euler()
    if v in('top',):cam.rotation_euler=(0,0,0)
    if v=='bottom':cam.rotation_euler=(math.pi,0,0)
    cd.type=typ;cd.clip_end=L*10
    if typ=='ORTHO':
        aspect=fit[0]/max(fit[1],1e-3);sc.render.resolution_x=res;sc.render.resolution_y=max(200,int(res/aspect*1.08)) if v not in('top','bottom') else res
        cd.ortho_scale=max(fit)*1.06
        if v in('top','bottom'):sc.render.resolution_x=int(res*ext[0]/ext[1])+40;sc.render.resolution_y=res;cd.ortho_scale=ext[1]*1.06
    else:sc.render.resolution_x=res;sc.render.resolution_y=int(res*0.62);cd.lens=50;cam.location=Vector(c)+dv*L*1.55
    sc.render.filepath=os.path.abspath(f'{out}_{v}.png');bpy.ops.render.render(write_still=True)
    import json;json.dump(dict(view=v,type=typ,c=list(c),scale=cd.ortho_scale,W=sc.render.resolution_x,H=sc.render.resolution_y),open(os.path.abspath(f'{out}_{v}.json'),'w'))
