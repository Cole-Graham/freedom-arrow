"""Shawn's 'ROC Faces.blend' heads -> head{N}_L{0,1,2}.npz (triangles, per-corner position/normal/uv), decimated to the triangle
count of the ROC Infantry head they replace at each LOD. usage: blender -b 'ROC Faces.blend' -P export_heads.py -- OUT T0 T1 T2"""
import bpy,sys,numpy as np
out,*T=sys.argv[sys.argv.index('--')+1:];T=[int(x) for x in T]
for i in range(1,7):
    src=bpy.data.objects[f'Head {i}']
    for L,t in enumerate(T):
        o=src.copy();o.data=src.data.copy();bpy.context.collection.objects.link(o)
        o.data.transform(o.matrix_world);o.matrix_world.identity()
        bpy.ops.object.select_all(action='DESELECT');o.select_set(True);bpy.context.view_layer.objects.active=o
        m=o.modifiers.new('tri','TRIANGULATE');bpy.ops.object.modifier_apply(modifier=m.name)
        n0=len(o.data.polygons)
        if t<n0:m=o.modifiers.new('cut','DECIMATE');m.ratio=t/n0;m.use_collapse_triangulate=True;bpy.ops.object.modifier_apply(modifier=m.name)
        m=o.modifiers.new('tri','TRIANGULATE');bpy.ops.object.modifier_apply(modifier=m.name)
        me=o.data;me.shade_smooth() if hasattr(me,'shade_smooth') else None
        me.calc_loop_triangles();uv=me.uv_layers.active.data
        P=[];N=[];U=[];V=[]
        for tr in me.loop_triangles:
            for li in tr.loops:
                lp=me.loops[li];P.append(me.vertices[lp.vertex_index].co[:]);N.append(lp.normal[:]);U.append(uv[li].uv[:]);V.append(lp.vertex_index)
        np.savez(f'{out}/head{i}_L{L}.npz',p=np.array(P,'f4'),n=np.array(N,'f4'),uv=np.array(U,'f4'),vi=np.array(V,'i4'))
        print('HEAD',i,'L',L,n0,'->',len(me.loop_triangles))
        bpy.data.objects.remove(o,do_unlink=True)
