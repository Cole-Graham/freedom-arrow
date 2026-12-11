"""Yongwu v8 + v2 model (Tim Gery 11 Dec 05:17, 07:4x): turret +10% but gun barrel and RWS keep their size (sight optional: v2 keeps it in the turret).
turret ring base; the barrel moves with its exit point at the mantlet (exposed length unchanged); the RWS moves with its base."""
import bpy,os
from mathutils import Vector,Matrix
TS=1.1;P=Vector((0.0,-0.82,1.63));M=Matrix.Translation(P)@Matrix.Scale(TS,4)@Matrix.Translation(-P)
ob=bpy.data.objects;tur=ob['CM105_D2_Turret_b'];bar=ob['CM105_D2_Barrel_b'];rws=ob['CM105_D2_RWS_b']
bv=bar.data.vertices;ax=Vector((sum(v.co.x for v in bv)/len(bv),0,sum(v.co.z for v in bv)/len(bv)))
near=[v.co.y for v in tur.data.vertices if abs(v.co.x-ax.x)<0.25 and abs(v.co.z-ax.z)<0.25]
exitp=Vector((ax.x,min(near),ax.z))
rv=rws.data.vertices;rz=min(v.co.z for v in rv);base=[v.co for v in rv if v.co.z<rz+0.05];rb=sum(base,Vector())/len(base)
for o in[tur]+([ob['CM105_D2_Sight_b']] if 'CM105_D2_Sight_b' in ob else []):o.data.transform(M)
bar.data.transform(Matrix.Translation(M@exitp-exitp));rws.data.transform(Matrix.Translation(M@rb-rb))
print('barrel exit',[round(c,3) for c in exitp],'moved',[round(c,3) for c in M@exitp-exitp],'| RWS base',[round(c,3) for c in rb],'moved',[round(c,3) for c in M@rb-rb])
# checks: barrel length, RWS size unchanged; RWS sits on roof; sight vs RWS clearance
f=lambda o,i:max(v.co[i] for v in o.data.vertices)-min(v.co[i] for v in o.data.vertices)
print('barrel len %.3f RWS w %.3f h %.3f'%(f(bar,1),f(rws,0),f(rws,2)))
from mathutils.bvhtree import BVHTree
import bmesh;bm=bmesh.new();bm.from_mesh(tur.data);t=BVHTree.FromBMesh(bm);rb2=M@rb
l=t.ray_cast(rb2+Vector((0,0,1)),Vector((0,0,-1)),3)[0];print('RWS base z %.3f roof z %.3f'%(rb2.z,l.z if l else -1))
sig=ob.get('CM105_D2_Sight_b')
if sig:
    sv=sig.data.vertices;zt=max(v.co.z for v in sv);rad=max((v.co.xy-rb2.xy).length for v in rws.data.vertices if v.co.z<zt+0.01)
    print('RWS swept %.3f sight nearest %.3f'%(rad,min((v.co.xy-rb2.xy).length for v in sv)))
bpy.ops.wm.save_as_mainfile(filepath=os.environ['OUT'])
