import bpy,sys,numpy as np
out=sys.argv[sys.argv.index('--')+1];d={}
for o in bpy.data.objects:
    if o.type!='MESH' or o.name not in ('CM105_D2_Hull','CM105_D2_Barrel'):continue
    me=o.data;me.calc_loop_triangles();uv=me.uv_layers.active.data
    names=[s.material.name for s in o.material_slots]
    T=me.loop_triangles
    d[o.name+'_uv']=np.array([[uv[l].uv[:] for l in t.loops] for t in T],np.float32)
    d[o.name+'_mat']=np.array([names[t.material_index] for t in T])
np.savez(out,**d)
