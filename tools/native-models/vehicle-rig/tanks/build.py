"""blender -b --python build.py -- TANK battle|armory : one prefab as the base game's Abrams is made: hull, tracks and turret with one skeleton and skinned levels. Writes fbx/, TANK_<kind>.blend, prints REP lines.
Joints that exist twice under different parents (weapon_0 of two stations) are named PARENT__NAME here; BuildVehicle.cs takes the part before __ away"""
import sys,os;sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from rc import *
C,O,IN=tank(args[0]);KIND=args[1];ARM=KIND=='armory';K=C['name'];bpy.ops.wm.read_factory_settings(use_empty=True);bpy.context.scene.unit_settings.scale_length=1;os.makedirs(O+'fbx',exist_ok=True)
J=json.load(open(O+'joints.json'));NR=J['roadL'];PT=C['points'];BODY=C['body'];DIR=-1;WH=bool(C.get('wheeled'))      # DIR: v of our own belt falls toward the front on the ground, as in the base game
BSH=C.get('bone_shift',{})
for _b,_d in BSH.items():
    if _b in J:J[_b]=[J[_b][i]+_d[i] for i in range(3)]
B_=[('root',None,[0,0,0]),('root_scale','root',[0,0,0]),('body','root_scale',BODY)]
for s in'LR':
    for i in range(1,NR+1):h=J[f'{s}R{i:03d}'];B_.append((f'{s}{i:03d}','root_scale',[(-1 if s=='L' else 1)*(abs(h[0])-.3),h[1],h[2]]))
    for i in (range(1,NR+1) if WH else range(NR+2)):B_.append((f'{s}R{i:03d}',f'{s}{i:03d}' if 1<=i<=NR else 'body',J[f'{s}R{i:03d}']))
TUR=['turret_0','weapon_0_1_2','recoil_0_0','scope','antenna_0','antenna_1','turret_0_0','turret_0_0__weapon_0','turret_0_1','turret_0_1__weapon_0']
PAR={'turret_0':'body','recoil_0_0':'weapon_0_1_2','turret_0_0__weapon_0':'turret_0_0','turret_0_1__weapon_0':'turret_0_1','shell_spawn_0_0':'weapon_0_1_2','shell_spawn_1_0':'weapon_0_1_2','shell_spawn_2_0':'weapon_0_1_2','fire_z':'weapon_0_1_2','fire_y':'turret_0','turret_fly_VFX':'turret_0'}
B_+=[(n,PAR.get(n,'turret_0'),J[n]) for n in TUR if n in J]
B_+=[(n,PAR.get(n) or (n.split('__')[0]+'__weapon_0' if '__' in n else 'body'),p,False) for n,p in PT.items()]
hy=(J['LR001'][1]-.376)
def smo(x):return np.clip(x,0,1)
def weights(m,L):
    W_={};n=len(L);v=m['v']
    def add(b,i,w):W_.setdefault(b,np.zeros(n))[i]+=w
    for b in set(L):
        i=np.where(L==b)[0]
        if b.endswith('_Track'):      # the run on the ground follows the arms of the wheels, the rest the hull
            s=b[0];z=np.array([J[f'{s}R{k:03d}'][2] for k in range(1,NR+1)]);p=v[i];y=p[:,1]-hy;t=np.clip(np.interp(-p[:,2],-z,np.arange(float(NR))),0,NR-1);a=np.minimum(t.astype(int),NR-2);u=t-a;end=(p[:,2]>z[0])|(p[:,2]<z[-1])
            up=np.where(end,smo((.75-y)/.63),1.)*((y<.60)&np.where(end,True,y<.45)|end);up=np.where((p[:,2]>z[0]+.55)|(p[:,2]<z[-1]-.55),0,up)
            for k in range(NR):w=np.where(a==k,1-u,0)+np.where(a+1==k,u,0);add(f'{s}{k+1:03d}',i,np.where(end,w*up,w*(up>0)))
            add('body',i,np.where(end,1-up,(up<=0)*1.))
        else:add(b,i,1)
    return {b:w for b,w in W_.items() if w.max()>0}
