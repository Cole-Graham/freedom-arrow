import bpy,bmesh,math,sys,os
from mathutils import Vector,Matrix
from mathutils.bvhtree import BVHTree
sc=bpy.context.scene;o=bpy.data.objects['CM105_D2_Turret_b']
SX=float(os.environ.get('SX','-0.30'));SY=float(os.environ.get('SY','-0.73'))
bm=bmesh.new();bm.from_mesh(o.data);bm.faces.ensure_lookup_table()
lo=Vector((-1.02,-1.80,2.33));hi=Vector((-0.53,-1.40,2.68))
seen=set();pick=[]
for f in bm.faces:
    if f.index in seen:continue
    st=[f];comp=[];seen.add(f.index)
    while st:
        x=st.pop();comp.append(x)
        for e in x.edges:
            for g in e.link_faces:
                if g.index not in seen:seen.add(g.index);st.append(g)
    vs={v for g in comp for v in g.verts}
    if all(all(lo[i]<=v.co[i]<=hi[i] for i in range(3)) for v in vs):pick.append(comp)
fs={f for c in pick for f in c}
# split into a new object: copy, then delete complement / picked
me2=o.data.copy();sight=bpy.data.objects.new('CM105_D2_Sight_b',me2);sc.collection.objects.link(sight)
bm2=bmesh.new();bm2.from_mesh(me2);bm2.faces.ensure_lookup_table()
idx={f.index for f in fs}
bmesh.ops.delete(bm2,geom=[f for f in bm2.faces if f.index not in idx],context='FACES');bm2.to_mesh(me2)
bmesh.ops.delete(bm,geom=list(fs),context='FACES')
# keep bvh of turret roof before writing
bv=BVHTree.FromBMesh(bm);bm.to_mesh(o.data)
vs=me2.vertices;mn=Vector([min(v.co[i] for v in vs) for i in range(3)]);mx=Vector([max(v.co[i] for v in vs) for i in range(3)])
c=(mn+mx)/2
hz=[]
for dx in(-0.2,0,0.2):
    for dy in(-0.12,0,0.12):
        l=bv.ray_cast(Vector((SX+dx,SY+dy,6)),Vector((0,0,-1)),10)[0]
        if l:hz.append(l.z)
roof=min(hz)+0.005;print('roof z samples',[round(z,3) for z in hz])
me2.transform(Matrix.Translation(Vector((SX-c.x,SY-c.y,roof-0.015-mn.z))))
print('sight moved to centre',SX,SY,'bottom z %.3f'%(roof-0.015),'size',[round(x,3) for x in mx-mn])
bpy.ops.wm.save_as_mainfile(filepath=os.environ['OUT'])
