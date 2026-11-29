"""Fit the turret side-plate UV island: metres (z,y) on the plate -> texel (col,row), from a zoomed orthographic side render that records UVs.
usage: python uvfit.py  -> writes spec.json uv_emblems (per atlas, one affine per turret side; the turret sides have their own UV islands,
unlike the mirrored hull sides). Plate = screen box 1020-1270 x 480-640 of the SC=300 view from yaw -90, 130-380 x 480-640 from yaw +90."""
import subprocess,json,numpy as np,os
H=os.path.dirname(os.path.abspath(__file__));WK=os.environ.get('M1A2T_WORK','/home/sam/tars/work/ba-dev/replicas/codex/work/m1a2t-camo-1129');PY=os.sys.executable;spec=json.load(open(H+'/spec.json'));out={}
for name,tex,lod in (('FA_ROC_M1A2T_ALBEDO','out/US_M1A2SEP2/tex/US_Abrams_4.1_BaseMap_1401.png','lod0'),('FA_ROC_M1A2T_FAR_ALBEDO','out/US_M1A2SEP2/tex/Abrams_near_SP_2__US_Abrams_1_BaseMap_51246.png','lod1')):
  out[name]=[]
  for yaw,x0,sg in (('-90',1020,1),('90',130,-1)):
    env=dict(os.environ,SC='300',OFF='0,2.35,0.3',UVOUT='/tmp/m1a2t_uv_%s.npy'%lod)
    subprocess.run([PY,'-I',H+'/render.py',WK+'/'+tex,'/tmp/m1a2t_fit_%s.png'%lod,lod,yaw,'0'],env=env,check=True,stderr=subprocess.DEVNULL)
    u=np.load(env['UVOUT']);sub=u[480:640,x0:x0+250];ok=~np.isnan(sub[...,0]);col=sub[...,0]*2048;row=(1-sub[...,1])*2048
    Hh,xe,ye=np.histogram2d(col[ok],row[ok],bins=32,range=[[0,2048],[0,2048]]);i,j=np.unravel_index(Hh.argmax(),Hh.shape)
    m=ok&(np.abs(col-(xe[i]+32))<200)&(np.abs(row-(ye[j]+32))<200);yy,xx=np.nonzero(m)
    z=0.3+sg*(xx+x0-700)/300.0;y=(1195-(yy+480))/300.0   # screen x = 700+sg*(z-0.3)*300, screen y = 490-(y-2.35)*300
    A=np.c_[z,y,np.ones(len(z))];cc=np.linalg.lstsq(A,col[m],rcond=None)[0];rr=np.linalg.lstsq(A,row[m],rcond=None)[0]
    print(name,lod,'yaw',yaw,'fit on %d px, resid %.2f %.2f texels'%(m.sum(),np.abs(A@cc-col[m]).mean(),np.abs(A@rr-row[m]).mean()),'z range %.2f-%.2f y %.2f-%.2f'%(z.min(),z.max(),y.min(),y.max()))
    out[name].append([cc.round(3).tolist(),rr.round(3).tolist()])
spec['uv_emblems']=out;json.dump(spec,open(H+'/spec.json','w'),indent=1)
