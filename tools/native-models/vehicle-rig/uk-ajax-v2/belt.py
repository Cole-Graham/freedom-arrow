"""blender -b unit.blend -P belt.py : path of the track from its 82 link pins (belt.npz) and one repeating sheet of two links, ground side left half, wheel side right half (tex/UK_Ajax_Track_*.png)"""
import sys;sys.path.insert(0,'/home/sam/tars/work/ba-dev/replicas/codex/work/ajax-native')
from common import *
o=next(o for o in bpy.data.objects if o.name.endswith(':Track_L'));me=o.data;me.calc_loop_triangles();v=b2u(np.array([o.matrix_world@w.co for w in me.vertices]));f=np.array([t.vertices for t in me.loop_triangles]);c=comps(v,f)
pins=np.array([v[c==k].mean(0) for k in np.unique(c) if (c==k).sum()==36 and np.ptp(v[c==k][:,0])>.5]);assert len(pins)==82,len(pins)
left=set(range(1,82));path=[0]                                                                       # walk from pin to pin
while left:i=min(left,key=lambda k:np.linalg.norm(pins[k]-pins[path[-1]]));path.append(i);left.remove(i)
p=pins[path][:,1:];area=np.sum(p[:,0]*np.roll(p[:,1],-1)-p[:,1]*np.roll(p[:,0],-1))
if area<0:p=p[::-1]
d=np.linalg.norm(np.roll(p,-1,0)-p,axis=1);pitch=np.median(d);print('BELT pins',len(p),'link',pitch.round(4),'range',d.min().round(3),d.max().round(3),'length',d.sum().round(2))
bot=[i for i in range(82) if abs(p[i,1]-1.45)<.35 and p[i,0]<.3];y=p[bot,0].mean();yo=v[:,1].min();print('BELT bottom pins height',p[bot,0].round(3).tolist())
x0,x1=v[:,0].min(),v[:,0].max();np.savez(A+'belt.npz',p=p,x=[x0,x1],outer=y-yo,pitch=pitch)
# bake: two links of the ground run, seen from the ground and from the wheels
os.makedirs(A+'tex',exist_ok=True);s=bpy.context.scene
for q in list(bpy.data.objects):
    if q is not o:bpy.data.objects.remove(q)
i=min(bot,key=lambda i:abs(p[i,1]-1.45));z0=p[i,1]-pitch*.5;L=2*pitch;w=x1-x0;PX=(1024,256);g=W+'uk-packs-1229/fin3/ajaxv2/png/m_ajaxv2_static_tex2'
j=min(bot,key=lambda k:abs(p[k,1]-(p[i,1]+2*pitch)));print('BELT two links',(p[j,1]-p[i,1]).round(4),'wanted',L.round(4),'drop',(p[j,0]-p[i,0]).round(4))
def plane(n,wheel):
    h=y+.16 if wheel else yo-.03;U=np.array([[x0,h,z0],[x1,h,z0],[x1,h,z0+L],[x0,h,z0+L]]);B=np.stack([U[:,2]-SH[0],-U[:,0],U[:,1]-SH[1]],-1);a=bpy.data.meshes.new(n);a.from_pydata(B.tolist(),[],[(0,1,2,3)] );a.update()
    k=.5 if wheel else 0.;uv=[(k,1),(k+.5,1),(k+.5,0),(k,0)];l=a.uv_layers.new();[setattr(l.data[a.loops[q].index],'uv',uv[a.loops[q].vertex_index]) for q in range(4)]
    want=1 if wheel else -1
    if a.polygons[0].normal.z*want<0:a.flip_normals()
    b=bpy.data.objects.new(n,a);s.collection.objects.link(b);return b