def belt(s,n,sides):
    """one closed belt of n segments; two links = one repeat of the sheet"""
    B=np.load(O+'belt.npz');p=B['p'];NP=len(p);k=np.linspace(0,NP,n,endpoint=False);q=np.vstack([p,p[:1]]);c=np.stack([np.interp(k,np.arange(NP+1),q[:,i]) for i in(0,1)],1)
    t_=np.roll(c,-1,0)-np.roll(c,1,0);t_/=np.linalg.norm(t_,axis=1,keepdims=True);o=np.stack([t_[:,1],-t_[:,0]],1);m=c.mean(0)
    if ((c-m)*o).sum()<0:o=-o
    x0,x1=B['x'];x0,x1=(x0,x1) if s=='L' else (-x1,-x0);Ou=c+o*float(B['outer']);I=c+o*(float(B['outer'])-float(B['thick']));V=[];NR_=[];U=[];F_=[]
    lowest=int(c[:,0].argmin());dz=c[(lowest+1)%n,1]-c[lowest,1];sv=-1. if dz>0 else 1.
    def quad(a,b,na,nb,ua,ub,i,flip):
        j=i+1;l=len(V);V.extend([a[i],b[i],b[j%n],a[j%n]]);NR_.extend([na[i],nb[i],nb[j%n],na[j%n]]);v0,v1=sv*i*NP/n/2,sv*j*NP/n/2;U.extend([(ua,v0),(ub,v0),(ub,v1),(ua,v1)]);f=[(l,l+1,l+2),(l,l+2,l+3)];F_.extend([x[::-1] for x in f] if flip else f)
    P3=lambda x,c2:np.c_[np.full(n,x),c2];N3=lambda x,o2:np.c_[np.full(n,x),o2]
    for i in range(n):
        quad(P3(x0,Ou),P3(x1,Ou),N3(0,o),N3(0,o),0,.5,i,0);quad(P3(x0,I),P3(x1,I),N3(0,-o),N3(0,-o),.5,1,i,1)
        if sides:quad(P3(x0,Ou),P3(x0,I),N3(-1,o*0),N3(-1,o*0),.1,.134,i,1);quad(P3(x1,Ou),P3(x1,I),N3(1,o*0),N3(1,o*0),.134,.1,i,0)
    V,NR_,U,F_=map(np.array,(V,NR_,U,F_));g=np.cross(V[F_[:,1]]-V[F_[:,0]],V[F_[:,2]]-V[F_[:,0]]);w=(g*NR_[F_[:,0]]).sum(1)<0;F_[w]=F_[w][:,::-1]      # Unity: seen from the side the normal points to
    return dict(v=V,n=NR_,uv=U,f=F_,mi=np.zeros(len(F_),int),tex=['TRACK'])
M={}
def mat(tex):
    if tex not in M:
        g=O+'png/'+C['armory' if ARM else 'battle']+'_'+tex;M[tex]=material(K+'_Track',O+f'tex/{K}_Track_c.png',O+f'tex/{K}_Track_n.png') if tex=='TRACK' else material(f'{K}_{KIND}_{tex}',g+'.png',g+'_n.png');M[tex].node_tree.nodes['Principled BSDF'].inputs['Roughness'].default_value=.65      # preview only
    return M[tex]
def part(m,i):
    f=m['f'][i];u,q=np.unique(f,return_inverse=True);mi=m['mi'][i];k,mm=np.unique(mi,return_inverse=True);return dict(v=m['v'][u],n=m['n'][u],uv=m['uv'][u],f=q.reshape(-1,3),mi=mm.ravel(),tex=[m['tex'][x] for x in k])
