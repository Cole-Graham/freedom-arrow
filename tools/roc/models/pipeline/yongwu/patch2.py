"""Yongwu v5 (Tim Gery 11 Dec 04:5x 'filler in the gap at the front of the turret more complete'): replaces patch.py's thin sheet.
Closed armour block in the old sight notch: bilinear top surface from the rim corners (right side = the neighbour plate's plane
z=0.024x+0.487y+3.405), walls down into the recess, 4 bolts copied from the neighbour plate, plain plate-green UV. Sight housing green."""
import bpy,bmesh,os,math
from mathutils import Vector,Matrix
from mathutils.bvhtree import BVHTree
o=bpy.data.objects['CM105_D2_Turret_b'];me=o.data
bm=bmesh.new();bm.from_mesh(me);bm.faces.ensure_lookup_table();bm.verts.ensure_lookup_table();uvl=bm.loops.layers.uv.active
bv=BVHTree.FromBMesh(bm)
def uvat(x,y):
    l,n,i,d=bv.ray_cast(Vector((x,y,5)),Vector((0,0,-1)),10);f=bm.faces[i]
    return sum((lp[uvl].uv for lp in f.loops),Vector((0,0)))/len(f.loops),f.material_index
puv,pmi=uvat(-0.42,-1.62);suv,smi=uvat(-0.6,-0.4)
plane=lambda x,y:0.024*x+0.487*y+3.405
X0,X1,Y0,Y1=-1.03,-0.515,-1.805,-1.342;ZB=2.25;LIFT=0.003
C={(0,0):2.430,(1,0):plane(X1,Y0),(0,1):2.615,(1,1):plane(X1,Y1)}
def ztop(x,y):
    u=(x-X0)/(X1-X0);v=(y-Y0)/(Y1-Y0)
    return (1-u)*(1-v)*C[0,0]+u*(1-v)*C[1,0]+(1-u)*v*C[0,1]+u*v*C[1,1]+LIFT
N=6;top={};bot={}
for i in range(N+1):
    for j in range(N+1):
        x=X0+(X1-X0)*i/N;y=Y0+(Y1-Y0)*j/N
        top[i,j]=bm.verts.new(Vector((x,y,ztop(x,y))))
new=[]
for i in range(N):
    for j in range(N):new.append(bm.faces.new([top[i,j],top[i+1,j],top[i+1,j+1],top[i,j+1]]))
ring=[(i,0) for i in range(N+1)]+[(N,j) for j in range(1,N+1)]+[(i,N) for i in range(N-1,-1,-1)]+[(0,j) for j in range(N-1,0,-1)]
for k in ring:bot[k]=bm.verts.new(Vector((top[k].co.x,top[k].co.y,ZB)))
for a,b in zip(ring,ring[1:]+ring[:1]):new.append(bm.faces.new([top[b],top[a],bot[a],bot[b]]))
for f in new:
    f.material_index=pmi;f.smooth=False
    for lp in f.loops:lp[uvl].uv=puv
bmesh.ops.recalc_face_normals(bm,faces=new)
# bolts: copy the bolt cluster centred at (-0.385,-1.419) on the neighbour plate
src=Vector((-0.385,-1.419));zsrc=plane(src.x,src.y)
bm.faces.ensure_lookup_table()
seen=set();tmpl=[]
for f in list(bm.faces):
    if f.index in seen or f in new:continue
    st=[f];comp=[];seen.add(f.index)
    while st:
        q=st.pop();comp.append(q)
        for e in q.edges:
            for g in e.link_faces:
                if g.index not in seen:seen.add(g.index);st.append(g)
    vs={v for g in comp for v in g.verts}
    c=sum((v.co for v in vs),Vector())/len(vs)
    if len(vs)<200 and (c.xy-src).length<0.03 and abs(c.z-zsrc)<0.04 and max((v.co.xy-src).length for v in vs)<0.035:tmpl+=comp
print('bolt template faces',len(tmpl))
spots=[(-0.88,-1.40),(-0.64,-1.40),(-0.88,-1.75),(-0.64,-1.75)]
for x,y in spots:
    d=bmesh.ops.duplicate(bm,geom=list({v for f in tmpl for v in f.verts}|{e for f in tmpl for e in f.edges}|set(tmpl)))
    vs=[g for g in d['geom'] if isinstance(g,bmesh.types.BMVert)]
    bmesh.ops.translate(bm,verts=vs,vec=Vector((x-src.x,y-src.y,ztop(x,y)-LIFT-zsrc)))
bm.to_mesh(me)
s=bpy.data.objects['CM105_D2_Sight_b'].data;sb=bmesh.new();sb.from_mesh(s);su=sb.loops.layers.uv.active
for f in sb.faces:
    if f.material_index==0:
        f.material_index=smi
        for lp in f.loops:lp[su].uv=suv
sb.to_mesh(s)
# RWS traverse clearance against the sight
r=bpy.data.objects['CM105_D2_RWS_b'].data.vertices;sv=s.vertices
zt=max(v.co.z for v in sv);rz=min(w.co.z for w in r);base=[v.co for v in r if v.co.z<rz+0.05];ax=sum(base,Vector())/len(base)
rad=max((v.co.xy-ax.xy).length for v in r if v.co.z<zt+0.01);near=min((v.co.xy-ax.xy).length for v in sv)
print('RWS axis',[round(q,3) for q in ax],'RWS swept radius below sight top %.3f'%rad,'sight nearest %.3f'%near,'sight x %.3f..%.3f'%(min(v.co.x for v in sv),max(v.co.x for v in sv)),'RWS min x %.3f'%min(v.co.x for v in r))
bpy.ops.wm.save_as_mainfile(filepath=os.environ['OUT'])