P=[plane('ground',0),plane('wheel',1)];print('BELT planes',[(q.name,round(q.data.polygons[0].normal.z),round(q.data.vertices[0].co.z,3)) for q in P])
mt=bpy.data.materials.new('t');mt.use_nodes=True;[q.data.materials.append(mt) for q in P];nd=mt.node_tree.nodes.new('ShaderNodeTexImage');mt.node_tree.nodes.active=nd
hm=bpy.data.materials.new('h');hm.use_nodes=True;t=hm.node_tree;N=t.nodes;o.data.materials.clear();o.data.materials.append(hm);B=N['Principled BSDF'];E=N.new('ShaderNodeEmission');OUT=N['Material Output']
def im(p_,nc):q=N.new('ShaderNodeTexImage');q.image=bpy.data.images.load(p_);q.image.colorspace_settings.name='Non-Color' if nc else 'sRGB';q.image.alpha_mode='CHANNEL_PACKED';return q
C,Nm,Ms=im(g+'.png',0),im(g+'_n.png',1),im(g+'_mask.png',1);_q=np.array(Nm.image.pixels[:],'f4').reshape(-1,4);_x=_q[:,:2]*2-1;_q[:,2]=np.sqrt(np.clip(1-(_x**2).sum(1),0,1))/2+.5;Nm.image.pixels.foreach_set(_q.ravel());Nm.image.update();nm=N.new('ShaderNodeNormalMap');t.links.new(Nm.outputs[0],nm.inputs['Color']);t.links.new(nm.outputs[0],B.inputs['Normal'])
s.render.engine='CYCLES';s.cycles.device='CPU';s.cycles.samples=16;s.render.bake.use_selected_to_active=True;s.render.bake.max_ray_distance=.3;s.render.bake.margin=0;
def bake(kind,link,name,nc):
    m=bpy.data.images.new(name,*PX,float_buffer=False);m.colorspace_settings.name='Non-Color' if nc else 'sRGB';nd.image=m
    if kind=='EMIT':t.links.new(link,E.inputs[0]);t.links.new(E.outputs[0],OUT.inputs[0])
    else:t.links.new(B.outputs[0],OUT.inputs[0])
    r=[]
    for q in P:
        bpy.ops.object.select_all(action='DESELECT');o.select_set(True);q.select_set(True);bpy.context.view_layer.objects.active=q;m.pixels.foreach_set(np.zeros(PX[0]*PX[1]*4,'f4'));bpy.ops.object.bake(type=kind,use_clear=True);r.append(np.array(m.pixels[:]).reshape(PX[1],PX[0],4))
    h=PX[0]//2;return np.concatenate([r[0][:,:h],r[1][:,h:]],1)
def save(a,name,nc):
    m=bpy.data.images.new(name,*PX,alpha=True);m.colorspace_settings.name='Non-Color' if nc else 'sRGB';m.alpha_mode='CHANNEL_PACKED';m.pixels[:]=a.astype('f4').ravel().tolist();m.filepath_raw=A+f'tex/{name}.png';m.file_format='PNG';m.save()
c_=bake('EMIT',C.outputs[0],'c',0);n_=bake('NORMAL',None,'n',1);m_=bake('EMIT',Ms.outputs[0],'m',1);a_=bake('EMIT',Ms.outputs[1],'a',1)
s.cycles.samples=64;s.render.bake.use_selected_to_active=True;ao=bake('AO',None,'ao',1)
hit=(c_[...,:3].sum(-1)>1e-4);print('BELT covered',hit.mean().round(3));gap=~hit                                                    # holes between the links: dark, flat
dark=np.percentile(c_[hit][:,:3],5,axis=0)*.4;c_[gap,:3]=dark;n_[gap]=[.5,.5,1,1];m_[gap,:3]=[0,.2,0];a_[gap,:3]=.1;c_[...,3]=1
m_[...,1]=np.minimum(m_[...,1],.25+.75*ao[...,0]);m_[...,3]=a_[...,0];c_[...,:3]*=(.45+.55*ao[...,:1]);n_[...,3]=1
save(c_,'UK_Ajax_Track_c',0);save(n_,'UK_Ajax_Track_n',1);save(m_,'UK_Ajax_Track_mask',1)
