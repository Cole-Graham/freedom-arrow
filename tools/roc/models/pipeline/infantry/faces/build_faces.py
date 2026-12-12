"""ROC Infantry face variants (Shawn1989, 12 Dec 2026, #roc: "add more variations of faces for ROC infantry models ... use the male faces
in the blender ... randomly arrange these faces to different models"). For each of Shawn's 6 heads (ROC Faces.blend, Head 1-6) and each
LOD of the shipped ROC Infantry body (roc_infantry_{0,1,2}.fas): the old head's triangles are removed and Shawn's head (decimated to the
same triangle count, export_heads.py) is put in its place as a second material with its own face texture. The body atlas is shared, so
the body, vest, helmet and arms stay byte-identical in shape and texture. Fit: scale from the top 12 cm of the skull (width and depth, as the old
head's), centred like it, with the nose tip on the old nose tip. usage: python build_faces.py BODYDIR HEADS FACEGEN OUT"""
import sys,json,numpy as np
from pathlib import Path
sys.path.insert(0,str(Path(__file__).parent));import fas
from PIL import Image
body,heads,facegen,out=map(Path,sys.argv[1:5]);out.mkdir(parents=True,exist_ok=True)
TEX={1:'30_0',2:'20_0',3:'60_0',4:'40_0',5:'50_0',6:'70_0'}   # ROC Faces.blend: Head N -> material -> Face Gen image
FIT=float(__import__('os').environ.get('FIT','1.0'))           # extra uniform scale on the fitted head (helmet clearance)
# Head triangles = Head-rigid triangles whose texture lies in the old head's atlas tile. The tile is measured at LOD0 from the triangles
# whose corners are exactly the rig's SM_twhead vertices. A proximity test alone also took the helmet's chin strap (helmet tile).
rig_b,rig_m=fas.read(body.parent/'rigs_infantry/infantry/lod0.fas')
RP=[];RL=[]
for n,v,ix in rig_m:RP.append(v['p']);RL+=[n=='M_twhead_T_twhead_color']*len(v)
RP=np.concatenate(RP);RL=np.array(RL);k=RP[:,1]>1.4;RP=RP[k];RL=RL[k]
def rigid(v,ix,H):
    r=np.where(v['bi']==H,v['bw'],0).sum(1)>0.99;t=ix.reshape(-1,3);return np.where(r[t].all(1))[0]
_b,_m=fas.read(body/'roc_infantry_0.fas');_v,_ix=_m[0][1],_m[0][2];_t=_ix.reshape(-1,3);_hr=rigid(_v,_ix,_b.index('Head'))
_c=_v['p'][_t[_hr]].reshape(-1,3);_d=((_c[:,None,:]-RP[None])**2).sum(2);_ok=(np.sqrt(_d.min(1))<3e-4)&RL[_d.argmin(1)]
_uv=_v['uv'][_t[_hr[_ok.reshape(-1,3).all(1)]]].reshape(-1,2);RECT=(_uv.min(0)-0.002,_uv.max(0)+0.002)
print('HEAD TILE uv',RECT[0].round(4),RECT[1].round(4))
def head_tris(v,ix,H):
    hr=rigid(v,ix,H);c=v['uv'][ix.reshape(-1,3)[hr]].mean(1);return hr[((c>=RECT[0])&(c<=RECT[1])).all(1)]
def slice_(P,top=0.12):
    s=P[P[:,1]>P[:,1].max()-top];return s[:,0].min(),s[:,0].max(),s[:,2].min(),s[:,2].max(),P[:,1].max()
