"""wheels.py TANK : for tanks with "wheels_l1" and/or "wheels_l2": sides: every wheel of lab_l1/lab_l2 becomes a profiled disc with a rubber rim, recessed dish, hub and tread, its place and size from level 0, its paint from level 0's wheel by radial zone (preserving continuous UV islands and avoiding cross-island smears). Overwrites lab_l1.npz / lab_l2.npz"""
import sys,os,json,numpy as np
try:
    import cv2
except ImportError:
    cv2=None

k=sys.argv[1];C=json.load(open(f'tanks/{k}.json'));A=np.load(k+'/lab_l0.npz');nm=[str(x) for x in A['names']]
W=[i for i,x in enumerate(nm) if len(x)==5 and x[:2] in('LR','RR') and x[2:].isdigit()]

# Cache loaded battle PNGs for accurate per-zone representative UV lookup when a wheel spans multiple UV islands
_IM={}
def get_img(ti):
    if ti not in _IM:
        _IM[ti]=None
        if cv2 is not None:
            tn=str(A['texn'][ti]).split('_')[-1]
            fp=os.path.join(k,'png',f"{C['battle']}_{tn}.png")
            if os.path.exists(fp):
                im=cv2.imread(fp)
                if im is not None:_IM[ti]=im[:,:,::-1].astype(np.float32)/255.0
    return _IM[ti]

def zone_uv(f_idx,fuv,ftex,fa,quantile_luma=0.5):
    """Pick the UV of a representative triangle in f_idx (by area-weighted target luma/color when texture is available)."""
    if not len(f_idx):return None
    tex_vals=ftex[f_idx]
    g=max(set(tex_vals.tolist()),key=lambda z:float(fa[f_idx][tex_vals==z].sum()))
    sub=f_idx[tex_vals==g]
    uvs=fuv[sub];areas=fa[sub];im=get_img(g)
    if im is not None and len(sub)>1:
        H,Wt=im.shape[:2]
        uu=uvs%1.0
        rgb=im[np.clip(((1.0-uu[:,1])*H).astype(int),0,H-1),np.clip((uu[:,0]*Wt).astype(int),0,Wt-1)]
        luma=rgb.mean(1)
        if quantile_luma!=0.5:
            order=np.argsort(luma)
            pick=order[min(len(order)-1,max(0,int(quantile_luma*len(order))))]
        else:
            mc=(rgb*areas[:,None]).sum(0)/max(1e-9,areas.sum())
            pick=int(np.linalg.norm(rgb-mc,axis=1).argmin())
        return uvs[pick],int(g)
    pick=int(np.argmax(areas))
    return uvs[pick],int(g)

