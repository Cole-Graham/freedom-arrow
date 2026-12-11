"""Yongwu + Yongwu v2 (Tim Gery 11 Dec 09:3x #roc): turret (and roof sight) 5 % smaller about the turret ring base, gun barrel and RWS
keep their size (barrel moves with its exit point at the mantlet, RWS with its base); then turret, sight, barrel and RWS move 0.2 m rearward (+Y)."""
import bpy,os
from mathutils import Vector,Matrix
TS=float(os.environ.get('TS','0.95'));DY=float(os.environ.get('DY','0.2'))
P=Vector((0.0,-0.82,1.63));M=Matrix.Translation(P)@Matrix.Scale(TS,4)@Matrix.Translation(-P);T=Matrix.Translation(Vector((0,DY,0)))
ob=bpy.data.objects;tur=ob['CM105_D2_Turret_b'];bar=ob['CM105_D2_Barrel_b'];rws=ob['CM105_D2_RWS_b'];sig=ob.get('CM105_D2_Sight_b')
f=lambda o,i:max(v.co[i] for v in o.data.vertices)-min(v.co[i] for v in o.data.vertices)
before={o.name:(f(o,0),f(o,1),f(o,2)) for o in(tur,bar,rws)}
bv=bar.data.vertices;ax=Vector((sum(v.co.x for v in bv)/len(bv),0,sum(v.co.z for v in bv)/len(bv)))
near=[v.co.y for v in tur.data.vertices if abs(v.co.x-ax.x)<0.25 and abs(v.co.z-ax.z)<0.25];exitp=Vector((ax.x,min(near),ax.z))
rv=rws.data.vertices;rz=min(v.co.z for v in rv);base=[v.co for v in rv if v.co.z<rz+0.05];rb=sum(base,Vector())/len(base)
for o in[tur]+([sig] if sig else []):o.data.transform(T@M)
bar.data.transform(T@Matrix.Translation(M@exitp-exitp));rws.data.transform(T@Matrix.Translation(M@rb-rb))
for o in(tur,bar,rws):print('SIZE',o.name,'before',[round(x,3) for x in before[o.name]],'after',[round(f(o,i),3) for i in range(3)])
from mathutils.bvhtree import BVHTree
import bmesh;bm=bmesh.new();bm.from_mesh(tur.data);t=BVHTree.FromBMesh(bm);rb2=T@M@rb
l=t.ray_cast(rb2+Vector((0,0,1)),Vector((0,0,-1)),3)[0];print('RWS base z %.3f roof z %.3f'%(rb2.z,l.z if l else -1))
# barrel still meets the mantlet: nearest turret vertex to the new exit point
e2=T@M@exitp;print('barrel exit gap %.3f'%min((v.co-e2).length for v in tur.data.vertices if abs(v.co.x-e2.x)<0.25 and abs(v.co.z-e2.z)<0.25))
print('turret base y min/max',round(min(v.co.y for v in tur.data.vertices),3),round(max(v.co.y for v in tur.data.vertices),3))
bpy.ops.wm.save_as_mainfile(filepath=os.environ['OUT'])