def B2F(a):return np.stack([-a[:,0],a[:,2],-a[:,1]],1)   # Blender (Z up, face -Y) -> FAS (Y up, face +Z), as rig_roc.py xyz()
report={}
bones,mats=fas.read(body/'roc_infantry_0.fas');H=bones.index('Head');name,v,ix=mats[0]
old=v['p'][np.unique(ix.reshape(-1,3)[head_tris(v,ix,H)])];ox0,ox1,oz0,oz1,oy=slice_(old)
_t0=_ix.reshape(-1,3)[np.setdiff1d(_hr,head_tris(_v,_ix,_b.index('Head')))];_sp=_v['p'][np.unique(_t0)]
STRAP=_sp[(_sp[:,1]<old[old[:,2].argmax()][1])&(_sp[:,1]>old[:,1].min())];print('strap vertices',len(STRAP))
for N in range(1,7):
    h0=B2F(np.load(heads/f'head{N}_L0.npz')['p']);hx0,hx1,hz0,hz1,hy=slice_(h0*((ox1-ox0)/(np.ptp(h0[:,0]))))  # pre-scale so the 12 cm slice is comparable
    pre=(ox1-ox0)/np.ptp(h0[:,0]);s=pre*((ox1-ox0)/(hx1-hx0)+(oz1-oz0)/(hz1-hz0))/2*FIT
    # Shawn's jaws are fuller than the old head's, so the chin strap (helmet tile, Head-rigid, below the eyes) cut into some chins. Scale
    # down from FIT in 1 % steps until at most 2 % of the strap's vertices are more than 2 mm inside the face (floor 85 %) (side of the nearest face vertex's normal).
    zz=np.load(heads/f'head{N}_L0.npz');hn0=B2F(zz['n']);hn0/=np.linalg.norm(hn0,axis=1,keepdims=True)+1e-9
    for fit in np.arange(1.0,0.845,-0.01)*s:
        hs=h0*fit;a,b,c,d,top=slice_(hs);on=old[old[:,2].argmax()];hn=hs[hs[:,2].argmax()];off=np.array([(ox0+ox1)/2-(a+b)/2,on[1]-hn[1],on[2]-hn[2]])
        q=hs+off;dd=((STRAP[:,None,:]-q[None])**2).sum(2).argmin(1);inside=(((STRAP-q[dd])*hn0[dd]).sum(1)<-0.002).mean()
        if inside<=0.02:break
    s=fit;hs=h0*s;a,b,c,d,top=slice_(hs)
    # nose tip (most forward point) at the old nose's height and depth, so eyes and mouth sit where the old face's did under the helmet rim
    on=old[old[:,2].argmax()];hn=hs[hs[:,2].argmax()];off=np.array([(ox0+ox1)/2-(a+b)/2,on[1]-hn[1],on[2]-hn[2]])
    # Shawn1989 12 Dec 13:14 ("Make sure the neck is not exposed"): the fitted heads are smaller than the old one, so their neck ended
    # ~7 cm above the old neck and left a gap into the collar. Below the chin, stretch the neck down to 1 cm under the old neck bottom and
    # widen it towards the old neck's bottom ring (never narrower).
    q0=hs+off;front=q0[:,2]>q0[:,2].min()+0.6*np.ptp(q0[:,2]);YC=float(q0[front,1].min());YN=float(q0[:,1].min());YO=float(old[:,1].min()-0.01)
    def ring(Q,y0):r=Q[(Q[:,1]<y0+0.03)];return np.array([(r[:,0].max()+r[:,0].min())/2,(r[:,2].max()+r[:,2].min())/2]),np.array([np.ptp(r[:,0]),np.ptp(r[:,2])])
    oc,osz=ring(old,old[:,1].min());nc,nsz=ring(q0,YN);gro=np.maximum(1,osz/nsz)
    def neck(Q):
        Q=Q.copy();m=Q[:,1]<YC;t=np.clip((YC-Q[m,1])/(YC-YN),0,1)[:,None]
        Q[m,1]=YC-(YC-Q[m,1])*(YC-YO)/(YC-YN)
        xz=Q[m][:,[0,2]];xz=nc+(xz-nc)*(1+(gro-1)*t)+(oc-nc)*t;Q[np.where(m)[0][:,None],[0,2]]=xz;return Q
    rep={'scale':float(s),'strap_inside':round(float(inside),3),'offset':off.round(4).tolist(),'neck':{'chin_y':round(YC,3),'neck_bottom_y':[round(YN,3),round(YO,3)],'grow':gro.round(2).tolist()},'crown_vs_old_mm':round(float((hs[:,1].max()+off[1]-oy)*1000),1)}
    for L in range(3):
        bones,mats=fas.read(body/f'roc_infantry_{L}.fas');name,v,ix=mats[0];t=ix.reshape(-1,3)
        drop=head_tris(v,ix,H);keep=np.ones(len(t),bool);keep[drop]=False;t=t[keep]
        used=np.unique(t);remap=-np.ones(len(v),int);remap[used]=np.arange(len(used));bv=v[used];bt=remap[t]
        z=np.load(heads/f'head{N}_L{L}.npz');P=neck(B2F(z['p'])*s+off);Nn=B2F(z['n']);Nn/=np.linalg.norm(Nn,axis=1,keepdims=True)+1e-9
        key=np.round(np.c_[z['vi'],z['uv']*4096]).astype(np.int64);u,first,inv=np.unique(key,axis=0,return_index=True,return_inverse=True)
        hv=np.zeros(len(u),fas.VT);hv['p']=P[first];hv['uv']=z['uv'][first]
        nn=np.zeros((len(u),3));np.add.at(nn,inv.ravel(),Nn);hv['n']=nn/(np.linalg.norm(nn,axis=1,keepdims=True)+1e-9)
        hv['bi'][:,0]=H;hv['bw'][:,0]=1
        ht=inv.reshape(-1,3)[:,[0,2,1]]   # same winding flip as rig_roc.py (j, j+2, j+1)
        tex=f'roc_face{N}.png'
        fas.write(out/f'roc_infantry_f{N}_{L}.fas',bones,[[name,bv,bt.ravel()],[tex,hv,ht.ravel()]])
        rep[f'L{L}']={'removed_head_tris':int(len(drop)),'new_head_tris':int(len(ht)),'body_tris':int(len(bt)),'total':int(len(bt)+len(ht)),'old_total':int(len(ix)//3)}
    hp=Path(__file__).parent.parent/'hair'/f'face{N}_hair.png'   # hair.py output (Shawn 12 Dec: short hair on the back of the head)
    im=Image.open(hp if hp.exists() else facegen/f'{TEX[N]}.jpg').convert('RGB')
    im.resize((512,512),Image.LANCZOS).save(out/f'roc_face{N}.png');im.resize((256,256),Image.LANCZOS).save(out/f'roc_face{N}_b.png')
    report[f'face{N}']=rep;print(N,json.dumps(rep))
(out/'faces-report.json').write_text(json.dumps(report,indent=1)+'\n')