def build_level(tag, n):
    D=dict(np.load(f'{k}/lab_{tag}.npz'));nd=[str(x) for x in D['names']];assert nm==nd
    keep=~np.isin(D['bone'],W);out={q:[D[q][D['f'][keep]].reshape(-1,D[q].shape[1])] for q in('v','n','uv')};tx=[D['tex'][keep]];bo=[D['bone'][keep]]
    same={}      # settings "wheels_same": every wheel of one size has the paint of the first one
    for b in W:
        F=A['f'][A['bone']==b];F=F[np.ptp(A['v'][F],axis=1).max(1)>0]
        if not len(F):continue
        FT=A['tex'][A['bone']==b][np.ptp(A['v'][A['f'][A['bone']==b]],axis=1).max(1)>0]
        P3=A['v'][F];U3=A['uv'][F];N3=A['n'][F]
        p=P3.reshape(-1,3);u=U3.reshape(-1,2);vn=N3.reshape(-1,3);tt=np.repeat(FT,3)
        lo,hi=p.min(0),p.max(0);c=(lo+hi)/2;R=(hi-lo)[1:].max()/2;out_=np.sign(c[0]);xo,xi=(hi[0],lo[0]) if out_>0 else (lo[0],hi[0]);dx=max(0.02,hi[0]-lo[0])
        a=np.linspace(0,2*np.pi,n,endpoint=False)+np.pi/n

        # Per-face geometry on L0 wheel for radial zone UV lookup
        fc=P3.mean(1);fn=N3.mean(1);fuv=U3.mean(1);fa=np.linalg.norm(np.cross(P3[:,1]-P3[:,0],P3[:,2]-P3[:,0]),axis=1)/2.0
        fr=np.hypot(fc[:,1]-c[1],fc[:,2]-c[2])/max(1e-6,R)
        f_near=np.abs(fc[:,0]-xo)<.48*dx
        v_near=np.abs(p[:,0]-xo)<.48*dx
        v_out=v_near&(vn[:,0]*out_>.25)
        v_r=np.hypot(p[:,1]-c[1],p[:,2]-c[2])/max(1e-6,R)
        if not v_out.any():v_out=v_near
        if not v_out.any():v_out=np.ones(len(p),bool)

        # Precompute zone fallback UVs: dark rubber tire lip (p22 luma), steel dish (area-weighted mean), hub, and tread
        all_idx=np.arange(len(F))
        uv_tire=zone_uv(all_idx[f_near&(fr>.82)],fuv,FT,fa,quantile_luma=0.22) or zone_uv(all_idx[fr>.80],fuv,FT,fa,quantile_luma=0.25) or zone_uv(all_idx,fuv,FT,fa,0.5)
        uv_dish=zone_uv(all_idx[f_near&(fr>=.30)&(fr<=.80)&(fn[:,0]*out_>.25)],fuv,FT,fa,0.5) or zone_uv(all_idx[f_near&(fn[:,0]*out_>.25)],fuv,FT,fa,0.5) or zone_uv(all_idx,fuv,FT,fa,0.5)
        uv_hub=zone_uv(all_idx[f_near&(fr<.38)&(fn[:,0]*out_>.25)],fuv,FT,fa,0.5) or uv_dish
        uv_tread=zone_uv(all_idx[(np.abs(fn[:,0])<.45)&(fr>.82)],fuv,FT,fa,0.4) or uv_tire

        def uv_near(q,m):
            i=np.where(m)[0]
            if not len(i):i=np.arange(len(p))
            j=i[np.argmin(((p[i]-q)**2).sum(1))];return u[j],int(tt[j])

        ring=lambda x,r:np.c_[np.full(n,x),c[1]+r*np.cos(a),c[2]+r*np.sin(a)]
        # Profiled wheel: rubber tire sidewall (xo, R -> 0.80R), recessed dish wall (0.80R -> 0.68R at xo - dish_d), dish floor + hub (0.68R -> center at xo - hub_d)
        dish_d=min(.10,.32*dx);hub_d=min(.05,.16*dx)
        o=ring(xo,R);r1=ring(xo,.80*R);r2=ring(xo-out_*dish_d,.68*R);i_=ring(xi,R);cc=np.array([xo-out_*hub_d,c[1],c[2]]);ic=np.array([xi,c[1],c[2]])
        ax=np.array([out_,0,0]);rad=lambda q:np.array([0,*(q[1:]-c[1:])])/max(1e-6,R)
        T=[]
        for j in range(n):
            l=(j+1)%n
            # (verts, normals_or_None_for_geometric, zone_tag)
            T+=[
                ([o[j],o[l],r1[l]],[ax]*3,'tire'),
                ([o[j],r1[l],r1[j]],[ax]*3,'tire'),
                ([r1[j],r1[l],r2[l]],None,'rim'),
                ([r1[j],r2[l],r2[j]],None,'rim'),
                ([r2[j],r2[l],cc],[ax]*3,'dish'),
                ([o[j],i_[j],i_[l]],[rad(o[j]),rad(i_[j]),rad(i_[l])],'tread'),
                ([o[j],i_[l],o[l]],[rad(o[j]),rad(i_[l]),rad(o[l])],'tread'),
                ([i_[j],i_[l],ic],[-ax]*3,'tread'),
            ]
        V=[];N=[];U=[];X=[];size=round(R,2);paint=same.get(size) if C.get('wheels_same') else None
        v_tire=v_near&(v_r>.80)
        if not v_tire.any():v_tire=v_near
        v_dish=v_out&(v_r<=.82)
        if not v_dish.any():v_dish=v_out
        for v,no,zone in T:
            v=np.array(v,float)
            if no is None:
                gn=np.cross(v[1]-v[0],v[2]-v[0]);gl=np.linalg.norm(gn)
                gn=gn/gl if gl>1e-9 else ax
                if gn@ax<0:v=v[::-1];gn=-gn
                no=np.tile(gn,(3,1))
            else:
                no=np.array(no,float)
                if np.cross(v[1]-v[0],v[2]-v[0])@no.mean(0)<0:v,no=v[::-1],no[::-1]
            if zone=='tread':
                uu=np.repeat(uv_tread[0][None],3,0);g=uv_tread[1]
            else:
                mask=v_tire if zone=='tire' else v_dish
                q=[uv_near(x,mask) for x in v]
                uu=np.array([z for z,_ in q]);ts={y for _,y in q}
                if len(ts)==1 and np.ptp(uu,axis=0).max()<=.22:
                    g=next(iter(ts))
                else:
                    fb=uv_tire if zone=='tire' else (uv_dish if zone=='rim' else uv_dish)
                    uu=np.repeat(fb[0][None],3,0);g=fb[1]
            V+=list(v);N+=list(no);U+=list(uu);X.append(g)
        if paint:U,X=paint
        else:same[size]=(U,X)
        out['v'].append(np.array(V));out['n'].append(np.array(N));out['uv'].append(np.array(U));tx.append(np.array(X));bo.append(np.full(len(X),b))
    v,nn,uv_=[np.concatenate(out[q]) for q in('v','n','uv')];K=np.c_[v,nn,uv_].round(5);u,inv=np.unique(K,axis=0,return_inverse=True);was=len(D['f']);np.savez(f'{k}/lab_{tag}.npz',v=u[:,:3],n=u[:,3:6],uv=u[:,6:8],f=inv.ravel().reshape(-1,3),tex=np.concatenate(tx),bone=np.concatenate(bo),names=D['names'],texn=D['texn']);print(f'LEV wheels {tag}',len(W),'triangles',was,'->',len(inv.ravel())//3)

for _tag in ('l1', 'l2'):
    if f'wheels_{_tag}' in C:
        build_level(_tag, int(C[f'wheels_{_tag}']))
