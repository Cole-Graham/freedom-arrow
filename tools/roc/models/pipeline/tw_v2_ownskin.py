"""Our own uniform skin for a seller-textured .fam (Osama 2 Dec 2026 10:0x, thread China cosmetic work: "we want to make our own textures and
make it more uniform. For UK I want a desert camo color for all units and a medium-dark Grey alternative option. For the French I want the camo
from the Tiger applied on all the units"; "EBRC needs remapping, so does the griffons and VBC ... the textures are stretched around").
Why a new layout: these WARNO rips reuse texture space (mirrored sides, tiled trims; 44 of 63 sheets > 3% shared), so anything baked per spot
overwrites itself (the 2 Dec patches). Every paintable part (not glass, not the excluded track / wheel / lamp sheets) gets one fresh, non-overlapping
UV atlas (Smart UV Project over the whole model, packed together). Into it we bake, per spot:
  colour = mix(seller colour, OUR PAINT x seller detail, paint weight) x AO, with worn lighter paint on exposed edges (the 5-step "vanilla" layers)
     paint  = scheme colour in model space (plain + slow variation, or 3-tone camo), so it is continuous across parts and seams
     detail = seller luminance / its local average (panel lines, grime, bolts; their own camo blotches mostly cancel), clamped
     weight = 0 on near-black texels (rubber, holes), so tyres and dark gaps keep the seller look
  mask   = seller mask (R metal, B), G = seller G x AO, A = seller smoothness (capped by the caller)
  normal = seller normal map re-baked into the new tangent space
Writes OUT/<stem>.fam (paint parts point at <stem>_own.png, other parts untouched), OUT/<stem>.mat.json, OUT/<stem>_own.png (default scheme),
OUT/<stem>_own@<Scheme>.png (other schemes), OUT/<stem>_own_mask.png, OUT/<stem>_own_n.png.
usage: blender -b -P ownskin.py -- FAM TEXDIR MAT.json CFG.json OUTDIR      (GPU=1 for OptiX)
CFG: {"atlas":4096, "exclude":["m_x_static_tex0.png",...], "default":"Desert", "schemes":{"Desert":{"type":"plain","rgb":[r,g,b]},
      "Grey":{...}, "CE":{"type":"ce","rgb":[[green],[brown],[black]],"scale":0.45}}, "detail":0.8, "weld":1e-5}"""
import bpy,bmesh,sys,os,json,math,numpy as np
H=os.path.dirname(os.path.abspath(__file__));sys.path.insert(0,H);from famread import read_fam
a=sys.argv[sys.argv.index('--')+1:];FAM,TEX,MATJ,CFGP,OUT=a[:5];os.makedirs(OUT,exist_ok=True)
C=json.load(open(CFGP));R=int(C.get('atlas',4096));STEM=C.get('stem') or os.path.basename(FAM)[:-4];NEW=f'{STEM}_own.png'
E=os.environ.get
bpy.ops.wm.read_factory_settings(use_empty=True)
parts=read_fam(FAM);MJ=json.load(open(MATJ))
def skey(s):return s['tex']+'|'+','.join('%.4f'%x for x in s['col'])
def props(t):
    if '|' in t:return (MJ.get(t,{}),t)   # full key tex|colour (flat-colour parts, 4 Dec)
    k=[k for k in MJ if k.split('|')[0]==t];return (MJ[k[0]],k[0]) if k else ({},None)
EX=set(C.get('exclude',[]))
def paintable(s):
    t=s['tex'];p,_=props(skey(s))
    if p.get('alpha','OPAQUE')=='BLEND' or p.get('clearGlass') or p.get('cockpitDonor') or s['col'][3]<0.99:return False
    if not t:   # flat-colour parts (Taiwan v2 from the seller .blend, 4 Dec: HF-IIE has no textures at all): white sheet x the part colour; near-black (rubber) stays as it is
        c=s['col'];return C.get('flat',True) and 0.2126*c[0]+0.7152*c[1]+0.0722*c[2]>float(C.get('flat_min',0.02))
    return t not in EX and os.path.exists(f'{TEX}/{t}')

