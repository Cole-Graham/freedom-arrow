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
    # Shawn1989 12 Dec 13:21/13:26 (#roc): "compare with the head scale on vanilla ROC infantry models, these new heads can be scaled, stretched
    # and rotate to fit the helmets"; "make sure these [chin cups] cover the chin, and the neck could be stretched rather than adding a black
    # ring or leaving a gap". v3 fit: per-axis scale to the old head's proportions at nose height - ear-to-ear width, nose-to-chin height,
    # nose-to-back depth - then chin on the old chin (inside the chin cup) and nose tip on the old nose tip in depth.
    h0=B2F(np.load(heads/f'head{N}_L0.npz')['p'])
    def lm(Q):   # features both heads have (the old head mesh stops under the helmet, so it has no crown): nose tip, chin, ear-to-ear
        top=Q[:,1].max();up=Q[Q[:,1]>top-0.5*np.ptp(Q[:,1])];dep=up[:,2].max()-up[:,2].min()   # face depth from the upper half (no neck)
        fr=Q[:,2]>Q[:,2].max()-0.22*dep;chin=Q[fr,1].min()   # chin: lowest point within 22 % of the depth behind the nose
        n=Q[Q[:,2].argmax()];band=Q[np.abs(Q[:,1]-n[1])<0.08*(n[1]-chin+1e-9)*3]
        return dict(top=top,chin=chin,noseY=n[1],nose=n[2],back=band[:,2].min(),xc=(band[:,0].max()+band[:,0].min())/2,w=np.ptp(band[:,0]))
    A=lm(old);Bn=lm(h0)
    SC=np.array([A['w']/Bn['w'],(A['noseY']-A['chin'])/(Bn['noseY']-Bn['chin']),(A['nose']-A['back'])/(Bn['nose']-Bn['back'])])*FIT
    off=np.array([A['xc']-Bn['xc']*SC[0],A['chin']-Bn['chin']*SC[1],A['nose']-Bn['nose']*SC[2]])
    hs=h0*SC;q0=hs+off;s=SC
    zz=np.load(heads/f'head{N}_L0.npz');hn0=B2F(zz['n'])/SC;hn0/=np.linalg.norm(hn0,axis=1,keepdims=True)+1e-9
    dd=((STRAP[:,None,:]-q0[None])**2).sum(2).argmin(1);inside=(((STRAP-q0[dd])*hn0[dd]).sum(1)<-0.002).mean()
    # Neck (below the chin): stretched down to 1 cm under the old neck bottom, then pushed out to at least the old neck's surface at the same
    # height and direction, so the collar's dark lining never shows (13:26 "black ring").
    YC=A['chin'];YN=float(q0[:,1].min());YO=float(old[:,1].min()-0.01)
    on=old[old[:,1]<YC];ax=np.array([on[:,0].mean(),on[:,2].mean()]);orad=np.hypot(on[:,0]-ax[0],on[:,2]-ax[1]);oth=np.arctan2(on[:,2]-ax[1],on[:,0]-ax[0])
    def neck(Q):
        Q=Q.copy();m=np.where(Q[:,1]<YC)[0]
        Q[m,1]=YC-(YC-Q[m,1])*(YC-YO)/(YC-YN)
        for k in m:
            dx,dz=Q[k,0]-ax[0],Q[k,2]-ax[1];r=np.hypot(dx,dz);th=np.arctan2(dz,dx)
            sel=(np.abs(on[:,1]-Q[k,1])<0.015)&(np.abs((oth-th+np.pi)%(2*np.pi)-np.pi)<0.35)
            if not sel.any() or r<1e-6:continue
            w=min(1,(YC-Q[k,1])/0.03);rt=max(r,np.percentile(orad[sel],60)+0.001);rn=r+(rt-r)*w
            Q[k,0]=ax[0]+dx/r*rn;Q[k,2]=ax[1]+dz/r*rn
        return Q
    # The chin cup and side straps must lie over the skin (13:26 "make sure these covers the chin"): head vertices within 2 cm of a strap
    # vertex that are not at least 3 mm behind it (seen from a point inside the head at mouth height) move back; the push fades out over
    # ~1.2 cm (Gaussian), so the chin and cheeks are pressed in smoothly rather than dented.
    Q0=neck(q0);C=np.array([A['xc'],(A['noseY']+A['chin'])/2+0.03,A['back']+0.45*(A['nose']-A['back'])]);DI=np.zeros_like(Q0)
    for sp in STRAP:
        d=sp-C;d/=np.linalg.norm(d);near=np.where(((Q0-sp)**2).sum(1)<0.02**2)[0]
        if not len(near):continue
        need=(Q0[near]-C)@d-((sp-C)@d-0.003)
        for k,nd in zip(near,need):
            if nd>0 and nd>np.linalg.norm(DI[k]):DI[k]=-nd*d
    nz=np.where(np.linalg.norm(DI,axis=1)>0)[0];QI,DV=Q0[nz],DI[nz];DM=np.linalg.norm(DV,axis=1)
    def strapfix(Q):
        if not len(nz):return Q
        Q=Q.copy()
        for c in range(0,len(Q),512):
            w=np.exp(-((Q[c:c+512,None,:]-QI[None])**2).sum(2)/(2*0.012**2))*DM[None];k=w.argmax(1);f=np.exp(-((Q[c:c+512]-QI[k])**2).sum(1)/(2*0.012**2))
            Q[c:c+512]+=DV[k]*f[:,None]
        return Q
    _q=strapfix(Q0);_d=((STRAP[:,None,:]-_q[None])**2).sum(2).argmin(1);inside_after=float((((STRAP-_q[_d])*hn0[_d]).sum(1)<-0.002).mean())
    rep={'scale_xyz':[round(float(x),4) for x in SC],'strap_inside':round(float(inside),3),'strap_inside_after':round(inside_after,3),'pushed_verts':int(len(nz)),'max_push_mm':round(float(DM.max()*1000) if len(nz) else 0,1),'offset':[round(float(x),4) for x in off],'neck':{'chin_y':round(float(YC),3),'neck_bottom_y':[round(YN,3),round(YO,3)]},'crown_vs_old_mm':round(float((q0[:,1].max()-A['top'])*1000),1)}
    for L in range(3):
        bones,mats=fas.read(body/f'roc_infantry_{L}.fas');name,v,ix=mats[0];t=ix.reshape(-1,3)
        drop=head_tris(v,ix,H);keep=np.ones(len(t),bool);keep[drop]=False;t=t[keep]
        used=np.unique(t);remap=-np.ones(len(v),int);remap[used]=np.arange(len(used));bv=v[used];bt=remap[t]
        z=np.load(heads/f'head{N}_L{L}.npz');P=strapfix(neck(B2F(z['p'])*s+off));Nn=B2F(z['n'])/s;Nn/=np.linalg.norm(Nn,axis=1,keepdims=True)+1e-9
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
