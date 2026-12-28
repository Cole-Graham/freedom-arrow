"""Cinematic still of a shipped .fam (exact mesh + textures). args: fam out  env: AZ (deg), EL (cam height factor), DIST, LENS, SUN_AZ, SUN_EL, RX, RY, SAMPLES"""
import bpy,sys,os,math
P='/home/sam/tars/work/ba-dev/replicas/codex/work/pla-0.8/purchased-20261113';sys.path.insert(0,P);from famread import read_fam
a=sys.argv[sys.argv.index("--")+1:];fam,out=a[0],a[1];d=os.path.dirname(fam);E=os.environ.get
bpy.ops.wm.read_factory_settings(use_empty=True)
_XD=[d,'/home/sam/tars/work/ba-dev/replicas/codex/work/roc-20261125/inf/lod','/home/sam/tars/work/ba-dev/replicas/codex/work/roc-20261125/inf/atlas_infantry']
def TP(f): return next((os.path.join(x,f) for x in _XD if os.path.exists(os.path.join(x,f))),os.path.join(d,f))   # drivers use the infantry atlas
import json as _json
_mj=fam[:-4]+'.mat.json';MJ=_json.load(open(_mj)) if os.path.exists(_mj) else {}
def fx_alpha(m,t,col):
    """Transparency as FAModels draws it (.mat.json): donor/clear glass = tinted glass, MASK = alpha cut-out, BLEND = texture alpha x colour alpha."""
    e=MJ.get(f"{t}|{','.join(f'{x:.4f}' for x in col)}",{});nt=m.node_tree;b=nt.nodes['Principled BSDF']
    tx=next((n for n in nt.nodes if n.type=='TEX_IMAGE' and n.image and n.image.filepath.endswith(t)),None) if t else None
    if e.get('cockpitDonor') or e.get('clearGlass'):
        for l in list(b.inputs['Base Color'].links): nt.links.remove(l)
        b.inputs['Base Color'].default_value=(0.02,0.025,0.03,1);b.inputs['Metallic'].default_value=0;b.inputs['Roughness'].default_value=0.05
        for l in list(b.inputs['Roughness'].links)+list(b.inputs['Metallic'].links): nt.links.remove(l)
        b.inputs['Alpha'].default_value=float(e.get('opacity',0.55)) if e.get('clearGlass') else 0.6
    elif e.get('alpha')=='MASK' and tx:
        g=nt.nodes.new('ShaderNodeMath');g.operation='GREATER_THAN';g.inputs[1].default_value=float(e.get('cutoff',0.5))
        nt.links.new(tx.outputs['Alpha'],g.inputs[0]);nt.links.new(g.outputs[0],b.inputs['Alpha'])
    elif e.get('alpha')=='BLEND':
        if tx:
            mu=nt.nodes.new('ShaderNodeMath');mu.operation='MULTIPLY';mu.inputs[1].default_value=col[3]
            nt.links.new(tx.outputs['Alpha'],mu.inputs[0]);nt.links.new(mu.outputs[0],b.inputs['Alpha'])
        else: b.inputs['Alpha'].default_value=col[3]

