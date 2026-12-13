"""overlap_check.py MESH ALBEDO_REPORT? : for a side band, map texels of port-facing triangles in a z/y box and list which other triangles (by facing) also use them."""
import sys,numpy as np
sys.path.insert(0,'scripts');from paint import raster_uv
M=np.load(sys.argv[1]);V=M['V'].astype(float);F=M['F'];UV=M['UV'].astype(float);S=2048
z0,z1,y0,y1=map(float,sys.argv[2:6])
a,b,c=V[F[:,0]],V[F[:,1]],V[F[:,2]];FN=np.cross(b-a,c-a);FN/=np.maximum(np.linalg.norm(FN,axis=1),1e-12)[:,None];C=V[F].mean(1)
sel=np.where((FN[:,0]<-0.35)&(C[:,2]>=z0)&(C[:,2]<=z1)&(C[:,1]>=y0)&(C[:,1]<=y1))[0]
m=np.zeros((S,S),bool)
for t,r,cc,*_ in raster_uv(UV,F,sel,S):m[r,cc]=True
others=np.setdiff1d(np.arange(len(F)),sel);hit={}
for t,r,cc,*_ in raster_uv(UV,F,others,S):
    k=int(m[r,cc].sum())
    if k:hit[t]=k
tot=m.sum();print('box texels',tot)
grp={}
for t,k in hit.items():
    n=FN[t];key=('up' if n[1]>0.5 else 'down' if n[1]<-0.5 else 'port' if n[0]<-0.35 else 'stbd' if n[0]>0.35 else 'fore/aft')+(' x<0' if C[t,0]<0 else ' x>0')
    grp[key]=grp.get(key,0)+k
print(grp)