# ---------- images ----------
def load(path,noncolor=False):
    im=bpy.data.images.load(path);im.colorspace_settings.name='Non-Color' if noncolor else 'sRGB';return im
def px(im):
    w,h=im.size;A=np.empty(w*h*4,np.float32);im.pixels.foreach_get(A);return A.reshape(h,w,4)
def box(x,r):   # separable box blur, edges wrap (sheets tile)
    for ax in (0,1):
        c=np.cumsum(np.concatenate([np.take(x,range(-r-1,0),axis=ax),x,np.take(x,range(0,r),axis=ax)],axis=ax),axis=ax)
        n=x.shape[ax];x=(np.take(c,range(2*r+1,2*r+1+n),axis=ax)-np.take(c,range(0,n),axis=ax))/(2*r+1)
    return x
def newimg(name,arr,noncolor=True):
    h,w=arr.shape[:2];im=bpy.data.images.new(name,w,h,alpha=True,float_buffer=True);im.colorspace_settings.name='Non-Color' if noncolor else 'sRGB'
    im.pixels.foreach_set(arr.astype(np.float32).ravel());im.pack();return im
DS=float(C.get('detail',0.8))
cache={}
def sheet(t):
    if t in cache:return cache[t]
    if not t:
        col=newimg('flatwhite',np.ones((8,8,4),np.float32),False);D=np.dstack([np.ones((8,8)),np.ones((8,8)),np.zeros((8,8)),np.ones((8,8))])
        cache[t]=dict(col=col,dw=newimg('dw_flat',D),mask=None,nrm=None);return cache[t]
    col=load(f'{TEX}/{t}');A=px(col)
    if A.shape[0]>1024:k=A.shape[0]//1024;A=A[:A.shape[0]//k*k,:A.shape[1]//k*k].reshape(A.shape[0]//k,k,A.shape[1]//k,k,4).mean((1,3))   # detail/weight at <=1K (speed; sampled through the same UVs)
    lum=(0.2126*A[...,0]+0.7152*A[...,1]+0.0722*A[...,2])   # stored (sRGB) values
    r=max(2,A.shape[1]//340)   # ~6 px at 2K-equivalent
    loc=box(box(box(lum,r),r),r)
    det=np.clip(lum/np.maximum(loc,1e-4),0.7,1.3);det=1+DS*(det-1)
    w0,w1=C.get('wt',[0.02,0.05]);wt=np.clip((lum-w0)/(w1-w0),0,1)   # only near-black texels (holes, gaps) keep the seller colour; 0.05..0.12 let the Ajax's dark camo blotches through (2 Dec)
    D=np.dstack([det,wt,np.zeros_like(det),np.ones_like(det)])
    m=f'{TEX}/{t[:-4]}_mask.png';n=f'{TEX}/{t[:-4]}_n.png'
    cache[t]=dict(col=col,dw=newimg('dw_'+t,D),mask=load(m,True) if os.path.exists(m) else None,nrm=load(n,True) if os.path.exists(n) else None);return cache[t]

# ---------- wheels keep the seller texture (2 Dec 12:1x: the Archer's tyres share a sheet with its body and came out sand) ----------
def wheel_tris(P,I):
    """Triangles of loose pieces that look like a tyre: touching the ground, round in side view (height ~ length 0.5-1.8 m), 0.15-0.9 m wide."""
    if len(P)==0 or len(I)==0:return np.zeros(len(I),bool)
    k=np.round(P/1e-4).astype(np.int64);_,inv=np.unique(k,axis=0,return_inverse=True);inv=inv.ravel();par=np.arange(inv.max()+1)
    def f(x):
        r=x
        while par[r]!=r:r=par[r]
        while par[x]!=r:par[x],x=r,par[x]
        return r
    for a,b,c in inv[I]:
        ra,rb,rc=f(a),f(b),f(c);par[rb]=ra;par[rc]=ra
    root=np.array([f(x) for x in range(len(par))]);tr=root[inv[I[:,0]]];m=np.zeros(len(I),bool)
    for g in np.unique(tr):
        t=tr==g;Q=P[np.unique(I[t])];lo,hi=Q.min(0),Q.max(0);d=hi-lo
        if lo[1]<0.25 and 0.5<=d[1]<=1.8 and abs(d[1]-d[2])<0.2*d[1] and 0.15<=d[0]<=0.9:m|=t
    return m
def gun_tris(P,I):
    """Triangles of loose pieces shaped like a gun barrel (Osama 2 Dec 12:3x "Make sure guns are left on the same color", "The barrel of the ajax
    got painted"): long (>= 0.8 m), thin and round in section (both other extents <= 0.32 m and within 2x of each other), not vertical
    (antennas), clear of the ground."""
    if len(P)==0 or len(I)==0:return np.zeros(len(I),bool)
    k=np.round(P/1e-4).astype(np.int64);_,inv=np.unique(k,axis=0,return_inverse=True);inv=inv.ravel();par=np.arange(inv.max()+1)
    def f(x):
        r=x
        while par[r]!=r:r=par[r]
        while par[x]!=r:par[x],x=r,par[x]
        return r
    for a,b,c in inv[I]:
        ra,rb,rc=f(a),f(b),f(c);par[rb]=ra;par[rc]=ra
    root=np.array([f(x) for x in range(len(par))]);tr=root[inv[I[:,0]]];m=np.zeros(len(I),bool)
    for g in np.unique(tr):
        t=tr==g;Q=P[np.unique(I[t])]
        if len(Q)<8 or Q[:,1].min()<0.5:continue
        c=Q-Q.mean(0);w,v=np.linalg.eigh(c.T@c);ax=v[:,2];pr=c@v;ext=pr.max(0)-pr.min(0)   # extents along the 3 principal axes (small..large)
        if ext[2]>=0.8 and ext[1]<=0.32 and ext[0]<=0.32 and ext[1]<=2*max(ext[0],1e-3) and abs(ax[1])<0.9:m|=t
    return m
KEEP={}
# ---------- meshes ----------
objs=[]
for bi,(bone,subs) in enumerate(parts):
    for si,s in enumerate(subs):
        if not paintable(s):continue
        P=np.array(s['pos']).reshape(-1,3);I=np.array(s['idx'],dtype=np.int64).reshape(-1,3);U=np.array(s['uv']).reshape(-1,2)
        wm=wheel_tris(P,I) if C.get('wheels',True) else np.zeros(len(I),bool)
        if C.get('guns',True):wm|=gun_tris(P,I)
        if True:
            if wm.any():KEEP[(bi,si)]=I[wm];I=I[~wm]
            if not len(I):continue
        me=bpy.data.meshes.new(f'{bi}_{si}');me.from_pydata(np.c_[-P[:,0],-P[:,2],P[:,1]].tolist(),[],I.tolist())
        L=me.uv_layers.new(name='seller');L.data.foreach_set('uv',U[I.ravel()].ravel())
        at=me.attributes.new('ovi','INT','CORNER');at.data.foreach_set('value',I.ravel().astype(np.int32))
        bm=bmesh.new();bm.from_mesh(me);bmesh.ops.remove_doubles(bm,verts=bm.verts,dist=float(C.get('weld',1e-5)));bm.to_mesh(me);bm.free()
        me.uv_layers.new(name='atlas');me.uv_layers.active=me.uv_layers['atlas'];me.uv_layers['atlas'].active_render=True
        o=bpy.data.objects.new(f'{bi}_{si}',me);bpy.context.collection.objects.link(o);o['bi']=bi;o['si']=si;o['tex']=s['tex'];o['key']=skey(s);objs.append(o)
print('PAINT parts',len(objs),'tris',sum(len(o.data.polygons) for o in objs),flush=True)

# ---------- one atlas for all paint parts ----------
for o in bpy.data.objects:o.select_set(o in objs)
bpy.context.view_layer.objects.active=objs[0];bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT')
bpy.ops.uv.smart_project(angle_limit=math.radians(float(C.get('angle',66))),island_margin=0.0,area_weight=0.0,correct_aspect=True,scale_to_bounds=False)
bpy.ops.uv.select_all(action='SELECT');bpy.ops.uv.average_islands_scale()
bpy.ops.uv.pack_islands(rotate=True,margin=float(C.get('margin',0.001)),shape_method='CONCAVE',margin_method='FRACTION')   # 46% of the atlas covered on Challenger 3 (pack test)
bpy.ops.object.mode_set(mode='OBJECT');print('UNWRAPPED',flush=True)

# ---------- materials ----------
sc=bpy.context.scene;sc.render.engine='CYCLES'
if E('GPU')=='1':
    pr=bpy.context.preferences.addons['cycles'].preferences;pr.compute_device_type='OPTIX';pr.get_devices()
    for d in pr.devices:d.use=d.type in ('OPTIX','CUDA')
    sc.cycles.device='GPU'
sc.render.bake.margin=int(C.get('bake_margin',8));sc.render.bake.use_clear=True
TGT={}
def target(name,noncolor):
    im=bpy.data.images.new(name,R,R,alpha=False);im.colorspace_settings.name='Non-Color' if noncolor else 'sRGB';TGT[name]=im;return im
camo=bpy.data.node_groups.new('CAMO','ShaderNodeTree')
camo.interface.new_socket('Vector',in_out='INPUT',socket_type='NodeSocketVector');camo.interface.new_socket('Color',in_out='OUTPUT',socket_type='NodeSocketColor')
def lin(c):c=np.array(c,float)/255;return list(np.where(c<=0.04045,c/12.92,((c+0.055)/1.055)**2.4))+[1.0]
def set_scheme(s):
    g=camo;g.nodes.clear();gi=g.nodes.new('NodeGroupInput');go=g.nodes.new('NodeGroupOutput');L=g.links.new
    if s['type']=='plain':
        n=g.nodes.new('ShaderNodeTexNoise');n.inputs['Scale'].default_value=float(s.get('scale',0.35));n.inputs['Detail'].default_value=3;L(gi.outputs[0],n.inputs['Vector'])
        r=g.nodes.new('ShaderNodeMapRange');r.inputs[3].default_value=1-float(s.get('vary',0.05));r.inputs[4].default_value=1+float(s.get('vary',0.05));L(n.outputs['Fac'],r.inputs[0])
        c=g.nodes.new('ShaderNodeRGB');c.outputs[0].default_value=lin(s['rgb'])
        m=g.nodes.new('ShaderNodeVectorMath');m.operation='SCALE';L(c.outputs[0],m.inputs[0]);L(r.outputs[0],m.inputs['Scale']);L(m.outputs[0],go.inputs[0])
    else:   # 3-tone camo: base colour, then two independent blotch layers on top (French CE: green base, brown, black)
        cols=[lin(x) for x in s['rgb']];prev=g.nodes.new('ShaderNodeRGB');prev.outputs[0].default_value=cols[0];out=prev.outputs[0]
        for k,(cc,th) in enumerate(zip(cols[1:],s.get('cover',[0.52,0.6]))):
            n=g.nodes.new('ShaderNodeTexNoise');n.noise_dimensions='3D';n.inputs['Scale'].default_value=float(s.get('scale',0.45))*(1+0.25*k);n.inputs['Detail'].default_value=2.5;n.inputs['Roughness'].default_value=0.45
            mp=g.nodes.new('ShaderNodeMapping');mp.inputs['Location'].default_value=(17.3*(k+1),5.1*(k+1),9.7*(k+1));L(gi.outputs[0],mp.inputs[0]);L(mp.outputs[0],n.inputs['Vector'])
            st=g.nodes.new('ShaderNodeMapRange');st.inputs[1].default_value=th-0.006;st.inputs[2].default_value=th+0.006;L(n.outputs['Fac'],st.inputs[0])
            c=g.nodes.new('ShaderNodeRGB');c.outputs[0].default_value=cc
            mx=g.nodes.new('ShaderNodeMix');mx.data_type='RGBA';L(st.outputs[0],mx.inputs[0]);L(out,mx.inputs[6]);L(c.outputs[0],mx.inputs[7]);out=mx.outputs[2]
        L(out,go.inputs[0])
MODE={'v':'colour'}
mats={}
def build(key):
    t=key.split('|')[0];S=sheet(t);m=bpy.data.materials.new(key);m.use_nodes=True;nt=m.node_tree;nt.nodes.clear();N=nt.nodes.new;L=nt.links.new
    out=N('ShaderNodeOutputMaterial');em=N('ShaderNodeEmission');uv=N('ShaderNodeUVMap');uv.uv_map='seller'
    def tex(im,ext='REPEAT'):
        x=N('ShaderNodeTexImage');x.image=im;x.extension=ext;L(uv.outputs[0],x.inputs[0]);return x
    col=tex(S['col']);col.name='SELLERCOL';dw=tex(S['dw']);sep=N('ShaderNodeSeparateColor');L(dw.outputs[0],sep.inputs[0])
    tc=N('ShaderNodeTexCoord');cg=N('ShaderNodeGroup');cg.node_tree=camo;L(tc.outputs['Object'],cg.inputs[0])
    pd=N('ShaderNodeVectorMath');pd.operation='SCALE';L(cg.outputs[0],pd.inputs[0]);L(sep.outputs[0],pd.inputs['Scale'])
    mix=N('ShaderNodeMix');mix.data_type='RGBA';L(sep.outputs[1],mix.inputs[0]);L(col.outputs[0],mix.inputs[6]);L(pd.outputs[0],mix.inputs[7])
    if C.get('keep_seller'):   # layers only (PzH 2000, Osama 2 Dec 10:1x 'pzh2000 needs layers too'): seller colour, our AO + worn edges
        nt.links.remove(mix.inputs[0].links[0]);mix.inputs[0].default_value=0.0
    ao=N('ShaderNodeAmbientOcclusion');ao.samples=16;ao.inputs['Distance'].default_value=float(C.get('ao_dist',0.08))
    aor=N('ShaderNodeMapRange');aor.inputs[3].default_value=float(C.get('ao_min',0.6));L(ao.outputs['AO'],aor.inputs[0])
    dark=N('ShaderNodeMix');dark.data_type='RGBA';dark.blend_type='MULTIPLY';dark.inputs[0].default_value=1;L(mix.outputs[2],dark.inputs[6]);L(aor.outputs[0],dark.inputs[7])
    bev=N('ShaderNodeBevel');bev.samples=8;bev.inputs['Radius'].default_value=float(C.get('bevel',0.02));geo=N('ShaderNodeNewGeometry')
    dp=N('ShaderNodeVectorMath');dp.operation='DOT_PRODUCT';L(bev.outputs['Normal'],dp.inputs[0]);L(geo.outputs['Normal'],dp.inputs[1])
    er=N('ShaderNodeMapRange');er.inputs[1].default_value=0.995;er.inputs[2].default_value=0.90;er.inputs[4].default_value=float(C.get('edge',0.6));L(dp.outputs['Value'],er.inputs[0])
    cv=N('ShaderNodeMath');cv.operation='MULTIPLY';cv.use_clamp=True;L(er.outputs[0],cv.inputs[0]);L(ao.outputs['AO'],cv.inputs[1])
    cv2=N('ShaderNodeMath');cv2.operation='MULTIPLY';cv2.use_clamp=True;L(cv.outputs[0],cv2.inputs[0]);L(sep.outputs[1],cv2.inputs[1])
    hsv=N('ShaderNodeHueSaturation');hsv.inputs['Saturation'].default_value=0.7;hsv.inputs['Value'].default_value=1.45;L(mix.outputs[2],hsv.inputs['Color'])
    edge=N('ShaderNodeMix');edge.data_type='RGBA';L(cv2.outputs[0],edge.inputs[0]);L(dark.outputs[2],edge.inputs[6]);L(hsv.outputs[0],edge.inputs[7])
    # mask passes: seller mask RGB with G x AO, or its alpha
    if S['mask']:
        mk=tex(S['mask']);ms=N('ShaderNodeSeparateColor');L(mk.outputs[0],ms.inputs[0])
        g2=N('ShaderNodeMath');g2.operation='MULTIPLY';L(ms.outputs[1],g2.inputs[0]);L(aor.outputs[0],g2.inputs[1])
        # multilayer (Osama 2 Dec 11:3x "I don't want to bake in the textures I want the full high fidelity multilayers"): worn edges live in the
        # mask (bare metal, a little shinier), occlusion in its G layer; the colour layer stays clean paint + seller detail
        r2=N('ShaderNodeMath');r2.operation='MAXIMUM';L(ms.outputs[0],r2.inputs[0]);w7=N('ShaderNodeMath');w7.operation='MULTIPLY';w7.inputs[1].default_value=float(C.get('wear_metal',0.7));L(cv2.outputs[0],w7.inputs[0]);L(w7.outputs[0],r2.inputs[1])
        a2=N('ShaderNodeMath');a2.operation='MULTIPLY_ADD';a2.use_clamp=True;L(cv2.outputs[0],a2.inputs[0]);a2.inputs[1].default_value=float(C.get('wear_gloss',0.25));L(mk.outputs['Alpha'],a2.inputs[2])
        mc=N('ShaderNodeCombineColor');L(r2.outputs[0],mc.inputs[0]);L(g2.outputs[0],mc.inputs[1]);L(ms.outputs[2],mc.inputs[2]);mrgb=mc.outputs[0];ma=a2.outputs[0]
    else:
        # no seller mask (ROC models, 2 Dec): the material's own metallic / smoothness (mat.json) as the base, plus our AO and wear
        pp,_=props(key);mv=float(pp.get('metallic',0.1));sv=float(pp.get('smoothness',0.3))
        r2=N('ShaderNodeMath');r2.operation='MAXIMUM';r2.inputs[0].default_value=mv;w7=N('ShaderNodeMath');w7.operation='MULTIPLY';w7.inputs[1].default_value=float(C.get('wear_metal',0.7));L(cv2.outputs[0],w7.inputs[0]);L(w7.outputs[0],r2.inputs[1])
        mc=N('ShaderNodeCombineColor');L(r2.outputs[0],mc.inputs[0]);L(aor.outputs[0],mc.inputs[1]);mc.inputs[2].default_value=1;mrgb=mc.outputs[0]
        a2=N('ShaderNodeMath');a2.operation='MULTIPLY_ADD';a2.use_clamp=True;L(cv2.outputs[0],a2.inputs[0]);a2.inputs[1].default_value=float(C.get('wear_gloss',0.25));a2.inputs[2].default_value=sv;ma=a2.outputs[0]
    # normal pass: seller normal through its own tangents, re-baked into the atlas tangents
    bs=N('ShaderNodeBsdfPrincipled')
    if S['nrm']:
        nn=tex(S['nrm']);nm=N('ShaderNodeNormalMap');nm.uv_map='seller';L(nn.outputs[0],nm.inputs['Color'])
    b2=N('ShaderNodeBevel');b2.samples=16;b2.inputs['Radius'].default_value=float(C.get('bevel_n',0.012))   # rounded panel edges in the normal layer
    if S['nrm']:L(nm.outputs[0],b2.inputs['Normal'])
    L(b2.outputs['Normal'],bs.inputs['Normal'])
    sw={'colour':mix.outputs[2] if C.get('multilayer',True) else edge.outputs[2],'mrgb':mrgb,'ma':ma}
    tn=N('ShaderNodeTexImage');tn.name='BAKE';u2=N('ShaderNodeUVMap');u2.uv_map='atlas';L(u2.outputs[0],tn.inputs[0]);nt.nodes.active=tn
    return m,sw,em,bs,out
for o in objs:
    t=o['key'] if not o['tex'] else o['tex']
    if t not in mats:mats[t]=build(t if '|' in t else props(t)[1] or t+'|')
    o.data.materials.append(mats[t][0])
# one object for the bakes (2 Dec: the ROC Land Sword II's 256 parts were baked one by one, ~30 min per pass); 'part' maps faces back
META=[(o['bi'],o['si'],o['tex']) for o in objs];PIDX={(m[0],m[1]):i for i,m in enumerate(META)}
for i,o in enumerate(objs):
    at=o.data.attributes.new('part','INT','FACE');at.data.foreach_set('value',np.full(len(o.data.polygons),i,np.int32))
for o in bpy.data.objects:o.select_set(o in objs)
bpy.context.view_layer.objects.active=objs[0];bpy.ops.object.join();JO=bpy.context.view_layer.objects.active;objs=[JO]
print('JOINED',len(JO.data.polygons),'faces',flush=True)
def bake(kind,img):
    for t,(m,sw,em,bs,out) in mats.items():
        nt=m.node_tree;nt.nodes['BAKE'].image=img;nt.nodes.active=nt.nodes['BAKE']
        for l in list(out.inputs[0].links):nt.links.remove(l)
        if kind=='normal':nt.links.new(bs.outputs[0],out.inputs[0])
        else:
            for l in list(em.inputs['Color'].links):nt.links.remove(l)
            nt.links.new(sw[kind],em.inputs['Color']);nt.links.new(em.outputs[0],out.inputs[0])
    for o in bpy.data.objects:o.select_set(o in objs)
    bpy.context.view_layer.objects.active=objs[0]
    sc.cycles.samples={'colour':4,'normal':16}.get(kind,int(C.get('samples',32)))   # mask: AO + bevel wear; normal: bevel
    if kind=='normal':bpy.ops.object.bake(type='NORMAL',normal_space='TANGENT')
    else:bpy.ops.object.bake(type='EMIT')
def save(img,path):
    img.filepath_raw=path;img.file_format='PNG';img.save();print('SAVED',path,flush=True)
sch=C['schemes'];D=C['default']
for name in [D]+[k for k in sch if k!=D]:
    set_scheme(sch[name]);im=target('c_'+name,False);bake('colour',im)
    save(im,f'{OUT}/{NEW}' if name==D else f'{OUT}/{NEW[:-4]}@{name}.png')
# seller paint schemes (ROC CM-32/33/34 Dust + Mosaic, HF-IIE Camo, Mirage GreyCamo; 2 Dec): same atlas, the scheme's colour sheet where the
# seller has one (<tex>@Scheme.png), the default sheet elsewhere -> <stem>_own@Scheme.png, so the paint button keeps working
for scn in C.get('seller_schemes',[]):
    for t,(m,sw,em,bs,out) in mats.items():
        if '|' in t:continue
        p=f'{TEX}/{t[:-4]}@{scn}.png';m.node_tree.nodes['SELLERCOL'].image=load(p) if os.path.exists(p) else sheet(t)['col']
    im=target('s_'+scn,False);bake('colour',im);save(im,f'{OUT}/{NEW[:-4]}@{scn}.png')
for t,(m,sw,em,bs,out) in mats.items():m.node_tree.nodes['SELLERCOL'].image=sheet(t.split('|')[0] if '|' in t else t)['col']
im=target('mrgb',True);bake('mrgb',im);A=px(im)
im2=target('ma',True);bake('ma',im2);B=px(im2)
A[...,3]=B[...,0];mm=bpy.data.images.new('mask',R,R,alpha=True,float_buffer=True);mm.colorspace_settings.name='Non-Color';mm.pixels.foreach_set(A.ravel());save(mm,f'{OUT}/{NEW[:-4]}_mask.png')
im=target('nrm',True);bake('normal',im);save(im,f'{OUT}/{NEW[:-4]}_n.png')

# ---------- write the fam ----------
import struct
JM=JO.data;nl=len(JM.loops);OV=np.empty(nl,np.int32);JM.attributes['ovi'].data.foreach_get('value',OV)
UVA=np.empty(nl*2,np.float32);JM.uv_layers['atlas'].data.foreach_get('uv',UVA);UVA=UVA.reshape(-1,2)
PART=np.empty(len(JM.polygons),np.int32);JM.attributes['part'].data.foreach_get('value',PART)
BYPART={}
for p in JM.polygons:BYPART.setdefault(int(PART[p.index]),[]).append(p)
outparts=[]
for bi,(bone,subs) in enumerate(parts):
    ss=[]
    for si,s in enumerate(subs):
        if (bi,si) not in PIDX:ss.append(s);continue
        pi=PIDX[(bi,si)];me=JM
        ov=OV;uv=UVA
        P=np.array(s['pos']).reshape(-1,3);Nn=np.array(s['nrm']).reshape(-1,3)
        key={};pos=[];nrm=[];uvs=[];idx=[]
        for p in BYPART.get(pi,[]):
            for li in p.loop_indices:
                k=(int(ov[li]),round(float(uv[li,0]),6),round(float(uv[li,1]),6))
                j=key.get(k)
                if j is None:j=key[k]=len(key);pos.append(P[k[0]]);nrm.append(Nn[k[0]]);uvs.append(k[1:])
                idx.append(j)
        ss.append(dict(tex=NEW,col=s['col'],pos=np.ravel(pos).tolist(),nrm=np.ravel(nrm).tolist(),uv=np.ravel(uvs).tolist(),idx=idx))
        if (bi,si) in KEEP:   # the tyres: original texture and UVs, own sub-mesh
            K=KEEP[(bi,si)];vs,inv=np.unique(K.ravel(),return_inverse=True);U0=np.array(s['uv']).reshape(-1,2)
            ss.append(dict(tex=s['tex'],col=s['col'],pos=P[vs].ravel().tolist(),nrm=Nn[vs].ravel().tolist(),uv=U0[vs].ravel().tolist(),idx=inv.astype(int).tolist()))
    outparts.append((bone,ss))
def w_s(f,x):b=x.encode();f.write(struct.pack('<i',len(b)));f.write(b)
with open(f'{OUT}/{STEM}.fam','wb') as f:
    f.write(b'FAM1');f.write(struct.pack('<i',len(outparts)))
    for bone,ss in outparts:
        w_s(f,bone);f.write(struct.pack('<i',len(ss)))
        for sb in ss:
            w_s(f,sb['tex']);f.write(struct.pack('<4f',*sb['col']));nv=len(sb['pos'])//3;f.write(struct.pack('<i',nv))
            f.write(struct.pack('<%df'%(3*nv),*sb['pos']));f.write(struct.pack('<%df'%(3*nv),*sb['nrm']));f.write(struct.pack('<%df'%(2*nv),*sb['uv']))
            f.write(struct.pack('<i',len(sb['idx'])));f.write(struct.pack('<%di'%len(sb['idx']),*sb['idx']))
# mat.json: one entry per (new texture, colour) with the props of the part's old material, opaque
mj=dict(MJ)
for bi_,si_,t_ in META:
    s=parts[bi_][1][si_];p,_=props(skey(s));k=NEW+'|'+','.join('%.4f'%x for x in s['col'])
    if k not in mj:q=dict(p);q['alpha']='OPAQUE';[q.pop(x,None) for x in ('cutoff','sourceCanopy')];mj[k]=q
json.dump(mj,open(f'{OUT}/{STEM}.mat.json','w'),indent=1)
print('DONE',STEM,'paint subs',len(META),flush=True)
