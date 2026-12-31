"""blender -b ares_battle.blend -P wreck.py : the Ares's own wreck, from its own meshes: burnt out, a track off, two wheels gone, door hanging open, station knocked round. One sheet, two levels + a simple last level"""
import sys;sys.path.insert(0,'/home/sam/tars/work/ba-dev/replicas/codex/work/ares-native')
from common import *
import math
from mathutils import Quaternion
H,T=bpy.data.objects['UK_Ares'],bpy.data.objects['UK_Ares_station'];s=bpy.context.scene
def rot(o,b,ax,d):p=o.pose.bones[b];p.rotation_mode='QUATERNION';p.rotation_quaternion=Quaternion(ax,math.radians(d))@p.rotation_quaternion
for o in(H,T):rot(o,'body',(0,0,1),2.2);rot(o,'body',(1,0,0),1.0);o.pose.bones['body'].location=(0,-.13,0)
rot(T,'turret_0',(0,1,0),63);rot(T,'weapon_0',(1,0,0),17);rot(H,'door',(0,1,0),78);rot(H,'door',(0,0,1),-5)
for b,d in(('L001',.04),('L002',-.02),('R004',.05),('R007',-.02)):H.pose.bones[b].location=(0,d,0)
GONE={'LR003','RR006','antenna_0','antenna_1'};made=[]
bpy.context.view_layer.update();dg=bpy.context.evaluated_depsgraph_get()
def take(names):
    V=[];N=[];U=[];F=[];M=[];k=0
    for n in names:
        o=bpy.data.objects[n];g={x.index:x.name for x in o.vertex_groups};e=o.evaluated_get(dg);me=e.to_mesh();me.calc_loop_triangles();gone=np.array([any(g[q.group] in GONE and q.weight>.02 for q in v.groups) for v in o.data.vertices]);mw=H.matrix_world.inverted()@e.matrix_world
        co=np.array([mw@v.co for v in me.vertices]);uv=np.zeros((len(me.loops)*2),'f4');me.uv_layers[0].data.foreach_get('uv',uv);uv=uv.reshape(-1,2);nm=np.array([tuple(x.vector) for x in me.corner_normals]);R=np.array(mw.to_3x3());R=R/np.linalg.norm(R[0]);trk='Track' in n
        for t in me.loop_triangles:
            if gone[list(t.vertices)].any():continue
            c=co[list(t.vertices)].mean(0)
            if abs(c[0])>1.75 and c[1]>1.7 and 2.2<c[2]<2.95:continue          # mirrors
            V+=[co[i] for i in t.vertices];N+=[nm[l]@R.T for l in t.loops];U+=[uv[l] for l in t.loops];F.append((k,k+1,k+2));k+=3;M.append(int(trk))
        e.to_mesh_clear()
    return map(np.array,(V,N,U,F,M))
def strip(n,seed):
    """the lost left track on the ground beside the vehicle"""
    z=np.linspace(2.6,-3.4,n+1);x=-2.35-.35*np.sin((z-2.6)*.55)-.12*np.sin(z*2);h=.035+.03*np.abs(np.sin(z*3+seed));t=np.gradient(np.stack([x,z],1),axis=0);t/=np.linalg.norm(t,axis=1,keepdims=True);r=np.stack([-t[:,1],t[:,0]],1)*.288;V=[];U=[];F=[]
    for i in range(n):
        a=[(x[j]+q*r[j,0],h[j],z[j]+q*r[j,1]) for j,q in((i,-1),(i,1),(i+1,1),(i+1,-1))];v0,v1=z[0]-z[i],z[0]-z[i+1];l=len(V);V+=a;U+=[(0,v0/.34),(.5,v0/.34),(.5,v1/.34),(0,v1/.34)];F+=[(l,l+1,l+2),(l,l+2,l+3)]
    V,F=np.array(V)*[-1,1,1],np.array(F);g=np.cross(V[F[:,1]]-V[F[:,0]],V[F[:,2]]-V[F[:,0]])
    F=np.where(g[:,1:2]<0,F[:,::-1],F);return V,np.tile([0,1.,0],(len(V),1)),np.array(U),F,np.ones(len(F),int)
bt,tr=bpy.data.materials['UK_Ares_battle'],bpy.data.materials['UK_Ares_Track']
for L,src in((0,'LOD1'),(1,'LOD2')):
    a=list(take([f'{n}_{src}' for n in('Chassis','R_Track','BaseArmor','turret_0')]));b=strip((30,12)[L],L);k=len(a[0]);V,N,U=[np.concatenate([a[i],b[i]]) for i in range(3)];F=np.concatenate([a[3],b[3]+k]);M=np.concatenate([a[4],b[4]])
    me=bpy.data.meshes.new(f'Destroyed_Ares_LOD{L}');me.from_pydata(V.tolist(),[],F.tolist());u=me.uv_layers.new(name='UVMap');u.data.foreach_set('uv',U[F.ravel()].ravel());me.materials.append(bt);me.materials.append(tr);me.polygons.foreach_set('material_index',M.tolist());me.polygons.foreach_set('use_smooth',[True]*len(F));me.normals_split_custom_set([tuple(N[i]) for i in F.ravel()])
    o=bpy.data.objects.new(me.name,me);s.collection.objects.link(o);made.append(o);print('WRK',me.name,len(F))
