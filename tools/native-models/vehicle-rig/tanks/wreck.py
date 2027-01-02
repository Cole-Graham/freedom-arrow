"""blender -b TANK/battle.blend --python wreck.py -- TANK : the tank's own wreck from its own meshes: hull burnt out and sunk, left track off and on the ground, two wheels gone. The turret is not in it: as on the base game's Abrams it flies off by itself in the burnt paint made here. Writes fbx/Destroyed_<name>.fbx, tex/<name>_wreck_c.png"""
import sys,os;sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from rc import *
import math;from mathutils import Quaternion
C,O,IN=tank(args[0]);K=C['name'];H_=bpy.data.objects[K];s=bpy.context.scene
def rot(b,ax,d):p=H_.pose.bones[b];p.rotation_mode='QUATERNION';p.rotation_quaternion=Quaternion(ax,math.radians(d))@p.rotation_quaternion
rot('body',(0,0,1),2.0);rot('body',(1,0,0),1.0);H_.pose.bones['body'].location=(0,-.10,0)
NR=json.load(open(O+'joints.json'))['roadL'];WH=bool(C.get('wheeled'))
for b,d in(('L001',.04),('L002',-.02),(f'R{min(4,NR):03d}',.05),(f'R{NR-1:03d}',-.02)):H_.pose.bones[b].location=(0,d,0)
GONE={'LR003',f'RR{NR-1:03d}'};made=[];bpy.context.view_layer.update();dg=bpy.context.evaluated_depsgraph_get()
def take(names):
    V=[];N=[];U=[];F=[];M=[];k=0
    for n in names:
        o=bpy.data.objects[n];g={x.index:x.name for x in o.vertex_groups};e=o.evaluated_get(dg);me=e.to_mesh();me.calc_loop_triangles();gone=np.array([any(g[q.group] in GONE and q.weight>.02 for q in v.groups) for v in o.data.vertices]);mw=H_.matrix_world.inverted()@e.matrix_world
        co=np.array([mw@v.co for v in me.vertices]);uv=np.zeros(len(me.loops)*2,'f4');me.uv_layers[0].data.foreach_get('uv',uv);uv=uv.reshape(-1,2);nm=np.array([tuple(x.vector) for x in me.corner_normals]);R=np.array(mw.to_3x3());R=R/np.linalg.norm(R[0])
        for t in me.loop_triangles:
            if gone[list(t.vertices)].any():continue
            V+=[co[i] for i in t.vertices];N+=[nm[l]@R.T for l in t.loops];q=uv[list(t.loops)];U+=list(q-np.floor(q.min(0)+1e-4) if 'Track' not in n else q);F.append((k,k+1,k+2));k+=3;M.append(int('Track' in n))
        e.to_mesh_clear()
    return [np.array(x) for x in(V,N,U,F,M)]
def strip(n,seed):
    z=np.linspace(3.2,-2.3,n+1);x=-2.5-.35*np.sin((z-2.6)*.55)-.12*np.sin(z*2);h=.05+.03*np.abs(np.sin(z*3+seed));t=np.gradient(np.stack([x,z],1),axis=0);t/=np.linalg.norm(t,axis=1,keepdims=True);r=np.stack([-t[:,1],t[:,0]],1)*.3;V=[];U=[];F=[];u0,u1=C['strip']['u'];d=C['strip']['v']
    for i in range(n):a=[(x[j]+q*r[j,0],h[j],z[j]+q*r[j,1]) for j,q in((i,-1),(i,1),(i+1,1),(i+1,-1))];v0,v1=(z[0]-z[i])*d,(z[0]-z[i+1])*d;l=len(V);V+=a;U+=[(u0,v0),(u1,v0),(u1,v1),(u0,v1)];F+=[(l,l+1,l+2),(l,l+2,l+3)]
    V,F=np.array(V)*[-1,1,1],np.array(F);g=np.cross(V[F[:,1]]-V[F[:,0]],V[F[:,2]]-V[F[:,0]]);F=np.where(g[:,1:2]<0,F[:,::-1],F);return V,np.tile([0,1.,0],(len(V),1)),np.array(U),F,np.ones(len(F),int)
