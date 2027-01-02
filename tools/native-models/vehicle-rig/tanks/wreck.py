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
    V=[];N=[];U=[];F=[];M=[];k=0;dboxes=C.get('wreck_drop_boxes',[])
    for n in names:
        o=bpy.data.objects[n];g={x.index:x.name for x in o.vertex_groups};e=o.evaluated_get(dg);me=e.to_mesh();me.calc_loop_triangles();gone=np.array([any(g[q.group] in GONE and q.weight>.02 for q in v.groups) for v in o.data.vertices]);mw=H_.matrix_world.inverted()@e.matrix_world
        raw=np.array([(-v.co.x,v.co.y,v.co.z) for v in o.data.vertices]) if dboxes else None
        co=np.array([mw@v.co for v in me.vertices]);uv=np.zeros(len(me.loops)*2,'f4');me.uv_layers[0].data.foreach_get('uv',uv);uv=uv.reshape(-1,2);nm=np.array([tuple(x.vector) for x in me.corner_normals]);R=np.array(mw.to_3x3());R=R/np.linalg.norm(R[0]);dropped=0
        for t in me.loop_triangles:
            vi=list(t.vertices)
            if gone[vi].any():continue
            if dboxes and any(all(b[0]<=raw[i,0]<=b[1] and b[2]<=raw[i,1]<=b[3] and b[4]<=raw[i,2]<=b[5] for i in vi) for b in dboxes):
                dropped+=1;continue
            V+=[co[i] for i in vi];N+=[nm[l]@R.T for l in t.loops];q=uv[list(t.loops)];U+=list(q-np.floor(q.min(0)+1e-4) if 'Track' not in n else q);F.append((k,k+1,k+2));k+=3;M.append(int('Track' in n))
        if dropped:print('WRK dropped',dropped,'box-matched tris from',n)
        e.to_mesh_clear()
    return [np.array(x) for x in(V,N,U,F,M)]
def strip(n,seed):
    z=np.linspace(3.2,-2.3,n+1);x=-2.5-.35*np.sin((z-2.6)*.55)-.12*np.sin(z*2);h=.05+.03*np.abs(np.sin(z*3+seed));t=np.gradient(np.stack([x,z],1),axis=0);t/=np.linalg.norm(t,axis=1,keepdims=True);r=np.stack([-t[:,1],t[:,0]],1)*.3;V=[];U=[];F=[];u0,u1=C['strip']['u'];d=C['strip']['v']
    for i in range(n):a=[(x[j]+q*r[j,0],h[j],z[j]+q*r[j,1]) for j,q in((i,-1),(i,1),(i+1,1),(i+1,-1))];v0,v1=(z[0]-z[i])*d,(z[0]-z[i+1])*d;l=len(V);V+=a;U+=[(u0,v0),(u1,v0),(u1,v1),(u0,v1)];F+=[(l,l+1,l+2),(l,l+2,l+3)]
    V,F=np.array(V)*[-1,1,1],np.array(F);g=np.cross(V[F[:,1]]-V[F[:,0]],V[F[:,2]]-V[F[:,0]]);F=np.where(g[:,1:2]<0,F[:,::-1],F);return V,np.tile([0,1.,0],(len(V),1)),np.array(U),F,np.ones(len(F),int)