l3=bpy.data.objects['LOD3'].copy();l3.data=l3.data.copy();l3.name='Destroyed_Ares_LOD2';l3.parent=None;l3.modifiers.clear();l3.vertex_groups.clear();l3.matrix_world=Matrix.Translation((0,-.13,0)) if 0 else Matrix.Identity(4);s.collection.objects.link(l3);l3.data.name=l3.name
for o in list(bpy.data.objects):
    if o not in made and o is not l3:bpy.data.objects.remove(o)
for m in made+[l3]:m.matrix_world=HOLD
# burnt sheet: soot, rust and ash laid over the vehicle in space (no seams), baked onto its own layout
def burnt(name,src,nrm,px,ob,slot):
    m=bpy.data.materials.new('b_'+name);m.use_nodes=True;t=m.node_tree;N=t.nodes;ln=t.links.new;n=lambda k,**a:(lambda q:([setattr(q,x,y) for x,y in a.items()],q)[1])(N.new(k))
    im=n('ShaderNodeTexImage');im.image=bpy.data.images.load(src,check_existing=True);co=n('ShaderNodeTexCoord');big=n('ShaderNodeTexNoise');big.inputs['Scale'].default_value=1.7;big.inputs['Detail'].default_value=8;fine=n('ShaderNodeTexNoise');fine.inputs['Scale'].default_value=11;fine.inputs['Detail'].default_value=10
    for q in(big,fine):ln(co.outputs['Object'],q.inputs['Vector'])
    def ramp(src_,a,b,ca,cb):r=n('ShaderNodeValToRGB');r.color_ramp.elements[0].position=a;r.color_ramp.elements[1].position=b;r.color_ramp.elements[0].color=(*ca,1);r.color_ramp.elements[1].color=(*cb,1);ln(src_,r.inputs[0]);return r.outputs[0]
    def mix(f,a,b,mode='MIX'):q=n('ShaderNodeMix',data_type='RGBA',blend_type=mode);ln(f,q.inputs[0]) if not isinstance(f,float) else setattr(q.inputs[0],'default_value',f);ln(a,q.inputs[6]);ln(b,q.inputs[7]);return q.outputs[2]
    bw=n('ShaderNodeRGBToBW');ln(im.outputs[0],bw.inputs[0]);base=ramp(bw.outputs[0],.02,.32,(.012,.011,.011),(.075,.07,.064))
    rust=ramp(fine.outputs[0],.35,.7,(.035,.014,.007),(.15,.062,.028));ash=ramp(fine.outputs[0],.4,.75,(.05,.048,.045),(.17,.163,.155))
    c=mix(ramp(big.outputs[0],.50,.66,(0,0,0),(.8,.8,.8)),base,rust);inv=n('ShaderNodeMath',operation='SUBTRACT');inv.inputs[0].default_value=1;ln(big.outputs[0],inv.inputs[1]);c=mix(ramp(inv.outputs[0],.57,.70,(0,0,0),(.6,.6,.6)),c,ash)
    E=n('ShaderNodeEmission');ln(c,E.inputs[0]);ln(E.outputs[0],N['Material Output'].inputs[0]);out=bpy.data.images.new(name,*px);q=n('ShaderNodeTexImage');q.image=out;N.active=q;
    c_=ob.copy();c_.data=ob.data.copy();s.collection.objects.link(c_);bm=bmesh.new();bm.from_mesh(c_.data);bmesh.ops.delete(bm,geom=[f for f in bm.faces if f.material_index!=slot],context='FACES');[setattr(f,'material_index',0) for f in bm.faces];bm.to_mesh(c_.data);c_.data.materials.clear();c_.data.materials.append(m);bpy.context.view_layer.update()      # one material at a time, on a copy
    s.render.engine='CYCLES';s.cycles.samples=4;s.render.bake.margin=8;s.render.bake.use_selected_to_active=False;bpy.ops.object.select_all(action='DESELECT');c_.select_set(True);bpy.context.view_layer.objects.active=c_;bpy.ops.object.bake(type='EMIT');out.filepath_raw=A+f'tex/{name}.png';out.file_format='PNG';out.save();bpy.data.objects.remove(c_);print('WRK sheet',name,'mean',np.array(out.pixels[:]).reshape(-1,4).mean(0).round(3).tolist())
    f=material(name.replace('_c',''),A+f'tex/{name}.png',nrm);f.node_tree.nodes['Principled BSDF'].inputs['Roughness'].default_value=.85;return f
w=burnt('UK_Ares_wreck_c',SRC+'bt_Default_c.png',SRC+'bt_n.png',(1024,1024),made[0],0);tk=burnt('UK_Ares_wreck_track_c',A+'tex/UK_Ares_Track_c.png',A+'tex/UK_Ares_Track_n.png',(512,128),made[0],1)
for o in made:o.data.materials[0]=w;o.data.materials[1]=tk
l3.data.materials.clear();l3.data.materials.append(w)
bpy.ops.object.select_all(action='DESELECT');[o.select_set(True) for o in made+[l3]];bpy.context.view_layer.objects.active=made[0]
bpy.ops.export_scene.fbx(filepath=A+'fbx/Destroyed_Ares.fbx',use_selection=True,object_types={'MESH'},apply_scale_options='FBX_SCALE_ALL',axis_forward='-Z',axis_up='Y',use_tspace=True,bake_anim=False,path_mode='STRIP')
bpy.ops.wm.save_as_mainfile(filepath=A+'ares_wreck.blend')