def cut(m,zs):
    """a seller's belt with faces as long as the whole run: cut across at every wheel, so that the run can follow the wheels"""
    me=bpy.data.meshes.new('c');me.from_pydata(m['v'].tolist(),[],m['f'].tolist());u=me.uv_layers.new();u.data.foreach_set('uv',m['uv'][m['f'].ravel()].ravel());a=me.attributes.new('nn','FLOAT_VECTOR','CORNER');a.data.foreach_set('vector',m['n'][m['f'].ravel()].ravel());bm=bmesh.new();bm.from_mesh(me)
    for z in zs:bmesh.ops.bisect_plane(bm,geom=bm.verts[:]+bm.edges[:]+bm.faces[:],plane_co=(0,0,z),plane_no=(0,0,1),dist=.02)
    bmesh.ops.triangulate(bm,faces=bm.faces[:]);uv=bm.loops.layers.uv[0];nn=bm.loops.layers.float_vector['nn'];V=[];U=[];N=[]
    for f in bm.faces:
        for l in f.loops:V.append(l.vert.co[:]);U.append(l[uv].uv[:]);N.append(l[nn][:])
    N=np.array(N);return dict(v=np.array(V),uv=np.array(U),n=N/np.maximum(np.linalg.norm(N,axis=1,keepdims=True),1e-6),f=np.arange(len(V)).reshape(-1,3),mi=np.zeros(len(V)//3,int),tex=m['tex'])
def reduce(m,B,b,N):
    """the triangles of joint b brought down to N, paint kept"""
    i=B==b
    if i.sum()<=N:return m,B
    F=m['f'][i];X=m['mi'][i];q,inv=np.unique(F,return_inverse=True);me=bpy.data.meshes.new('r');me.from_pydata(m['v'][q].tolist(),[],inv.reshape(-1,3).tolist());u=me.uv_layers.new();u.data.foreach_set('uv',m['uv'][q][inv.ravel()].ravel());[me.materials.append(bpy.data.materials.new(str(k))) for k in range(len(m['tex']))];me.polygons.foreach_set('material_index',X[:len(me.polygons)].tolist());me.polygons.foreach_set('use_smooth',[True]*len(me.polygons));o=bpy.data.objects.new('r',me);bpy.context.scene.collection.objects.link(o)
    bm=bmesh.new();bm.from_mesh(me);bmesh.ops.remove_doubles(bm,verts=bm.verts,dist=.0005);bm.to_mesh(me);bm.free();d=o.modifiers.new('d','DECIMATE');d.ratio=N/max(N,len(me.polygons));d.use_collapse_triangulate=True;e=o.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh();e.calc_loop_triangles()
    vi=np.array([t.vertices for t in e.loop_triangles]);li=np.array([t.loops for t in e.loop_triangles]);co=np.array([v.co for v in e.vertices]);no=np.array([l.vector for l in e.corner_normals]);uv=np.array([x.uv for x in e.uv_layers[0].data]);tx=np.array([e.polygons[t.polygon_index].material_index for t in e.loop_triangles]);n=len(m['v']);print('REP',b,'from',int(i.sum()),'to',len(vi));bpy.data.objects.remove(o)
    return dict(v=np.r_[m['v'],co[vi].reshape(-1,3)],n=np.r_[m['n'],no[li].reshape(-1,3)],uv=np.r_[m['uv'],uv[li].reshape(-1,2)],f=np.r_[m['f'][~i],np.arange(len(vi)*3).reshape(-1,3)+n],mi=np.r_[m['mi'][~i],tx],tex=m['tex']),np.r_[B[~i],np.array([b]*len(vi),object)]
def level(n):
    """(mesh, joint per vertex)"""
    if ARM:m=load(IN+C['armory']+'.fam',C.get('scale',1));Z=np.load(O+'parts.npz');B=np.array([str(x) for x in Z['names']],object)[Z['l']];m=dict(v=m['v'],n=m['n'],uv=m['uv'],f=m['f'],mi=m['tex'],tex=[t.split('_')[-1] for t in m['texn']])
    else:D=np.load(O+f'lab_l{n}.npz');B=np.array([str(x) for x in D['names']],object)[D['bone']];m=dict(v=D['v'],n=D['n'],uv=D['uv'],f=D['f'],mi=D['tex'],tex=[str(t).split('_')[-1] for t in D['texn']])
    f=m['f'];_,w=np.unique(m['v'].round(5),axis=0,return_inverse=True);h=w.ravel()[f];g=(h[:,0]!=h[:,1])&(h[:,1]!=h[:,2])&(h[:,0]!=h[:,2]);_,k=np.unique(np.sort(f,1),axis=0,return_index=True);q=np.zeros(len(f),bool);q[k]=True;g&=q;m['f'],m['mi'],B=f[g],m['mi'][g],B[g];print('REP level',n,'in',len(f),'closed-up or double triangles left out',int((~g).sum()))
    for b,N in C.get('decimate',{}).get(f'l{n}',{}).items() if not ARM else ():m,B=reduce(m,B,b,N)
    if C.get('track_sheet_only'):
        i=m['mi']==m['tex'].index(C['track_tex']);B=np.where(i,np.where(m['v'][m['f']].mean(1)[:,0]<0,'L_Track','R_Track').astype(object),B)
    S=sorted(set(B));bi=np.array([S.index(b) for b in B]);Q=np.c_[m['f'].ravel(),np.repeat(bi,3)];u,inv=np.unique(Q,axis=0,return_inverse=True)      # a corner that two joints share is doubled
    mv=m['v'][u[:,0]].copy();ml=np.array(S,object)[u[:,1]]
    for _b,_d in BSH.items():
        _sel=(ml==_b)
        if _sel.any():mv[_sel]+=np.array(_d,float);print('REP bone_shift',_b,_d,'verts',int(_sel.sum()))
    return dict(m,v=mv,n=m['n'][u[:,0]],uv=m['uv'][u[:,0]],f=inv.ravel().reshape(-1,3)),ml
A_=rig(K,B_);made=[]
def put(name,m,L):o=mesh(name,m,A_,weights(m,L),[mat(x) for x in m['tex']]);made.append(o);print('REP',KIND,name,len(m['f']),'triangles',len(m['tex']),'sheet(s)',len(o.vertex_groups),'joints')
own=not ARM and 'links' in C
for n in range(1 if ARM else 3):
    m,L=level(n);tl=L[m['f'][:,0]];x=f'_LOD{n}';st=np.isin(tl,TUR)
    if not WH:
        bl2=C.get('belt_l2',[20,0])
        for s in'LR':
            t=s+'_Track'
            if own:q=belt(s,(77,44,int(bl2[0]))[n],(1,1,bool(bl2[1]))[n]);put(t+x,q,np.array([t]*len(q['v']),object))
            else:
                i=tl==t;q=part(m,i)
                if not ARM and n<2:q=cut(q,[J[f'{s}R{k:03d}'][2] for k in range(1,NR+1)])
                put(t+x,q,np.array([t]*len(q['v']),object))
    for nm,i in(('Chassis',~st&~np.isin(tl,('L_Track','R_Track'))),('turret',st)):put(nm+x,part(m,i),L[np.unique(m['f'][i])])
if not ARM:      # last level: closed simple shapes for hull with running gear, turret and gun, one mesh
    V=[];U=[];F=[];LB=[];k=0
    def shape(p,N,b,uv):
        global k
        bm=bmesh.new();[bm.verts.new(x) for x in tofbx(p)];bmesh.ops.convex_hull(bm,input=bm.verts);bmesh.ops.delete(bm,geom=[v for v in bm.verts if not v.link_faces],context='VERTS');me=bpy.data.meshes.new('h');bm.to_mesh(me);t=bpy.data.objects.new('t',me);bpy.context.scene.collection.objects.link(t);d=t.modifiers.new('d','DECIMATE');d.ratio=N/max(N,len(me.polygons));e=t.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh();e.calc_loop_triangles()
        v=np.array([x.co for x in e.vertices])*[-1,1,1];f=np.array([x.vertices for x in e.loop_triangles])[:,[0,2,1]];bpy.data.objects.remove(t);V.append(v[f.ravel()]);F.append(np.arange(f.size).reshape(-1,3)+k);k+=f.size;LB.extend([b]*f.size);U.append(np.tile(uv,(f.size,1)))
    bm_=m['mi'][tl=='body'];bfa=np.linalg.norm(np.cross(m['v'][m['f'][tl=='body',1]]-m['v'][m['f'][tl=='body',0]],m['v'][m['f'][tl=='body',2]]-m['v'][m['f'][tl=='body',0]]),axis=1);body_mi=int(max(set(bm_),key=lambda q:bfa[bm_==q].sum()))
    def paint(b):      # the one spot of the sheet whose colour is the average of the part (the biggest face gave a brown hull under a grey turret)
        bs=m['mi'][tl==b];bf=m['f'][tl==b];ba=np.linalg.norm(np.cross(m['v'][bf[:,1]]-m['v'][bf[:,0]],m['v'][bf[:,2]]-m['v'][bf[:,0]]),axis=1);mi=int(max(set(bs),key=lambda q:ba[bs==q].sum()))
        a=m['f'][(tl==b)&(m['mi']==mi)];im=bpy.data.images.load(O+'png/'+C['battle']+'_'+m['tex'][mi]+'.png',check_existing=True);w,h=im.size;px=np.array(im.pixels[:]).reshape(h,w,4)[...,:3];ar=np.linalg.norm(np.cross(m['v'][a[:,1]]-m['v'][a[:,0]],m['v'][a[:,2]]-m['v'][a[:,0]]),axis=1);uv=m['uv'][a].mean(1)%1
        c=px[np.clip((uv[:,1]*h).astype(int),0,h-1),np.clip((uv[:,0]*w).astype(int),0,w-1)];me=(c*ar[:,None]).sum(0)/ar.sum()
        if mi==body_mi:return uv[np.linalg.norm(c-me,axis=1).argmin()]
        bi=bpy.data.images.load(O+'png/'+C['battle']+'_'+m['tex'][body_mi]+'.png',check_existing=True);bw,bh=bi.size;bpx=np.array(bi.pixels[:]).reshape(bh,bw,4)[...,:3]
        sy=np.arange(0,bh,4);sx=np.arange(0,bw,4);sub=bpx[np.ix_(sy,sx)];iy,ix=np.unravel_index(np.linalg.norm(sub-me,axis=2).argmin(),sub.shape[:2]);return np.array([(sx[ix]+.5)/bw,(sy[iy]+.5)/bh])
    if WH:shape(m['v'][~np.isin(L,TUR)],60,'body',paint('body'))
    else:trk=np.concatenate([o_['v'] for o_ in ([belt('L',20,0),belt('R',20,0)] if own else [part(m,tl=='L_Track'),part(m,tl=='R_Track')])]);p=m['v'][L=='body'];shape(np.r_[p,trk],60,'body',paint('body'))
    p=m['v'][L=='turret_0'];shape(p[(p[:,1]>1.3)&(p[:,1]<C.get('lod3_turret_ymax',99))],40,'turret_0',paint('turret_0'));p=m['v'][np.isin(L,('recoil_0_0','weapon_0_1_2'))];shape(p,16,'turret_0',paint('recoil_0_0'))
    V,U,F=map(np.concatenate,(V,U,F));nr=np.cross(V[1::3]-V[::3],V[2::3]-V[::3]);nr/=np.linalg.norm(nr,axis=1,keepdims=True)+1e-9;put('LOD3',dict(v=V,n=np.repeat(nr,3,0),uv=U,f=F,mi=np.zeros(len(F),int),tex=[m['tex'][body_mi]]),np.array(LB,object))
only_used_bones();bpy.ops.object.select_all(action='DESELECT');[o.select_set(True) for o in[A_]+made];bpy.context.view_layer.objects.active=A_
bpy.ops.export_scene.fbx(filepath=O+f'fbx/{K}'+('_armory' if ARM else '')+'.fbx',use_selection=True,object_types={'ARMATURE','MESH'},apply_scale_options='FBX_SCALE_ALL',axis_forward='-Z',axis_up='Y',add_leaf_bones=False,primary_bone_axis='Y',secondary_bone_axis='X',use_armature_deform_only=False,mesh_smooth_type='OFF',use_tspace=True,bake_anim=False,path_mode='STRIP')
bpy.ops.wm.save_as_mainfile(filepath=O+f'{KIND}.blend');print('REP',KIND,'DONE')
