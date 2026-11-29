"""Preview: numpy z-buffer render of the LOD0 (or LOD1) meshes with a given albedo. usage: python render.py ALBEDO.png OUT.png [lod1] [yaw pitch]"""
import sys,numpy as np
from PIL import Image
import os
D=os.environ.get('M1A2T_WORK','/home/sam/tars/work/ba-dev/replicas/codex/work/m1a2t-camo-1129')+'/out/US_M1A2SEP2/'
alb,out=sys.argv[1],sys.argv[2];lod1=len(sys.argv)>3 and sys.argv[3]=='lod1'
yaw,pitch=(float(sys.argv[4]),float(sys.argv[5])) if len(sys.argv)>5 else (35.0,28.0)
paint=np.asarray(Image.open(alb).convert('RGB')).astype(float)
track=np.asarray(Image.open(D+'tex/US_Track_LP_TrackUS_BaseMap_28063.png').convert('RGB')).astype(float)
M=[('02_Chassis_62586','f0',paint),('02_turret_12605','f0',paint),('02_BaseArmor_77842','f0',paint),('02_RU_TanktrakL_5819','f0',track),('02_RU_TanktrakR_68459','f0',track)] if lod1 else \
  [('Chassis_88763','f0',paint),('turret_1275','f0',paint),('BaseArmor_6939','f1',paint),('RU_TanktrakL_28891','f0',track),('RU_TanktrakR_69307','f0',track)]
W,Hh=1400,900;uvb=np.full((900,1400,2),np.nan);img=np.full((Hh,W,3),(26,28,32),float);zb=np.full((Hh,W),np.inf)
a,b=np.radians(yaw),np.radians(pitch)
Ry=np.array([[np.cos(a),0,np.sin(a)],[0,1,0],[-np.sin(a),0,np.cos(a)]]);Rx=np.array([[1,0,0],[0,np.cos(b),-np.sin(b)],[0,np.sin(b),np.cos(b)]])
R=Rx@Ry;L=np.array([0.5,0.8,-0.4]);L/=np.linalg.norm(L)
import os
sc=float(os.environ.get('SC',78));cx,cy=W/2,Hh/2+40
OFF=[float(x) for x in os.environ.get('OFF','0,1.8,1.0').split(',')]
for m,sub,tex in M:
    z=np.load(D+'mesh/'+m+'.npz');v=z['v']-OFF;uv=z['uv'];F=z[sub];th,tw=tex.shape[:2]
    p=v@R.T;sx=cx-p[:,0]*sc;sy=cy-p[:,1]*sc;sz=p[:,2]
    for t in F:
        X0,Y0=sx[t],sy[t];x0,x1=int(max(np.floor(X0.min()),0)),int(min(np.ceil(X0.max()),W-1));y0,y1=int(max(np.floor(Y0.min()),0)),int(min(np.ceil(Y0.max()),Hh-1))
        if x1<x0 or y1<y0:continue
        e1=v[t[1]]-v[t[0]];e2=v[t[2]]-v[t[0]];n=np.cross(e1,e2);nl=np.linalg.norm(n)
        if nl<1e-12:continue
        n=n/nl;sh=0.35+0.65*abs(n@L)
        X,Y=np.meshgrid(np.arange(x0,x1+1)+0.5,np.arange(y0,y1+1)+0.5)
        (ax,ay),(bx,by),(qx,qy)=zip(X0,Y0);d=(by-qy)*(ax-qx)+(qx-bx)*(ay-qy)
        if abs(d)<1e-9:continue
        l1=((by-qy)*(X-qx)+(qx-bx)*(Y-qy))/d;l2=((qy-ay)*(X-qx)+(ax-qx)*(Y-qy))/d;l3=1-l1-l2;ins=(l1>=0)&(l2>=0)&(l3>=0)
        if not ins.any():continue
        Z=l1*sz[t[0]]+l2*sz[t[1]]+l3*sz[t[2]];yy,xx=np.nonzero(ins);yy=yy+y0;xx=xx+x0;Zi=Z[ins];upd=Zi<zb[yy,xx]
        if not upd.any():continue
        U=l1[ins]*uv[t[0],0]+l2[ins]*uv[t[1],0]+l3[ins]*uv[t[2],0];V=l1[ins]*uv[t[0],1]+l2[ins]*uv[t[1],1]+l3[ins]*uv[t[2],1]
        tx=(np.mod(U,1)*tw).astype(int)%tw;ty=((1-np.mod(V,1))*th).astype(int)%th
        yy,xx=yy[upd],xx[upd];zb[yy,xx]=Zi[upd];img[yy,xx]=tex[ty[upd],tx[upd]]*sh*1.9
        if tex is paint:uvb[yy,xx,0]=np.mod(U[upd],1);uvb[yy,xx,1]=np.mod(V[upd],1)
        else:uvb[yy,xx]=np.nan
Image.fromarray(np.clip(img,0,255).astype(np.uint8)).save(out)
if os.environ.get('UVOUT'):np.save(os.environ['UVOUT'],uvb.astype(np.float32))
