"""mirror_profile.py MESH S y0 y1 z0 z1 : per 0.1 m z bin, share of port-side (-x) boom texels that starboard triangles also use."""
import sys,numpy as np
sys.path.insert(0,'scripts');from paint import raster_uv
M=np.load(sys.argv[1]);V=M['V'].astype(float);F=M['F'];UV=M['UV'].astype(float);S=int(sys.argv[2]);y0,y1,z0,z1=map(float,sys.argv[3:7])
a,b,c=V[F[:,0]],V[F[:,1]],V[F[:,2]];FN=np.cross(b-a,c-a);FN/=np.maximum(np.linalg.norm(FN,axis=1),1e-12)[:,None];C=V[F].mean(1)
cov={}
for side,sg in (('L',-1),('R',1)):
    m=np.zeros((S,S),np.int32)-1000
    sel=np.where((FN[:,0]*sg>0.35)&(C[:,1]>=y0)&(C[:,1]<=y1)&(C[:,2]>=z0-1)&(C[:,2]<=z1+1))[0] if side=='L' else np.where((FN[:,0]*sg>0.35)&(C[:,0]>0.05))[0]
    for t,r,cc,*_ in raster_uv(UV,F,sel,S):m[r,cc]=t
    cov[side]=m
Ltex=cov['L'];shared=(Ltex>=0)&(cov['R']>=0)
zs=np.arange(z0,z1,0.1);out=[]
for z in zs:
    tri=Ltex[Ltex>=0];zc=C[tri,2];sel=(zc>=z)&(zc<z+0.1)
    n=sel.sum();k=shared[Ltex>=0][sel].sum();out.append('%.1f:%s'%(z,'--' if n==0 else '%d%%'%(100*k/n)))
print(' '.join(out))