mats={};allp=[]
for bone,subs in read_fam(fam):
    for k,sb in enumerate(subs):
        n=len(sb['pos'])//3
        V=[(-sb['pos'][3*i],-sb['pos'][3*i+2],sb['pos'][3*i+1]) for i in range(n)];allp+=V
        F=[tuple(sb['idx'][j:j+3]) for j in range(0,len(sb['idx']),3)]
        me=bpy.data.meshes.new(f'{bone}{k}');me.from_pydata(V,[],F);uvl=me.uv_layers.new()
        for poly in me.polygons:
            for li in poly.loop_indices:
                vi=me.loops[li].vertex_index;uvl.data[li].uv=(sb['uv'][2*vi],1+sb['uv'][2*vi+1])
        if os.environ.get('CNRM') and sb.get('nrm'):
            try: me.normals_split_custom_set_from_vertices([(-sb['nrm'][3*i],-sb['nrm'][3*i+2],sb['nrm'][3*i+1]) for i in range(n)])
            except Exception: pass
        t=sb['tex'];kk=(t,tuple(round(x,4) for x in sb['col'])) if not t else t
        if kk not in mats:
            m=bpy.data.materials.new(t or 'c');m.use_nodes=True;nt=m.node_tree;b=nt.nodes['Principled BSDF']
            if t and os.path.exists(TP(t)):
                tx=nt.nodes.new('ShaderNodeTexImage');tx.image=bpy.data.images.load(TP(t));nt.links.new(tx.outputs[0],b.inputs['Base Color'])
                if any(abs(x-1)>1e-3 for x in sb['col'][:3]):mx=nt.nodes.new('ShaderNodeMix');mx.data_type='RGBA';mx.blend_type='MULTIPLY';mx.inputs['Factor'].default_value=1;nt.links.new(tx.outputs[0],mx.inputs[6]);mx.inputs[7].default_value=tuple(sb['col'][:3])+(1,);nt.links.new(mx.outputs[2],b.inputs['Base Color'])
                mk=TP(t[:-4]+'_mask.png')
                if os.path.exists(mk):
                    km=nt.nodes.new('ShaderNodeTexImage');km.image=bpy.data.images.load(mk);km.image.colorspace_settings.name='Non-Color';sp=nt.nodes.new('ShaderNodeSeparateColor');nt.links.new(km.outputs[0],sp.inputs[0])
                    _e=MJ.get(f"{t}|{','.join(f'{x:.4f}' for x in sb['col'])}",{});mr=_e.get('metallicRemap',[0,1]);sr=_e.get('smoothnessRemap',[0,1]);MD=float(os.environ.get('METAL','0.3'))
                    rm=nt.nodes.new('ShaderNodeMapRange');rm.inputs[3].default_value,rm.inputs[4].default_value=mr[0]*MD,mr[1]*MD;nt.links.new(sp.outputs[0],rm.inputs[0]);nt.links.new(rm.outputs[0],b.inputs['Metallic'])
                    rs=nt.nodes.new('ShaderNodeMapRange');rs.inputs[3].default_value,rs.inputs[4].default_value=max(.35,1-sr[0]),max(.35,1-sr[1]);nt.links.new(km.outputs['Alpha'],rs.inputs[0]);nt.links.new(rs.outputs[0],b.inputs['Roughness'])
                else: b.inputs['Roughness'].default_value=0.7
                nm=TP(t[:-4]+'_n.png')
                if os.path.exists(nm):
                    ni=nt.nodes.new('ShaderNodeTexImage');ni.image=bpy.data.images.load(nm);ni.image.colorspace_settings.name='Non-Color';nn=nt.nodes.new('ShaderNodeNormalMap');nn.inputs['Strength'].default_value=float(os.environ.get('NRM','0.6'));nt.links.new(ni.outputs[0],nn.inputs['Color']);nt.links.new(nn.outputs[0],b.inputs['Normal'])
            else:b.inputs['Base Color'].default_value=tuple(sb['col'])
            fx_alpha(m,t,sb['col'])
            mats[kk]=m
        me.materials.append(mats[kk]);o=bpy.data.objects.new(me.name,me);bpy.context.collection.objects.link(o)
