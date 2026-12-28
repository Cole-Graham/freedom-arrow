import bpy,sys,numpy as np,time
from pathlib import Path
O=Path('/home/sam/linuxai/scratch/m1e3/bk'); O.mkdir(exist_ok=True)
bpy.ops.wm.open_mainfile(filepath=sys.argv[sys.argv.index('--')+1],load_ui=False); N=int(sys.argv[-1])
T='/home/sam/tars/work/ba-dev/replicas/codex/work/new-assets-1221/x/m1e3/M1E3/Textures/'
S=bpy.context.scene; ms=[o for o in S.objects if o.type=='MESH']; base=lambda o:o.name.split('__')[0]
HULL=('Bow','Aft','CoverL','CoverR','BracketL','BracketR','ApronLFront','ApronLRear','ApronRFront','ApronRRear','RearTrim','AftLights','BowLights')
grp=lambda n:'run' if n.startswith(('Wheel','Track')) else 'hull' if n in HULL else 'turret'
for o in ms:   # bake UV: representative faces in place, copies out of the sheet
    me=o.data; u=np.empty(len(me.loops)*2,np.float32); me.uv_layers['clean'].data.foreach_get('uv',u); s=np.empty(len(me.polygons),bool); me.attributes['rep'].data.foreach_get('value',s)
    u=u.reshape(-1,3,2); u[~s]+=7; b=me.uv_layers.new(name='bake',do_init=False); b.data.foreach_set('uv',u.ravel()); me.uv_layers.active=b; b.active_render=True
S.render.engine='CYCLES'; S.cycles.device='CPU'; S.render.bake.margin=0; S.render.bake.use_clear=True; S.world=S.world or bpy.data.worlds.new('w')
mats={m for o in ms for m in o.data.materials}; I={}
for m in mats:
    nt=m.node_tree; nt.nodes.clear(); n=nt.nodes.new; out=n('ShaderNodeOutputMaterial'); em=n('ShaderNodeEmission'); em.name='EM'; bs=n('ShaderNodeBsdfPrincipled'); bs.name='BS'; uv=n('ShaderNodeUVMap'); uv.uv_map='M1E3A_UV'
    for k in ('Color','Roughness','Metallic','Normal'):
        t=n('ShaderNodeTexImage'); t.name=k; t.image=bpy.data.images.load(T+m.name+'_'+k+'.png',check_existing=True); t.image.colorspace_settings.name='Non-Color'; nt.links.new(uv.outputs[0],t.inputs[0])
    nm=n('ShaderNodeNormalMap'); nm.uv_map='M1E3A_UV'; nt.links.new(nt.nodes['Normal'].outputs[0],nm.inputs['Color']); nt.links.new(nm.outputs[0],bs.inputs['Normal'])
    g=n('ShaderNodeNewGeometry'); g.name='GEO'; t=n('ShaderNodeTexImage'); t.name='TARGET'; nt.nodes.active=t; out.name='OUT'
def run(g,key,size,kind,samples,wire,ch,**kw):
    im=bpy.data.images.new(f'{g}_{key}',size,size,alpha=True,float_buffer=True); im.colorspace_settings.name='Non-Color'; im.generated_color=(0,0,0,0)
    for m in mats:
        nt=m.node_tree; nt.nodes['TARGET'].image=im; wire(nt)
    for o in S.objects: o.select_set(o in ms and grp(base(o))==g)
    bpy.context.view_layer.objects.active=next(o for o in ms if grp(base(o))==g); S.cycles.samples=samples; t0=time.time()
    bpy.ops.object.bake(type=kind,margin=0,use_clear=True,**kw)
    a=np.empty(size*size*4,np.float32); im.pixels.foreach_get(a); a=a.reshape(size,size,4)[::-1]; np.save(O/f'{g}_{key}.npy',a[:,:,ch].astype(np.float16 if key!='pos' else np.float32)); bpy.data.images.remove(im); print('BAKED',g,key,size,round(time.time()-t0,1),'s cover',round(float((a[:,:,3]>0).mean()),3),flush=True)
em=lambda src,sock=0:(lambda nt:(nt.links.new(nt.nodes[src].outputs[sock],nt.nodes['EM'].inputs[0]),nt.links.new(nt.nodes['EM'].outputs[0],nt.nodes['OUT'].inputs[0])))
bs=lambda nt:nt.links.new(nt.nodes['BS'].outputs[0],nt.nodes['OUT'].inputs[0])
L=bpy.context.scene.world.light_settings; L.distance=14
for g in ('turret','hull','run'):
    n=N if g!='run' else N//2
    run(g,'color',n,'EMIT',1,em('Color'),slice(0,4)); run(g,'rough',n,'EMIT',1,em('Roughness'),slice(0,1)); run(g,'metal',n,'EMIT',1,em('Metallic'),slice(0,1))
    run(g,'pos',n,'EMIT',1,em('GEO','Position'),slice(0,3)); run(g,'nrm',n,'NORMAL',1,bs,slice(0,3),normal_space='TANGENT'); run(g,'gn',n,'EMIT',1,em('GEO','True Normal'),slice(0,3))
    run(g,'ao',n//2,'AO',48,bs,slice(0,1))
print('ALL BAKED')
