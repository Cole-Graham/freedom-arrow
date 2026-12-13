"""mirror_grid.py MESH z0 z1 y0 y1 step : share of port-side texels (per z,y cell) that starboard outer triangles also use."""
import sys,numpy as np
sys.path.insert(0,'scripts');from paint import raster_uv
M=np.load(sys.argv[1]);V=M['V'].astype(float);F=M['F'];UV=M['UV'].astype(float);S=2048
z0,z1,y0,y1,st=map(float,sys.argv[2:7])
a,b,c=V[F[:,0]],V[F[:,1]],V[F[:,2]];FN=np.cross(b-a,c-a);FN/=np.maximum(np.linalg.norm(FN,axis=1),1e-12)[:,None];C=V[F].mean(1)
R=np.zeros((S,S),bool)
for t,r,cc,*_ in raster_uv(UV,F,np.where((FN[:,0]>0.35)&(C[:,0]>0.05))[0],S):R[r,cc]=True
nz=int((z1-z0)/st);ny=int((y1-y0)/st);tot=np.zeros((ny,nz));sh=np.zeros((ny,nz))
for t,r,cc,w0,w1,w2 in raster_uv(UV,F,np.where((FN[:,0]<-0.35)&(C[:,0]<-0.05))[0],S):
    P=w0[:,None]*V[F[t,0]]+w1[:,None]*V[F[t,1]]+w2[:,None]*V[F[t,2]]
    i=((P[:,2]-z0)/st).astype(int);j=((P[:,1]-y0)/st).astype(int);k=(i>=0)&(i<nz)&(j>=0)&(j<ny)
    np.add.at(tot,(j[k],i[k]),1);np.add.at(sh,(j[k],i[k]),R[r[k],cc[k]])
print('rows y high->low, cols z from',z1,'to',z0,' (.=0-10% o=10-50% X=>50% space=no surface)')
for j in range(ny-1,-1,-1):
    line=''.join(' ' if tot[j,i]==0 else '.' if sh[j,i]/tot[j,i]<0.1 else 'o' if sh[j,i]/tot[j,i]<0.5 else 'X' for i in range(nz-1,-1,-1))
    print('%5.2f %s'%(y0+j*st,line))
