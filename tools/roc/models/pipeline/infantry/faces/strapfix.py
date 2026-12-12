"""Gear-over-skin pass (Shawn1989 12 Dec 19:59 #roc "Fix issues like this": the T112 chin strap showed through face 2's cheek as a dark patch).
build_faces2.py kept every head *vertex* 3 mm behind the body's head gear, but the lower-detail heads have large triangles whose flat faces
still cut through the strap between their vertices. This pass works on each finished LOD body: it samples the gear surface (every triangle
rigid on Head in the body material, i.e. helmet, strap, chin cup, glasses, goggles), casts a ray from the head centre through each sample,
and wherever the head surface along that ray is less than CLEAR behind the gear, pushes that head triangle inward along the ray with a
smooth falloff. Below the brow the gear (strap, chin cup, glasses) is moved out instead, so the face keeps its shape. Repeats until no sample is covered. Gear more than CAP inside the skin is left alone (the old head hid it too).
usage: python strapfix.py IN_DIR OUT_DIR KEY... -> roc_KEY_fN_L.fas in OUT_DIR, strapfix-report.json"""
import sys,json,numpy as np
from pathlib import Path
sys.path.insert(0,str(Path(__file__).parent));import fas
src,dst=Path(sys.argv[1]),Path(sys.argv[2]);keys=sys.argv[3:];dst.mkdir(parents=True,exist_ok=True)
CLEAR,CAP,SIG,GSIG=0.0025,0.02,0.014,0.008
BW=np.array([[a,b,1-a-b] for a in np.linspace(0,1,5) for b in np.linspace(0,1,5) if a+b<=1+1e-9])
def _mt(C,D,v0,e1,e2):
    d=D[:,None,:];pv=np.cross(d,e2[None]);det=(e1[None]*pv).sum(2);ok=np.abs(det)>1e-12;inv=np.where(ok,1/np.where(ok,det,1),0)
    tv=(C-v0)[None];u=(tv*pv).sum(2)*inv;qv=np.cross(tv,e1[None]);v=(d*qv).sum(2)*inv;t=(e2[None]*qv).sum(2)*inv
    return np.where(ok&(u>=-1e-5)&(v>=-1e-5)&(u+v<=1+1e-5)&(t>0),t,-1.0)
def hits(C,D,P,T,S,R):
    """Moller-Trumbore from C along D; per ray the farthest head-surface hit no more than 3 cm beyond its gear sample S (nan if none).
    Only triangles near each 2 cm cell of samples are tested (the hit must lie within 3 cm of the sample)."""
    v0,v1,v2=P[T[:,0]],P[T[:,1]],P[T[:,2]];e1,e2=v1-v0,v2-v0;tc=(v0+v1+v2)/3;tr=np.sqrt(np.maximum(((v0-tc)**2).sum(1),np.maximum(((v1-tc)**2).sum(1),((v2-tc)**2).sum(1))))
    out=np.full(len(D),np.nan);tri=np.zeros(len(D),np.int64);cell=np.floor(S/0.02).astype(np.int64);uc,inv=np.unique(cell,axis=0,return_inverse=True);inv=inv.ravel()
    for c in range(len(uc)):
        ri=np.where(inv==c)[0];cc=(uc[c]+0.5)*0.02;ti=np.where(np.linalg.norm(tc-cc,axis=1)<0.0175+0.035+tr)[0]
        if not len(ti):continue
        for j in range(0,len(ri),512):
            r=ri[j:j+512];t=_mt(C,D[r],v0[ti],e1[ti],e2[ti]);t=np.where(t<=R[r,None]+0.03,t,-1.0);m=t.max(1);out[r]=np.where(m>0,m,np.nan);tri[r]=ti[t.argmax(1)]
    return out,tri
def blend(X,QI,DV,sig):
    """smooth blend of pushes DV at QI onto points X (weighted mean x strongest kernel): neighbouring pushes never meet in a crease"""
    w=np.exp(-((X[:,None,:]-QI[None])**2).sum(2)/(2*sig**2));ws=w.sum(1,keepdims=True)
    return np.where(ws>1e-9,(w@DV)/np.maximum(ws,1e-9),0)*w.max(1,keepdims=True)