def pit(P,ring,r,sides=20,deep=.8):
    """the base game's Abrams leaves an open round pit where the turret was (2.1 m wide, 0.8 m deep, measured on its wreck): cut out of a deck that is closed, with a wall and a floor. A deck that is open already stays as it is"""
    V,N,U,F,M=P;c=np.array([ring[0],ring[2]])
    def top(x,z,T=V[F]):
        a,b,d=T[:,0],T[:,1],T[:,2];q=(b[:,2]-d[:,2])*(a[:,0]-d[:,0])+(d[:,0]-b[:,0])*(a[:,2]-d[:,2]);q=np.where(np.abs(q)<1e-12,np.nan,q);u=((b[:,2]-d[:,2])*(x-d[:,0])+(d[:,0]-b[:,0])*(z-d[:,2]))/q;v=((d[:,2]-a[:,2])*(x-d[:,0])+(a[:,0]-d[:,0])*(z-d[:,2]))/q;w=1-u-v;m=(u>=-1e-6)&(v>=-1e-6)&(w>=-1e-6);h=np.where(m,u*a[:,1]+v*b[:,1]+w*d[:,1],-9);i=int(h.argmax());return h[i],i
    an=np.linspace(0,2*np.pi,sides,endpoint=False);E=np.c_[c[0]+r*np.cos(an),c[1]+r*np.sin(an)];H=[top(*(c+(e-c)*1.01))[0] for e in E];deck=np.median([top(*(c+(e-c)*(1+.33/r)))[0] for e in E]);mid=np.median([top(c[0]+x,c[1]+z)[0] for x in(-.5,0,.5) for z in(-.5,0,.5)])
    if mid<deck-.5 and 'pit' not in C:print('WRK pit: open already, deck %.2f floor %.2f'%(deck,mid));return P
    H=[h if h>deck-.12 else deck for h in H];fl=deck-deep;T=V[F];ok=(T[...,1].max(1)>fl+.03)&(np.linalg.norm(T[...,[0,2]]-c,axis=2).min(1)<r+3)
    nv,nn,nu,nm=[],[],[],[]
    def clip(q,n,d,out):      # q: list of (v,n,uv); keeps the side where n.x-d is above (out) or below 0
        R=[];s=[(n@p[0][[0,2]]-d)*(1 if out else -1) for p in q]
        for i in range(len(q)):
            j=(i+1)%len(q)
            if s[i]>=0:R.append(q[i])
            if s[i]*s[j]<0:t=s[i]/(s[i]-s[j]);R.append(tuple(q[i][k]+t*(q[j][k]-q[i][k]) for k in range(3)))
        return R
    L=[];
    for i in range(sides):e=(E[i]+E[(i+1)%sides])/2-c;e/=np.linalg.norm(e);L.append((e,e@E[i]))
    keep=~ok;uvw=U[F[top(*c)[1]]].mean(0)
    for f,m in zip(F[ok],M[ok]):
        q=[(V[i],N[i],U[i]) for i in f];was=len(nv),len(nm)
        for n,d in L:
            o=clip(q,n,d,True);q=clip(q,n,d,False)
            for k in range(1,len(o)-1):
                for w in(o[0],o[k],o[k+1]):nv.append(w[0]);nn.append(w[1]);nu.append(w[2])
                nm.append(m)
            if len(q)<3:break
        else:continue
        del nv[was[0]:],nn[was[0]:],nu[was[0]:],nm[was[1]:]      # it does not reach into the pit: whole as it was
        nv+=[V[i] for i in f];nn+=[N[i] for i in f];nu+=[U[i] for i in f];nm.append(m)
    def tri(a,b,d,no):nv.extend([np.array(a),np.array(b),np.array(d)]);nn.extend([np.array(no,float)]*3);nu.extend([uvw]*3);nm.append(0)
    for i in range(sides):
        j=(i+1)%sides;a,b=E[i],E[j];no=[-L[i][0][0],0,-L[i][0][1]];A,B,X,Y=(a[0],H[i],a[1]),(b[0],H[j],b[1]),(a[0],fl,a[1]),(b[0],fl,b[1]);tri(A,B,Y,no);tri(A,Y,X,no);tri(X,Y,(c[0],fl,c[1]),(0,1,0))
    nv,nn,nu=np.array(nv),np.array(nn),np.array(nu);nn/=np.linalg.norm(nn,axis=1,keepdims=True)+1e-9;w=nv.reshape(-1,3,3);g=(np.cross(w[:,1]-w[:,0],w[:,2]-w[:,0])*nn.reshape(-1,3,3).mean(1)).sum(1);ref=(np.cross(T[:,1]-T[:,0],T[:,2]-T[:,0])*N[F].mean(1)).sum(1);b=(g<0)==(np.median(np.sign(ref))>0)
    for A in(nv,nn,nu):A.reshape(len(w),3,-1)[b]=A.reshape(len(w),3,-1)[b][:,::-1].copy()
    f0=F[keep];k=len(f0)*3;print('WRK pit: cut, deck %.2f floor %.2f, triangles %d -> %d'%(deck,fl,len(F),len(f0)+len(w)))
    return [np.r_[V[f0.ravel()],nv],np.r_[N[f0.ravel()],nn],np.r_[U[f0.ravel()],nu],np.arange(k+len(nv)).reshape(-1,3),np.r_[M[keep],nm].astype(int)]
_r=H_.pose.bones['turret_0'].matrix.translation;RING=np.array(_r)
bt=bpy.data.objects['Chassis_LOD0'].data.materials[0];tr=None if WH else bpy.data.objects['L_Track_LOD0'].data.materials[0]
def obj(name,P):
    V,N,U,F,M=P;me=bpy.data.meshes.new(name);me.from_pydata(V.tolist(),[],F.tolist());u=me.uv_layers.new(name='UVMap');u.data.foreach_set('uv',U[F.ravel()].ravel());me.materials.append(bt)
    if tr is not None:me.materials.append(tr)
    me.polygons.foreach_set('material_index',M.tolist());me.polygons.foreach_set('use_smooth',[True]*len(F));me.normals_split_custom_set([tuple(N[i]) for i in F.ravel()]);o=bpy.data.objects.new(name,me);s.collection.objects.link(o);return o
def add(a,b):k=len(a[0]);return [np.concatenate([a[i],b[i]]) for i in range(3)]+[np.concatenate([a[3],b[3]+k]),np.concatenate([a[4],b[4]])]
whole=obj('whole',take(['Chassis_LOD0','turret_LOD0']))      # for the burnt sheet: hull and turret
for L,src in((0,'LOD1'),(1,'LOD2')):o=obj(f'Destroyed_{K}_LOD{L}',pit(take([f'Chassis_{src}']),RING,C.get('pit',1.03)) if WH else add(add(pit(take([f'Chassis_{src}']),RING,C.get('pit',1.03)),take([f'R_Track_{src}'])),strip((30,12)[L],L)));made.append(o);print('WRK',o.name,len(o.data.polygons))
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
