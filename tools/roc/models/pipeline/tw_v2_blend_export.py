import bpy,sys,os
a=sys.argv[sys.argv.index('--')+1:];out,root,target=a[0],a[1],int(a[2])
try:bpy.ops.file.find_missing_files(directory=root)
except Exception as e:print('fmf',e)
# keep the seller's render set: objects hidden from render (ground plane, backdrop) are left out
for o in [o for o in bpy.data.objects if o.hide_render]:bpy.data.objects.remove(o,do_unlink=True)
for o in bpy.data.objects:o.hide_viewport=False;o.hide_set(False)
for o in bpy.data.objects:
    for m in o.modifiers:
        if m.type=='SUBSURF' and not os.environ.get('KEEPSUB'):m.levels=0;m.render_levels=0
        if m.type=='NODES' and os.environ.get('NO_NODES'):m.show_viewport=False;m.show_render=False
ms=[o for o in bpy.data.objects if o.type=='MESH' and o.visible_get()]
dg=bpy.context.evaluated_depsgraph_get()
# apply all modifiers into real meshes
for o in ms:
    e=o.evaluated_get(dg);me=bpy.data.meshes.new_from_object(e,preserve_all_data_layers=True,depsgraph=dg)
    o.modifiers.clear();o.data=me
if os.environ.get('PLANAR'):   # flat panels first: dissolve coplanar faces (keeps box shapes), then collapse what is left
    for o in ms:
        d=o.modifiers.new('pl','DECIMATE');d.decimate_type='DISSOLVE';d.angle_limit=0.0175
    dg=bpy.context.evaluated_depsgraph_get()
    for o in ms:
        e=o.evaluated_get(dg);me=bpy.data.meshes.new_from_object(e,depsgraph=dg);o.modifiers.clear();o.data=me
    for o in ms:
        bpy.context.view_layer.objects.active=o
tot=sum(sum(len(p.vertices)-2 for p in o.data.polygons) for o in ms);r=min(1.0,target/max(tot,1));print('TRIS before',tot,'ratio',round(r,3))
if os.environ.get('CAP'):   # 5 Dec (Osama "keep it really high poly"): full seller detail; only the absurdly dense parts (tyre tread 0.4-3M, chrome hubs 2.4M) are cut, each to CAP
    C=int(os.environ['CAP']);CO=int(os.environ.get('CAPOVER','250000'));r=1.0
    for o in ms:
        n=sum(len(p.vertices)-2 for p in o.data.polygons)
        if n>CO:d=o.modifiers.new('dec','DECIMATE');d.ratio=C/n;d.use_collapse_triangulate=True;print('CAP',o.name,n,'->',C)
    dg=bpy.context.evaluated_depsgraph_get()
    for o in ms:
        if o.modifiers:
            e=o.evaluated_get(dg);me=bpy.data.meshes.new_from_object(e,depsgraph=dg);o.modifiers.clear();o.data=me
if r<1.0:
    for o in ms:
        n=sum(len(p.vertices)-2 for p in o.data.polygons)
        if n<200:continue   # keep small parts whole
        rr=r
        if os.environ.get('HEAVY'):   # dense sculpt-like meshes (HF II tarps, 2-3M tris each) take the cut; the rest stays near full detail
            H=int(os.environ['HEAVY']);heavy=[sum(len(p.vertices)-2 for p in x.data.polygons) for x in ms];hv=sum(h for h in heavy if h>H);rest=tot-hv
            rr=40000/n if n>H else min(1.0,max(0.2,(target-40000*sum(1 for h in heavy if h>H))/max(rest,1)))
        d=o.modifiers.new('dec','DECIMATE');d.ratio=rr;d.use_collapse_triangulate=True
    dg=bpy.context.evaluated_depsgraph_get()
    for o in ms:
        if o.modifiers:
            e=o.evaluated_get(dg);me=bpy.data.meshes.new_from_object(e,depsgraph=dg);o.modifiers.clear();o.data=me
print('TRIS after',sum(sum(len(p.vertices)-2 for p in o.data.polygons) for o in ms))
bpy.ops.export_scene.gltf(filepath=out,export_format='GLB',export_apply=True,export_image_format='AUTO')
print('EXPORTED',out)
