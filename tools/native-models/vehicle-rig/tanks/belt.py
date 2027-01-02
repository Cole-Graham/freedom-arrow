"""blender -b --python belt.py -- TANK : only for a tank whose Armory track is made of single links. Path of the track from the middles of the links (belt.npz) and one repeating sheet of two links (left half ground side, right half wheel side), baked from the Armory links with their paint"""
import sys,os;sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from rc import *
C,O,IN=tank(args[0]);os.makedirs(O+'tex',exist_ok=True);K=C['name'];bpy.ops.wm.read_factory_settings(use_empty=True);s=bpy.context.scene
m=load(IN+C['armory']+'.fam',C.get('scale',1));Z=np.load(O+'parts.npz');b=list(Z['names']).index('L_Track');sel=Z['l']==b;F=m['f'][sel];pc=m['piece'][sel];v=m['v'];pins=[]
for q in np.unique(pc):
    i=pc==q;x=v[F[i]].reshape(-1,3);c=(x.min(0)+x.max(0))/2
    if i.sum()==C['links']['tris'] and abs(abs(c[0])-C['links']['x'])<.03:pins.append(c)
pins=np.array(pins);N=len(pins);left=set(range(1,N));path=[0]
while left:i=min(left,key=lambda k:np.linalg.norm(pins[k]-pins[path[-1]]));path.append(i);left.remove(i)
p=pins[path][:,1:];area=np.sum(p[:,0]*np.roll(p[:,1],-1)-p[:,1]*np.roll(p[:,0],-1));p=p[::-1] if area<0 else p
d=np.linalg.norm(np.roll(p,-1,0)-p,axis=1);pitch=float(np.median(d));print('BELT links',N,'pitch',round(pitch,4),'steps from',d.min().round(3),'to',d.max().round(3),'length',d.sum().round(2));assert d.max()<C['links'].get('max_step',1.35)*pitch and d.min()>.6*pitch,'the path jumps'
x=v[np.unique(F)];yo=float(x[:,1].min());bot=[i for i in range(N) if p[i,0]<p[:,0].min()+.03];y=float(p[bot,0].mean());x0,x1=float(x[:,0].min()),float(x[:,0].max());np.savez(O+'belt.npz',p=p,x=[x0,x1],outer=y-yo,pitch=pitch,thick=C['links'].get('thick',.09));print('BELT x',round(x0,3),round(x1,3),'ground under the middle of a link',round(y-yo,3))
B=lambda v:np.stack([-v[:,0],-v[:,2],v[:,1]],1);me=bpy.data.meshes.new('links');q,inv=np.unique(F,return_inverse=True);inv=inv.reshape(-1,3)[:,::-1];me.from_pydata(B(v[q]).tolist(),[],inv.tolist());l=me.uv_layers.new(name='UVMap');l.data.foreach_set('uv',m['uv'][q][inv.ravel()].ravel());me.normals_split_custom_set_from_vertices(B(m['n'][q]).tolist());o=bpy.data.objects.new('links',me);s.collection.objects.link(o)
i=min(bot,key=lambda i:abs(p[i,1]));z0=float(p[i,1])-pitch*.5;L=2*pitch;PX=(1024,256)
def plane(n,wheel):
    h=y+.2 if wheel else yo-.03;U=np.array([[x0,h,z0],[x1,h,z0],[x1,h,z0+L],[x0,h,z0+L]]);a=bpy.data.meshes.new(n);a.from_pydata(B(U).tolist(),[],[(0,1,2,3)]);a.update();k=.5 if wheel else 0.;uv=[(k,1),(k+.5,1),(k+.5,0),(k,0)];l=a.uv_layers.new()
    for g in range(4):l.data[a.loops[g].index].uv=uv[a.loops[g].vertex_index]
    if a.polygons[0].normal.z*(1 if wheel else -1)<0:a.flip_normals()
    b=bpy.data.objects.new(n,a);s.collection.objects.link(b);return b
