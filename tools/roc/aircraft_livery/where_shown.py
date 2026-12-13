"""where_shown.py SPEC : paint each decal alone, then list every triangle (LOD0) that shows its texels, grouped by place. Finds UV sharing of any kind."""
import sys,json,copy,numpy as np,subprocess,os
sys.path.insert(0,'scripts');from paint import raster_uv
from PIL import Image
sp=json.load(open(sys.argv[1]));M=np.load(sp['mesh']);V=M['V'].astype(float);F=M['F'];UV=M['UV'].astype(float);S=2048
C=V[F].mean(1);a,b,c=V[F[:,0]],V[F[:,1]],V[F[:,2]];FN=np.cross(b-a,c-a);FN/=np.maximum(np.linalg.norm(FN,axis=1),1e-12)[:,None]
base=copy.deepcopy(sp);base['decals']=[];base['out']='out/tmp_ws_base.png';json.dump(base,open('specs/tmp_ws.json','w'),ensure_ascii=False)
subprocess.run(['scripts/py','scripts/paint.py','specs/tmp_ws.json'],stdout=subprocess.DEVNULL,check=True)
B=np.asarray(Image.open('out/tmp_ws_base.png')).astype(int)
tri=[(t,r,cc) for t,r,cc,*_ in raster_uv(UV,F,range(len(F)),S)]
names=sys.argv[2:] or [d['name'] for d in sp['decals']]
for d in sp['decals']:
    if d['name'] not in names:continue
    one=copy.deepcopy(base);one['decals']=[d];one['out']='out/tmp_ws_one.png';json.dump(one,open('specs/tmp_ws.json','w'),ensure_ascii=False)
    subprocess.run(['scripts/py','scripts/paint.py','specs/tmp_ws.json'],stdout=subprocess.DEVNULL,check=True)
    m=np.abs(np.asarray(Image.open('out/tmp_ws_one.png')).astype(int)-B)[...,:3].sum(2)>40
    hits={}
    for t,r,cc in tri:
        k=int(m[r,cc].sum())
        if k>3:hits[t]=k
    grp={}
    for t,k in hits.items():
        key=(round(C[t,0]*2)/2,round(C[t,1]*2)/2,round(C[t,2]*2)/2,'up' if FN[t,1]>0.5 else 'down' if FN[t,1]<-0.5 else 'port' if FN[t,0]<0 else 'stbd')
        grp[key]=grp.get(key,0)+k
    print(d['name'],'|',sorted(grp.items(),key=lambda x:-x[1])[:8])