def fix(path):
    bones,mats=fas.read(path);H=bones.index('Head');(bn,bv,bix),(hn,hv,hix)=mats[0],mats[1]
    bt=bix.reshape(-1,3);rig=np.where(bv['bi']==H,bv['bw'],0).sum(1)>0.99;gt=bt[rig[bt].all(1)];gv=np.unique(gt)
    G=bv['p'].astype(np.float64).copy();P=hv['p'].astype(np.float64).copy();T=hix.reshape(-1,3);lo=P[:,1].min();top=P[:,1].max()
    C=np.array([(P[:,0].max()+P[:,0].min())/2,lo+0.62*(top-lo),(P[:,2].max()+P[:,2].min())/2])
    BROW=P[P[:,2].argmax(),1]+0.035                                              # nose tip + 3.5 cm: above = under the helmet
    gti=np.repeat(np.arange(len(gt)),len(BW))
    def samples(G):S=np.einsum('sk,tkc->tsc',BW,G[gt]).reshape(-1,3);R=np.linalg.norm(S-C,axis=1);return S,R,(S-C)/np.maximum(R,1e-9)[:,None]
    S,R,D=samples(G);keep=(R>1e-4)&(np.abs(R-np.linalg.norm(P-C,axis=1).mean())<0.12)
    def viol(P,G):
        S,R,D=samples(G);S,R,D=S[keep],R[keep],D[keep]
        tf,ti=hits(C,D,P,T,S,R)
        e=tf-(R-CLEAR);bad=np.isfinite(e)&(e>0)&(e<CAP+CLEAR);return bad,e,ti,S,D,int((np.isfinite(e)&(e>=CAP+CLEAR)).sum())
    bad,e,ti,S,D,deep=viol(P,G);n0=int(bad.sum());it=0;G0,P0=G.copy(),P.copy();up=S[:,1]>BROW
    while bad.any() and it<12:
        it+=1;up=S[:,1]>BROW
        sk=np.where(bad&up)[0]                                                    # under the helmet: skin goes in (hidden)
        if len(sk):
            need=np.zeros(len(P));dirv=np.zeros((len(P),3))
            for k in sk:
                for vi in T[ti[k]]:
                    if e[k]+0.0005>need[vi]:need[vi]=e[k]+0.0005;dirv[vi]=-D[k]
            idx=np.where(need>0)[0];P+=blend(P,P[idx].copy(),dirv[idx]*need[idx,None],SIG)
        gk=np.where(bad&~up)[0]                                                   # strap, chin cup, glasses: gear comes out, face unchanged
        if len(gk):
            need=np.zeros(len(G));dirv=np.zeros((len(G),3));gs=np.where(keep)[0][gk]
            for k,s_ in zip(gk,gs):
                for vi in gt[gti[s_]]:
                    if e[k]+0.0005>need[vi]:need[vi]=e[k]+0.0005;dirv[vi]=D[k]
            idx=np.where(need>0)[0];G[gv]+=blend(G[gv],G[idx].copy(),dirv[idx]*need[idx,None],GSIG)
        bad,e,ti,S,D,deep=viol(P,G)
    mp=np.linalg.norm(P-P0,axis=1);mg=np.linalg.norm(G-G0,axis=1);hv=hv.copy();bv=bv.copy();hv['p']=P;bv['p']=G
    for arr,PP,TT,mv in ((hv,P,T,mp),(bv,G,bt,mg)):                               # normals of moved vertices from the new surface
        if mv.max()<=0.0002:continue
        fn=np.cross(PP[TT[:,2]]-PP[TT[:,0]],PP[TT[:,1]]-PP[TT[:,0]]);key=np.unique(np.round(PP*1e5).astype(np.int64),axis=0,return_inverse=True)[1].ravel()
        acc=np.zeros((key.max()+1,3))
        for c in range(3):np.add.at(acc,key[TT[:,c]],fn)
        nn=acc[key];nn/=np.linalg.norm(nn,axis=1,keepdims=True)+1e-12;old=arr['n'].astype(np.float64);nn=np.where(((nn*old).sum(1)<0)[:,None],-nn,nn)
        sel=mv>0.0002;arr['n'][sel]=nn[sel]
    fas.write(dst/path.name,bones,[[bn,bv,bix],[hn,hv,hix]])
    face=P0[:,1]<BROW
    return dict(samples=int(keep.sum()),covered_before=n0,covered_after=int(bad.sum()),deep_skipped=deep,iterations=it,
                skin_push_below_brow_max_mm=round(float(mp[face].max()*1000) if face.any() else 0,1),skin_push_under_helmet_max_mm=round(float(mp[~face].max()*1000) if (~face).any() else 0,1),
                gear_out_max_mm=round(float(mg.max()*1000),1),gear_verts_moved=int((mg>0.0002).sum()))
rep={}
for K in keys:
    for N in range(1,7):
        for L in range(3):
            p=src/f'roc_{K}_f{N}_{L}.fas';r=fix(p);rep[p.name]=r;print(p.name,json.dumps(r),flush=True)
(dst/'strapfix-report.json').write_text(json.dumps(rep,indent=1)+'\n')