P=[plane('ground',0),plane('wheel',1)];mt=bpy.data.materials.new('t');mt.use_nodes=True;[q.data.materials.append(mt) for q in P];nd=mt.node_tree.nodes.new('ShaderNodeTexImage');mt.node_tree.nodes.active=nd
hm=bpy.data.materials.new('h');hm.use_nodes=True;t=hm.node_tree;N_=t.nodes;me.materials.append(hm);BS=N_['Principled BSDF'];E=N_.new('ShaderNodeEmission');OUT=N_['Material Output'];G=O+'png/'+C['armory']+'_'+C['track_tex']
def im(p_,nc):q=N_.new('ShaderNodeTexImage');q.image=bpy.data.images.load(p_);q.image.colorspace_settings.name='Non-Color' if nc else 'sRGB';q.image.alpha_mode='CHANNEL_PACKED';return q
Cc,Ms,Nn=im(G+'.png',0),im(G+'_mask.png',1),im(G+'_n.png',1);nm=N_.new('ShaderNodeNormalMap');t.links.new(Nn.outputs[0],nm.inputs['Color']);t.links.new(nm.outputs[0],BS.inputs['Normal'])
s.render.engine='CYCLES';s.cycles.device='CPU';s.cycles.samples=16;s.render.threads_mode='FIXED';s.render.threads=8;s.render.bake.use_selected_to_active=True;s.render.bake.max_ray_distance=.35;s.render.bake.margin=0
def bake(kind,link,name,nc):
    w=bpy.data.images.new(name,*PX,float_buffer=False);w.colorspace_settings.name='Non-Color' if nc else 'sRGB';nd.image=w
    t.links.new(link,E.inputs[0]) if kind=='EMIT' else 0;t.links.new(E.outputs[0] if kind=='EMIT' else BS.outputs[0],OUT.inputs[0]);r=[]
    for q in P:bpy.ops.object.select_all(action='DESELECT');o.select_set(True);q.select_set(True);bpy.context.view_layer.objects.active=q;w.pixels.foreach_set(np.zeros(PX[0]*PX[1]*4,'f4'));bpy.ops.object.bake(type=kind,use_clear=True);r.append(np.array(w.pixels[:]).reshape(PX[1],PX[0],4))
    h=PX[0]//2;return np.concatenate([r[0][:,:h],r[1][:,h:]],1)
def save(a,name,nc):w=bpy.data.images.new(name,*PX,alpha=True);w.colorspace_settings.name='Non-Color' if nc else 'sRGB';w.alpha_mode='CHANNEL_PACKED';w.pixels[:]=a.astype('f4').ravel().tolist();w.filepath_raw=O+f'tex/{name}.png';w.file_format='PNG';w.save()
c_=bake('EMIT',Cc.outputs[0],'c',0);n_=bake('NORMAL',None,'n',1);m_=bake('EMIT',Ms.outputs[0],'m',1);a_=bake('EMIT',Ms.outputs[1],'a',1);s.cycles.samples=64;ao=bake('AO',None,'ao',1)
hit=c_[...,:3].sum(-1)>1e-4;print('BELT sheet covered by links',hit.mean().round(3));mean=c_[hit][:,:3].mean(0);dark=mean*.45      # between the links: the links' own colour, darker, never black (V1033)
gap=~hit;c_[gap,:3]=dark;n_[gap]=[.5,.5,1,1];m_[gap,:3]=[0,.2,0];a_[gap,:3]=.1;c_[...,3]=1
m_[...,1]=np.minimum(m_[...,1],.25+.75*ao[...,0]);m_[...,3]=a_[...,0];c_[...,:3]*=(.45+.55*ao[...,:1]);n_[...,3]=1;save(c_,K+'_Track_c',0);save(n_,K+'_Track_n',1);save(m_,K+'_Track_mask',1);print('BELT mean colour',mean.round(3),'DONE')