bt=bpy.data.objects['Chassis_LOD0'].data.materials[0];tr=None if WH else bpy.data.objects['L_Track_LOD0'].data.materials[0]
def obj(name,P):
    V,N,U,F,M=P;me=bpy.data.meshes.new(name);me.from_pydata(V.tolist(),[],F.tolist());u=me.uv_layers.new(name='UVMap');u.data.foreach_set('uv',U[F.ravel()].ravel());me.materials.append(bt)
    if tr is not None:me.materials.append(tr)
    me.polygons.foreach_set('material_index',M.tolist());me.polygons.foreach_set('use_smooth',[True]*len(F));me.normals_split_custom_set([tuple(N[i]) for i in F.ravel()]);o=bpy.data.objects.new(name,me);s.collection.objects.link(o);return o
def add(a,b):k=len(a[0]);return [np.concatenate([a[i],b[i]]) for i in range(3)]+[np.concatenate([a[3],b[3]+k]),np.concatenate([a[4],b[4]])]
whole=obj('whole',take(['Chassis_LOD0','turret_LOD0']))      # for the burnt sheet: hull and turret
for L,src in((0,'LOD1'),(1,'LOD2')):o=obj(f'Destroyed_{K}_LOD{L}',take([f'Chassis_{src}']) if WH else add(take([f'Chassis_{src}',f'R_Track_{src}']),strip((30,12)[L],L)));made.append(o);print('WRK',o.name,len(o.data.polygons))
v=np.array([x.co for x in made[1].data.vertices]);v=v[np.abs(v[:,0])<1.95];bm=bmesh.new();[bm.verts.new(x) for x in v];bmesh.ops.convex_hull(bm,input=bm.verts);bmesh.ops.delete(bm,geom=[q for q in bm.verts if not q.link_faces],context='VERTS');me=bpy.data.meshes.new('l3');bm.to_mesh(me);t=bpy.data.objects.new('l3',me);s.collection.objects.link(t);d=t.modifiers.new('d','DECIMATE');d.ratio=60/max(60,len(me.polygons));e=t.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh();e.calc_loop_triangles()
V=np.array([e.vertices[i].co[:] for q in e.loop_triangles for i in q.vertices]);N=np.repeat(np.array([q.normal[:] for q in e.loop_triangles]),3,0);a=made[1].data;big=max((p for p in a.polygons if p.material_index==0),key=lambda p:p.area);uvb=np.mean([a.uv_layers[0].data[i].uv[:] for i in big.loop_indices],0);l3=obj(f'Destroyed_{K}_LOD2',(V,N,np.tile(uvb,(len(V),1)),np.arange(len(V)).reshape(-1,3),np.zeros(len(V)//3,int)));bpy.data.objects.remove(t);print('WRK',l3.name,len(V)//3)
for o in list(bpy.data.objects):
    if o not in made+[l3,whole]:bpy.data.objects.remove(o)
for m in made+[l3,whole]:m.matrix_world=HOLD
def burnt(name,src,px,ob,slot):
    m=bpy.data.materials.new('b_'+name);m.use_nodes=True;t=m.node_tree;N=t.nodes;ln=t.links.new;n=lambda k,**a:(lambda q:([setattr(q,x,y) for x,y in a.items()],q)[1])(N.new(k))
    im=n('ShaderNodeTexImage');im.image=bpy.data.images.load(src,check_existing=True);co=n('ShaderNodeTexCoord');big=n('ShaderNodeTexNoise');big.inputs['Scale'].default_value=1.7;big.inputs['Detail'].default_value=8;fine=n('ShaderNodeTexNoise');fine.inputs['Scale'].default_value=11;fine.inputs['Detail'].default_value=10
    for q in(big,fine):ln(co.outputs['Object'],q.inputs['Vector'])
    def ramp(src_,a,b,ca,cb):r=n('ShaderNodeValToRGB');r.color_ramp.elements[0].position=a;r.color_ramp.elements[1].position=b;r.color_ramp.elements[0].color=(*ca,1);r.color_ramp.elements[1].color=(*cb,1);ln(src_,r.inputs[0]);return r.outputs[0]
    def mix(f,a,b):q=n('ShaderNodeMix',data_type='RGBA',blend_type='MIX');ln(f,q.inputs[0]);ln(a,q.inputs[6]);ln(b,q.inputs[7]);return q.outputs[2]
    bw=n('ShaderNodeRGBToBW');ln(im.outputs[0],bw.inputs[0]);base=ramp(bw.outputs[0],.02,.32,(.012,.011,.011),(.075,.07,.064));rust=ramp(fine.outputs[0],.35,.7,(.035,.014,.007),(.15,.062,.028));ash=ramp(fine.outputs[0],.4,.75,(.05,.048,.045),(.17,.163,.155))
    c=mix(ramp(big.outputs[0],.50,.66,(0,0,0),(.8,.8,.8)),base,rust);inv=n('ShaderNodeMath',operation='SUBTRACT');inv.inputs[0].default_value=1;ln(big.outputs[0],inv.inputs[1]);c=mix(ramp(inv.outputs[0],.57,.70,(0,0,0),(.6,.6,.6)),c,ash)
    E=n('ShaderNodeEmission');ln(c,E.inputs[0]);ln(E.outputs[0],N['Material Output'].inputs[0]);out=bpy.data.images.new(name,*px);q=n('ShaderNodeTexImage');q.image=out;N.active=q;c_=ob.copy();c_.data=ob.data.copy();s.collection.objects.link(c_);bm=bmesh.new();bm.from_mesh(c_.data);bmesh.ops.delete(bm,geom=[f for f in bm.faces if f.material_index!=slot],context='FACES');[setattr(f,'material_index',0) for f in bm.faces];bm.to_mesh(c_.data);c_.data.materials.clear();c_.data.materials.append(m);bpy.context.view_layer.update()
    s.render.engine='CYCLES';s.cycles.samples=4;s.render.bake.margin=8;s.render.bake.use_selected_to_active=False;bpy.ops.object.select_all(action='DESELECT');c_.select_set(True);bpy.context.view_layer.objects.active=c_;bpy.ops.object.bake(type='EMIT');out.filepath_raw=O+f'tex/{name}.png';out.file_format='PNG';out.save();bpy.data.objects.remove(c_);print('WRK sheet',name,np.array(out.pixels[:]).reshape(-1,4).mean(0).round(3).tolist());return material(name.replace('_c',''),O+f'tex/{name}.png',None)
os.makedirs(O+'tex',exist_ok=True);g=O+'png/'+C['battle']+'_';w=burnt(K+'_wreck_c',g+C.get('wreck_tex','tex0')+'.png',(1024,1024),whole,0);tk=None if WH else burnt(K+'_wreck_track_c',O+f'tex/{K}_Track_c.png' if 'links' in C else g+C['track_tex']+'.png',(512,128) if 'links' in C else (512,512),made[0],1)
for o in made:
    o.data.materials[0]=w
    if tk is not None:o.data.materials[1]=tk
l3.data.materials.clear();l3.data.materials.append(w);bpy.data.objects.remove(whole);bpy.ops.object.select_all(action='DESELECT');[o.select_set(True) for o in made+[l3]];bpy.context.view_layer.objects.active=made[0]
bpy.ops.export_scene.fbx(filepath=O+f'fbx/Destroyed_{K}.fbx',use_selection=True,object_types={'MESH'},apply_scale_options='FBX_SCALE_ALL',axis_forward='-Z',axis_up='Y',use_tspace=True,bake_anim=False,path_mode='STRIP');print('WRK DONE')