xs=[p[0] for p in allp];ys=[p[1] for p in allp];zs=[p[2] for p in allp]
c=((min(xs)+max(xs))/2,(min(ys)+max(ys))/2,(min(zs)+max(zs))/2);L=max(max(xs)-min(xs),max(ys)-min(ys));H=max(zs)-min(zs);z0=min(zs)
sc=bpy.context.scene;sc.render.engine='CYCLES';sc.cycles.samples=int(E('SAMPLES','96'));sc.cycles.use_denoising=True
sc.render.resolution_x=int(E('RX','2560'));sc.render.resolution_y=int(E('RY','1440'))
# ---- card render (Shawn 28 Nov): model at its in-game SCALE, yaw YAW; ground units: one fixed camera (metres) for all; air: framed per model
import mathutils
SC=float(E('SCALE','1'));YW=math.radians(float(E('YAW','0')))
objs=[o for o in bpy.data.objects if o.type=='MESH']
for o in objs: o.scale=(SC,SC,SC);o.rotation_euler=(0,0,YW)
bpy.context.view_layer.update()
pts=[o.matrix_world@v.co for o in objs for v in o.data.vertices]
xs=[p.x for p in pts];ys=[p.y for p in pts];zs=[p.z for p in pts]
off=mathutils.Vector((-(min(xs)+max(xs))/2,-(min(ys)+max(ys))/2,-min(zs)))
for o in objs: o.location=off
L=max(max(xs)-min(xs),max(ys)-min(ys));H=max(zs)-min(zs);print('dims_game',round(max(xs)-min(xs),2),round(max(ys)-min(ys),2),round(H,2))
sc=bpy.context.scene;sc.render.engine='CYCLES';sc.cycles.samples=int(E('SAMPLES','64'));sc.cycles.use_denoising=True;sc.cycles.device='CPU'
WD=float(E('WIDE','1'));sc.render.resolution_x=round(1632*WD);sc.render.resolution_y=round(1096*WD);   # WIDE: bigger frame, same px per metre (lens x WIDE)
sc.render.film_transparent=True
sc.render.image_settings.file_format='PNG';sc.render.image_settings.color_mode='RGBA'
sc.view_settings.view_transform='AgX';sc.view_settings.look='AgX - Base Contrast';sc.view_settings.exposure=float(E('EXPO','0.6'))
w=bpy.data.worlds.new('w');sc.world=w;w.use_nodes=True;w.node_tree.nodes['Background'].inputs[0].default_value=(0.40,0.41,0.44,1);w.node_tree.nodes['Background'].inputs[1].default_value=float(E('AMB','0.35'))
def aim(o,t):o.rotation_euler=(mathutils.Vector(t)-o.location).to_track_quat('-Z','Y').to_euler()
az=math.radians(float(E('AZ','-38')))
FIX=E('FIXED');CS=max(0.75,L/8.5) if E('AUTOCAM') else 1.0
R=float(E('D','13.8'))*CS if FIX else L*float(E('DIST','1.7'))     # camera distance, metres
CH=float(E('CH','3.72'))*CS if FIX else H*float(E('EL','1.0'))      # camera height
TG=float(E('TG','1.49'))*CS if FIX else H*float(E('TGT','0.4'))     # aim height
LS=max(L,8.0)   # light rig size: fixed for ground units so all are lit alike
bpy.ops.object.light_add(type='SPOT',location=(LS*0.12*math.cos(az),LS*0.12*math.sin(az),LS*2.2));s=bpy.context.object;aim(s,(0,0,0))
s.data.energy=float(E('KEY','9000'))*LS*LS/36;s.data.spot_size=math.radians(70);s.data.spot_blend=0.6;s.data.color=(1.0,0.96,0.86);s.data.shadow_soft_size=LS*0.35
bpy.ops.object.light_add(type='AREA',location=(LS*1.6*math.cos(az+0.9),LS*1.6*math.sin(az+0.9),LS*0.6));f=bpy.context.object;aim(f,(0,0,H/2));f.data.size=LS;f.data.energy=float(E('FILL','300'))*LS*LS/36;f.data.color=(0.95,0.95,0.92);f.visible_camera=False
try: f.data.use_shadow=False
except Exception: pass
if not E('NOCATCH'):
    bpy.ops.mesh.primitive_plane_add(size=max(L,8)*20,location=(0,0,0.005));g=bpy.context.object;g.is_shadow_catcher=True
bpy.ops.object.camera_add(location=(R*math.cos(az),R*math.sin(az),CH));cam=bpy.context.object;sc.camera=cam;cam.data.lens=float(E('LENS','40'))/WD   # f_px = lens*RX/36: lens / WIDE keeps px per metre in the bigger frame
bpy.ops.object.empty_add(location=(0,0,TG));tg=bpy.context.object
k=cam.constraints.new('TRACK_TO');k.target=tg;k.track_axis='TRACK_NEGATIVE_Z';k.up_axis='UP_Y'
sc.render.filepath=os.path.abspath(out);bpy.ops.render.render(write_still=True)
