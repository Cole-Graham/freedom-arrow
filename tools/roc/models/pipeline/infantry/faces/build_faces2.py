"""ROC face variants for every ROC infantry body (Shawn1989 12 Dec 2026, #roc). 13:04 "add more variations of faces ... randomly arrange
these faces to different models"; 13:38 "All the faces look nice, please add them to all the ROC infantry models including marines and
reservists. But the same rules apply" (13:21 sized like the current head, 13:26 chin cup over the chin, neck stretched into the collar).
For one body KEY and each of Shawn's 6 heads: the body's shipped roc_KEY_{0,1,2}.fas lose their old head (the triangles in the old
head's atlas tile) and get Shawn's head (decimated to the same triangle count, export_heads.py) as a second material, roc_faceN.png.
Everything else, and the body atlas, is unchanged.
Fit, against the old head: per-axis scale at nose height (ear-to-ear width, nose-to-chin height, nose-to-back depth), chin on the old
chin, nose tip on the old nose tip; skin within 2 cm of the body's own head gear (helmet, strap, chin cup, glasses, mask, hair, cap) is
pushed to 3 mm behind it (smooth 1.2 cm falloff); the neck below the chin is stretched to 1 cm under the old neck and pushed out to at
least the old neck's surface. usage: python build_faces2.py KEY INF HEADS FACEGEN OUT   (INF = roc-20261125/inf)"""
import sys,json,numpy as np
from pathlib import Path
sys.path.insert(0,str(Path(__file__).parent));import fas
from PIL import Image
KEY=sys.argv[1];inf,heads,facegen,out=map(Path,sys.argv[2:6]);out.mkdir(parents=True,exist_ok=True)
TEX={1:'30_0',2:'20_0',3:'60_0',4:'40_0',5:'50_0',6:'70_0'}   # ROC Faces.blend: Head N -> material -> Face Gen image
HEADMAT={'infantry':'M_twhead','sf4':'M_twhead','assc_a':'M_twhead','reservist':'Material #70','reservist2':'Material #70','marine':'Head',
         'marinesf':'Head','infjp':'japan_gunner_heads','sf2':'japan_gunner_heads','assc_b':'M_HeadCN'}   # rig material of the old head
RIG={'reservist':inf/'rigs/reservist/lod0.fas'}.get(KEY,inf/f'rigs_{KEY}/{KEY}/lod0.fas')
def B2F(a):return np.stack([-a[:,0],a[:,2],-a[:,1]],1)   # Blender (Z up, face -Y) -> FAS (Y up, face +Z), as rig_roc.py xyz()
# Old head tile: the atlas step only re-maps UVs, so atlas_KEY/roc_KEY_L.fas has the rig's positions; its vertices that sit exactly on the
# rig's head-material vertices give the head's rectangle in the atlas. The final LODs keep that rectangle (decimation and fas_headscale
# move positions, never UVs out of a tile).
rb,rm=fas.read(RIG);HP=np.concatenate([v['p'] for n,v,ix in rm if n.startswith(HEADMAT[KEY])])
# Each LOD's atlas is packed on its own (different tile places), so the rectangle is found per LOD from atlas_KEY/roc_KEY_L.fas.
hk=lambda P:{tuple(r) for r in np.round(P*1e5).astype(np.int64)};HS=hk(HP);RECT={}
for L in range(3):
    ab,am=fas.read(inf/f'atlas_{KEY}/roc_{KEY}_{L}.fas');av=am[0][1]
    sel=np.array([tuple(r) in HS for r in np.round(av['p']*1e5).astype(np.int64)]);uv=av['uv'][sel]
    RECT[L]=(uv.min(0)-0.002,uv.max(0)+0.002);print(KEY,'L',L,'head tile uv',RECT[L][0].round(4),RECT[L][1].round(4),'from',int(sel.sum()),'vertices')
def head_tris(v,ix,L):c=v['uv'][ix.reshape(-1,3)].mean(1);return np.where(((c>=RECT[L][0])&(c<=RECT[L][1])).all(1))[0]
def rigid(v,ix,H):r=np.where(v['bi']==H,v['bw'],0).sum(1)>0.99;t=ix.reshape(-1,3);return np.where(r[t].all(1))[0]
bones,mats=fas.read(inf/f'lod/roc_{KEY}_0.fas');H=bones.index('Head');name,v,ix=mats[0];t=ix.reshape(-1,3)
ht=head_tris(v,ix,0);old=v['p'][np.unique(t[ht])]
GEAR=v['p'][np.unique(t[np.setdiff1d(rigid(v,ix,H),ht)])]
def lm(Q):   # features both heads have: nose tip, chin, width and depth at nose height
    top=Q[:,1].max();up=Q[Q[:,1]>top-0.5*np.ptp(Q[:,1])];dep=up[:,2].max()-up[:,2].min()
    fr=Q[:,2]>Q[:,2].max()-0.22*dep;chin=Q[fr,1].min();n=Q[Q[:,2].argmax()];band=Q[np.abs(Q[:,1]-n[1])<0.24*(n[1]-chin+1e-9)]
    return dict(top=top,chin=chin,noseY=n[1],nose=n[2],back=band[:,2].min(),xc=(band[:,0].max()+band[:,0].min())/2,w=np.ptp(band[:,0]))
_bt=np.setdiff1d(np.arange(len(t)),np.r_[ht,rigid(v,ix,H)]);_bp=v['p'][np.unique(t[_bt])]
A=lm(old);_bp=np.r_[_bp,GEAR];BODYNECK=_bp[(_bp[:,1]>old[:,1].min()-0.01)&(_bp[:,1]<A['chin'])&(np.hypot(_bp[:,0]-A['xc'],_bp[:,2]-(A['back']+A['nose'])/2)<0.16)];STRAP=GEAR[(GEAR[:,1]<A['noseY'])&(GEAR[:,1]>old[:,1].min())]
print(KEY,'old head',{k:round(float(x),3) for k,x in A.items()},'gear vertices',len(GEAR),'body-neck vertices',len(BODYNECK),'below nose',len(STRAP))
report={}
for N in range(1,7):
    h0=B2F(np.load(heads/f'head{N}_L0.npz')['p']);Bn=lm(h0)
    # Shawn 12 Dec 20:28 #roc: face 5 too small, others a bit large. Per-axis scale forced each face's nose-to-chin length onto the old
    # head's and squashed long-chinned faces (face 5 x0.86) and stretched short ones (face 6 x1.04). Shawn's 6 heads are the same size
    # (crown-to-chin 2.30-2.35, width 1.91-1.98), so one uniform scale per head from the old head's width and depth at nose height.
    s=float(np.sqrt(A['w']/Bn['w']*(A['nose']-A['back'])/(Bn['nose']-Bn['back'])));SC=np.array([s,s,s])
    off=np.array([A['xc']-Bn['xc']*SC[0],A['chin']-Bn['chin']*SC[1],A['nose']-Bn['nose']*SC[2]]);q0=h0*SC+off
    hn0=B2F(np.load(heads/f'head{N}_L0.npz')['n'])/SC;hn0/=np.linalg.norm(hn0,axis=1,keepdims=True)+1e-9
    def inside(Q):
        if not len(STRAP):return 0.0
        d=((STRAP[:,None,:]-Q[None])**2).sum(2).argmin(1);return float((((STRAP-Q[d])*hn0[d]).sum(1)<-0.002).mean())
    YC=A['chin'];YN=float(q0[:,1].min());YO=float(old[:,1].min()-0.01)
    on=old[old[:,1]<YC];ax=np.array([on[:,0].mean(),on[:,2].mean()]) if len(on) else None
    if ax is not None:orad=np.hypot(on[:,0]-ax[0],on[:,2]-ax[1]);oth=np.arctan2(on[:,2]-ax[1],on[:,0]-ax[0])
    if ax is not None:CL=BODYNECK;crad=np.hypot(CL[:,0]-ax[0],CL[:,2]-ax[1]);cth=np.arctan2(CL[:,2]-ax[1],CL[:,0]-ax[0])
    def neck(Q):
        Q=Q.copy();m=np.where(Q[:,1]<YC)[0]
        if YO<YN:Q[m,1]=YC-(YC-Q[m,1])*(YC-YO)/(YC-YN)
        if ax is None:return Q
        for k in m:
            dx,dz=Q[k,0]-ax[0],Q[k,2]-ax[1];r=np.hypot(dx,dz);th=np.arctan2(dz,dx)
            s_=(np.abs(on[:,1]-Q[k,1])<0.015)&(np.abs((oth-th+np.pi)%(2*np.pi)-np.pi)<0.35)
            if r<1e-6:continue
            if not s_.any():s_=None
            w=min(1,(YC-Q[k,1])/0.03);rt=max(r,np.percentile(orad[s_],60)+0.001) if s_ is not None else r;rn=r+(rt-r)*w
            # never outside the clothes: at most 3 mm inside the innermost collar/vest/shirt/gear point at this height and direction
            c_=(np.abs(CL[:,1]-Q[k,1])<0.015)&(np.abs((cth-th+np.pi)%(2*np.pi)-np.pi)<0.35)
            if c_.any():rn=min(rn,max(0.01,crad[c_].min()-0.003))
            Q[k,0]=ax[0]+dx/r*rn;Q[k,2]=ax[1]+dz/r*rn
        return Q
    Q0=neck(q0);C=np.array([A['xc'],(A['noseY']+A['chin'])/2+0.03,A['back']+0.45*(A['nose']-A['back'])]);DI=np.zeros_like(Q0)
    for sp in GEAR:
        d=sp-C;d/=np.linalg.norm(d);near=np.where(((Q0-sp)**2).sum(1)<0.02**2)[0]
        if not len(near):continue
        need=(Q0[near]-C)@d-((sp-C)@d-0.003)
        for k,nd in zip(near,need):
            if nd>0 and nd>np.linalg.norm(DI[k]):DI[k]=-min(nd,0.03)*d
    # The neck also stays 2 mm inside the body's own collar, vest, shirt and any head gear below the chin (ASSC A mask) (ASSC A, Marine SF previews: the stretched neck came through
    # the collar): body vertices around the neck between the old neck bottom and the chin push neck vertices in, horizontally from the neck axis.
    if ax is not None:
        for bp in BODYNECK:
            hd=np.array([bp[0]-ax[0],0,bp[2]-ax[1]]);rb=np.linalg.norm(hd)
            if rb<1e-6:continue
            hd/=rb;near=np.where(((Q0-bp)**2).sum(1)<0.015**2)[0]
            if not len(near):continue
            need=(Q0[near][:,[0,2]]-ax)@hd[[0,2]]-(rb-0.002)
            for k,nd in zip(near,need):
                if nd>0 and nd>np.linalg.norm(DI[k]):DI[k]=-min(nd,0.03)*hd
    nz=np.where(np.linalg.norm(DI,axis=1)>0)[0];QI,DV=Q0[nz],DI[nz];DM=np.linalg.norm(DV,axis=1)
    def gearfix(Q):
        if not len(nz):return Q
        Q=Q.copy()
        for c in range(0,len(Q),512):
            w=np.exp(-((Q[c:c+512,None,:]-QI[None])**2).sum(2)/(2*0.012**2))*DM[None];k=w.argmax(1);f=np.exp(-((Q[c:c+512]-QI[k])**2).sum(1)/(2*0.012**2))
            Q[c:c+512]+=DV[k]*f[:,None]
        return Q
    rep={'scale_xyz':[round(float(x),4) for x in SC],'strap_inside_before':round(inside(q0),3),'strap_inside_after':round(inside(gearfix(Q0)),3),
         'pushed_verts':int(len(nz)),'max_push_mm':round(float(DM.max()*1000) if len(nz) else 0,1),'neck_bottom_y':[round(YN,3),round(YO,3)]}
    for L in range(3):
        bones,mats=fas.read(inf/f'lod/roc_{KEY}_{L}.fas');name,v,ix=mats[0];t=ix.reshape(-1,3)
        drop=head_tris(v,ix,L);keep=np.ones(len(t),bool);keep[drop]=False;t=t[keep]
        used=np.unique(t);remap=-np.ones(len(v),int);remap[used]=np.arange(len(used));bv=v[used];bt=remap[t]
        z=np.load(heads/f'head{N}_L{L}.npz');P=gearfix(neck(B2F(z['p'])*SC+off));Nn=B2F(z['n'])/SC;Nn/=np.linalg.norm(Nn,axis=1,keepdims=True)+1e-9
        key=np.round(np.c_[z['vi'],z['uv']*4096]).astype(np.int64);u,first,inv=np.unique(key,axis=0,return_index=True,return_inverse=True)
        hv=np.zeros(len(u),fas.VT);hv['p']=P[first];hv['uv']=z['uv'][first]
        nn=np.zeros((len(u),3));np.add.at(nn,inv.ravel(),Nn);hv['n']=nn/(np.linalg.norm(nn,axis=1,keepdims=True)+1e-9)
        hv['bi'][:,0]=H;hv['bw'][:,0]=1;hh=inv.reshape(-1,3)[:,[0,2,1]]
        fas.write(out/f'roc_{KEY}_f{N}_{L}.fas',bones,[[name,bv,bt.ravel()],[f'roc_face{N}.png',hv,hh.ravel()]])
        rep[f'L{L}']={'removed_head_tris':int(len(drop)),'new_head_tris':int(len(hh)),'total':int(len(bt)+len(hh)),'old_total':int(len(ix)//3)}
    report[f'face{N}']=rep;print(KEY,N,json.dumps({k:rep[k] for k in ('scale_xyz','strap_inside_before','strap_inside_after','max_push_mm')}),[rep[f'L{l}']['total'] for l in range(3)])
(out/f'faces-report-{KEY}.json').write_text(json.dumps(report,indent=1)+'\n')
