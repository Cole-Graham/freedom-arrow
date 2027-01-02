"""blender -b --python levels.py -- TANK : only for a tank whose levels 1 and 2 of today are torn (settings "levels"): new ones out of level 0, welded first, every loose piece reduced on its own, the small ones left out. Overwrites TANK/lab_l1.npz and lab_l2.npz"""
import sys,os,math;sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from rc import *
C,O,IN=tank(args[0]);_D=np.load(O+'lab_l0.npz');D={k:_D[k].copy() for k in _D.files};_D.close();names=[str(x) for x in D['names']];F=D['f'];V=D['v'];bn=D['bone'];pc=pieces(V,F)*(len(names)+1)+bn;trk=[i for i,n in enumerate(names) if n.endswith('_Track')];drop_trk='links' in C
# When l0 is regenerated from the Armory model (either battle==armory or from_armory=true), start from un-reduced Armory (parts.npz) for idempotence.
if 'l0' in C.get('levels',{}) and (C['battle']==C['armory'] or C.get('from_armory')):
    _m=load(IN+C['armory']+'.fam',C.get('scale',1));_Z=np.load(O+'parts.npz')
    D=dict(v=_m['v'],n=_m['n'],uv=_m['uv'],f=_m['f'],tex=_m['tex'],bone=_Z['l'],names=_Z['names'],texn=np.array(_m['texn']))
    names=[str(x) for x in D['names']];F=D['f'];V=D['v'];bn=D['bone'];pc=pieces(V,F)*(len(names)+1)+bn;trk=[i for i,n in enumerate(names) if n.endswith('_Track')]
# Build exterior-visibility raycaster once when protect_plates is active (matches check_plates.py visibility filter)
_EXT_BVH=None;_RAY_DIRS=[]
if C.get('protect_plates'):
    _EXT_BVH=BVHTree.FromPolygons(V.tolist(),F.tolist())
    for _el_d,_naz in ((5.,8),(35.,6),(70.,3),(89.,1)):
        _el=math.radians(_el_d)
        for _k in range(_naz):
            _az=2.*math.pi*_k/_naz+(0.3 if _el_d>10 else 0.)
            _RAY_DIRS.append(Vector((math.cos(_el)*math.cos(_az),math.sin(_el),math.cos(_el)*math.sin(_az))).normalized())
def is_exterior_piece(idx):
    """True if >= 2% of sampled points on face indices idx have an unobstructed exterior ray (exact match to check_plates.py)."""
    if _EXT_BVH is None or len(idx)==0:return True
    tr=V[F[idx]];cr=np.cross(tr[:,1]-tr[:,0],tr[:,2]-tr[:,0]);ar=np.linalg.norm(cr,axis=1)/2.;at=float(ar.sum())
    if at<=1e-9:return False
    fn=cr/np.maximum(np.linalg.norm(cr,axis=1,keepdims=True),1e-12)
    g=np.random.default_rng(42);ns=80;ti=g.choice(len(idx),size=ns,p=ar/at)
    a,b=g.random(ns),g.random(ns);fl=a+b>1;a[fl]=1-a[fl];b[fl]=1-b[fl]
    pts=tr[ti,0]+a[:,None]*(tr[ti,1]-tr[ti,0])+b[:,None]*(tr[ti,2]-tr[ti,0]);pfn=fn[ti]
    vis=0
    for p,nrm in zip(pts,pfn):
        pv,nv=Vector(p.tolist()),Vector(nrm.tolist());seen=False
        for sg in (1.,-1.):
            orig=pv+nv*(.010*sg)
            for d in _RAY_DIRS:
                if d.dot(nv*sg)<-.15:continue
                if _EXT_BVH.ray_cast(orig,d,25.)[0] is None:seen=True;break
            if seen:break
        if seen:vis+=1
    return (vis/ns)>=.005
def outline_barrel(V_,D_,f,sides,t0):
    """cylindrical barrel measured on faces and painted piece-by-piece with nearest outer face, closed flat muzzle"""
    x=V_[f];ar=np.linalg.norm(np.cross(x[:,1]-x[:,0],x[:,2]-x[:,0]),axis=1)/2;g=np.random.default_rng(0);n=g.choice(len(f),40000,p=ar/ar.sum());a,b=g.random(40000),g.random(40000);m=a+b>1;a[m],b[m]=1-a[m],1-b[m];P=x[n,0]+a[:,None]*(x[n,1]-x[n,0])+b[:,None]*(x[n,2]-x[n,0]);uv=D_['uv'][f];U=uv[n,0]+a[:,None]*(uv[n,1]-uv[n,0])+b[:,None]*(uv[n,2]-uv[n,0]);z0,z1=P[:,2].min(),P[:,2].max();mid=np.abs(P[:,2]-(z0+z1)/2)<.3*(z1-z0);c=(P[mid,:2].min(0)+P[mid,:2].max(0))/2
    N=40;cut=np.linspace(z0,z1,N+1);rr=np.hypot(*(P[:,:2]-c).T);an=np.arctan2(P[:,1]-c[1],P[:,0]-c[0]);se=((an+np.pi)/(2*np.pi)*12).astype(int)%12;rad=[]
    for i in range(N):
        q=(P[:,2]>=cut[i])&(P[:,2]<=cut[i+1]);rad.append(np.median([rr[q&(se==s)].max() for s in range(12) if (q&(se==s)).any()]))
    rad=np.array(rad);R=[(cut[0],rad[0])]
    for i in range(1,N):
        if abs(rad[i]-rad[i-1])>.012:R+=[(cut[i],rad[i-1]),(cut[i]+.01,rad[i])]
        elif i%5==0:R.append((cut[i],rad[i]))
    R.append((cut[-1],rad[-1]));t_=np.linspace(0,2*np.pi,sides+1);pt=lambda i,j:np.array([c[0]+R[i][1]*np.cos(t_[j]),c[1]+R[i][1]*np.sin(t_[j]),R[i][0]]);no=lambda j:np.array([np.cos(t_[j]),np.sin(t_[j]),0]);v=[];nn=[];e=[];outer=np.where(rr>.85*rad[np.clip(((P[:,2]-z0)/(z1-z0)*N).astype(int),0,N-1)])[0]
    near=lambda q:U[outer[((P[outer]-q)**2).sum(1).argmin()]]
    for i in range(len(R)-1):
        for j in range(0,sides):
            k0=near((pt(i,j)+pt(i+1,(j+1)))/2)
            for t in((0,0),(1,1),(0,1)),((0,0),(1,0),(1,1)):v+=[pt(i+p,j+q) for p,q in t];nn+=[no(j+q) for p,q in t];e+=[k0]*3
    k0=near(np.array([c[0],c[1]+R[-1][1],z1]));cc=np.array([c[0],c[1],z1])
    for j in range(sides):v+=[pt(len(R)-1,j),pt(len(R)-1,j+1),cc];nn+=[np.array([0,0,1.])]*3;e+=[k0]*3      # the muzzle is closed
    v,nn,e=np.array(v),np.array(nn),np.array(e);w=v.reshape(-1,3,3);b=(np.cross(w[:,1]-w[:,0],w[:,2]-w[:,0])*nn.reshape(-1,3,3).mean(1)).sum(1)<0
    for A in(v,nn,e):A.reshape(len(w),3,-1)[b]=A.reshape(len(w),3,-1)[b][:,::-1].copy()
    print('LEV outline',len(w),'triangles, radius',' '.join(f'{z:.2f}:{r:.3f}' for z,r in R));return v,nn,e
if C.get('l2_barrel_outline') and 'l2' not in C.get('levels',{}) and 'recoil_0_0' in names:
    _D2=np.load(O+'lab_l2.npz');D2={k:_D2[k].copy() for k in _D2.files};_D2.close()
    rb=names.index('recoil_0_0');ri=np.where(bn==rb)[0]
    if len(ri):
        # Use majority texture of recoil_0_0 in L0
        t0=max(set(D['tex'][ri].tolist()),key=lambda z:int((D['tex'][ri]==z).sum()))
        vb,nb,eb=outline_barrel(V,D,F[ri],10,t0)
        keep2=D2['bone']!=rb
        v2=np.concatenate([D2['v'][D2['f'][keep2]].reshape(-1,3),vb])
        n2=np.concatenate([D2['n'][D2['f'][keep2]].reshape(-1,3),nb])
        u2=np.concatenate([D2['uv'][D2['f'][keep2]].reshape(-1,2),eb])
        tx2=np.concatenate([D2['tex'][keep2],np.full(len(vb)//3,t0)])
        b2=np.concatenate([D2['bone'][keep2],np.full(len(vb)//3,rb)])
        K=np.c_[v2,n2,u2].round(5);u,inv=np.unique(K,axis=0,return_inverse=True)
        np.savez(O+'lab_l2.npz',v=u[:,:3],n=u[:,3:6],uv=u[:,6:8],f=inv.ravel().reshape(-1,3),tex=tx2,bone=b2,names=D2['names'],texn=D2['texn'])
        print('LEV l2_barrel_outline',int((~keep2).sum()),'->',len(vb)//3,'total',len(tx2))
for tag,(total,small) in C.get('levels',{}).items():
    bpy.ops.wm.read_factory_settings(use_empty=True);S=bpy.context.scene;keep=[];n0=0
    prot=bool(C.get('protect_plates')) and (tag in C.get('protect_levels',['l0','l1','l2']));kboxes=C.get('keep_boxes',{}).get(tag,[]);dboxes=C.get('drop_boxes',{}).get(tag,[])
    def in_kbox(c, d_val=9.0):
        for b in kboxes:
            if b[0]<=c[0]<=b[1] and b[2]<=c[1]<=b[3] and b[4]<=c[2]<=b[5] and (len(b)<7 or d_val>=b[6]):return True
        return False
    def in_dbox(c):
        for b in dboxes:
            if b[0]<=c[0]<=b[1] and b[2]<=c[1]<=b[3] and b[4]<=c[2]<=b[5]:return True
        return False
    _ext_cache={}
    for q in np.unique(pc):
        i=np.where(pc==q)[0];x=V[F[i]].reshape(-1,3);lo_,hi_=x.min(0),x.max(0);d=float((hi_-lo_).max());cc=(lo_+hi_)/2;bnm=names[bn[i[0]]]
        if drop_trk and bn[i[0]] in trk:continue
        if in_dbox(cc):continue
        if bn[i[0]] in trk or bnm in('antenna_0','antenna_1') or in_kbox(cc,d) or d>=small:
            ar=float(np.linalg.norm(np.cross(V[F[i,1]]-V[F[i,0]],V[F[i,2]]-V[F[i,0]]),axis=1).sum()/2)
            # At L2 under protect_plates, drop tiny non-plate hull/turret brackets (area < 0.04 m^2) so budget goes to intact armor plates
            if prot and tag=='l2' and bnm in('body','turret_0') and ar<0.04 and not in_kbox(cc,d):
                continue
            ext=True
            if prot and bnm in('body','turret_0') and d>=.25 and ar>=.08:
                ext=is_exterior_piece(i)
                _ext_cache[q]=ext
                # Enclosed invisible interior plates can be dropped at l1/l2 to save budget for visible exterior plates
                if not ext and tag in('l1','l2') and not in_kbox(cc,d):
                    continue
            keep.append((q,i,d,ar,cc,ext));n0+=len(i)*(bn[i[0]] not in trk)
    lo,hi=0.,1.;out=None;fixed=sum(len(i) for q,i,d,ar,cc,ext in keep if bn[i[0]] in trk)
    def tube(f,sides,t0):
        """a barrel full of small holes does not reduce: a plain tube along its outline, paint from the nearest corner"""
        k=np.unique(f);x=V[k];c=(x.min(0)+x.max(0))/2;z=x[:,2];cut=np.linspace(z.min(),z.max(),41);rad=np.array([np.quantile(np.hypot(*(x[(z>=a-.02)&(z<=b+.02)][:,:2]-c[:2]).T),.9) if ((z>=a-.02)&(z<=b+.02)).any() else np.nan for a,b in zip(cut[:-1],cut[1:])]);rad=np.where(np.isnan(rad),np.nanmedian(rad),rad);rad=np.where(rad<.6*np.median(rad),np.median(rad),rad);R=[(cut[0],rad[0])]
        for i in range(1,40):
            if abs(rad[i]-rad[i-1])>.008:R+=[(cut[i],rad[i-1]),(cut[i]+.01,rad[i])]
        R.append((cut[-1],rad[-1]));a=np.linspace(0,2*np.pi,sides+1);P=np.array([[(c[0]+q*np.cos(t),c[1]+q*np.sin(t),w) for t in a] for w,q in R]);Q=np.array([[(np.cos(t),np.sin(t),0) for t in a] for _ in R]);v=[];n=[]
        for i in range(len(R)-1):
            for j in range(sides):
                for t in((0,0),(1,1),(0,1)),((0,0),(1,0),(1,1)):v+=[P[i+p,j+q] for p,q in t];n+=[Q[i+p,j+q] for p,q in t]
        for j in range(sides):v+=[(*c[:2],R[-1][0]),P[-1,j],P[-1,j+1]];n+=[(0,0,1)]*3
        v,n=np.array(v,float),np.array(n,float);g=np.cross(v[1::3]-v[::3],v[2::3]-v[::3]);b=(g*n[::3]).sum(1)<0
        for A in(v,n):A.reshape(-1,3,3)[b]=A.reshape(-1,3,3)[b][:,::-1]
        im=bpy.data.images.load(O+'png/'+C['battle']+'_'+str(D['texn'][t0]).split('_')[-1]+'.png',check_existing=True);w,h=im.size;px=np.array(im.pixels[:]).reshape(h,w,4)[...,:3];uv=D['uv'][f].mean(1)%1;col=px[np.clip((uv[:,1]*h).astype(int),0,h-1),np.clip((uv[:,0]*w).astype(int),0,w-1)];W_=V[f];ar=np.linalg.norm(np.cross(W_[:,1]-W_[:,0],W_[:,2]-W_[:,0]),axis=1);big=ar>=np.quantile(ar,.97);e=np.tile(uv[big][np.linalg.norm(col[big]-(col[big]*ar[big,None]).sum(0)/ar[big].sum(),axis=1).argmin()],(len(v),1));return v,n,e      # one colour: of the big faces, the small ones are the insides of the holes
    def outline(f,sides,t0):
        """settings "tube_outline": the same tube, but measured on the faces and not on the corners alone (a long smooth barrel has corners only at its ends, and the gaps took the width of the thick rings), and painted piece by piece with the nearest outer face"""
        x=V[f];ar=np.linalg.norm(np.cross(x[:,1]-x[:,0],x[:,2]-x[:,0]),axis=1)/2;g=np.random.default_rng(0);n=g.choice(len(f),40000,p=ar/ar.sum());a,b=g.random(40000),g.random(40000);m=a+b>1;a[m],b[m]=1-a[m],1-b[m];P=x[n,0]+a[:,None]*(x[n,1]-x[n,0])+b[:,None]*(x[n,2]-x[n,0]);uv=D['uv'][f];U=uv[n,0]+a[:,None]*(uv[n,1]-uv[n,0])+b[:,None]*(uv[n,2]-uv[n,0]);z0,z1=P[:,2].min(),P[:,2].max();mid=np.abs(P[:,2]-(z0+z1)/2)<.3*(z1-z0);c=(P[mid,:2].min(0)+P[mid,:2].max(0))/2
        N=40;cut=np.linspace(z0,z1,N+1);rr=np.hypot(*(P[:,:2]-c).T);an=np.arctan2(P[:,1]-c[1],P[:,0]-c[0]);se=((an+np.pi)/(2*np.pi)*12).astype(int)%12;rad=[]
        for i in range(N):
            q=(P[:,2]>=cut[i])&(P[:,2]<=cut[i+1]);rad.append(np.median([rr[q&(se==s)].max() for s in range(12) if (q&(se==s)).any()]))
        rad=np.array(rad);R=[(cut[0],rad[0])]
        for i in range(1,N):
            if abs(rad[i]-rad[i-1])>.012:R+=[(cut[i],rad[i-1]),(cut[i]+.01,rad[i])]
            elif i%5==0:R.append((cut[i],rad[i]))
        R.append((cut[-1],rad[-1]));t_=np.linspace(0,2*np.pi,sides+1);pt=lambda i,j:np.array([c[0]+R[i][1]*np.cos(t_[j]),c[1]+R[i][1]*np.sin(t_[j]),R[i][0]]);no=lambda j:np.array([np.cos(t_[j]),np.sin(t_[j]),0]);v=[];nn=[];e=[];outer=np.where(rr>.85*rad[np.clip(((P[:,2]-z0)/(z1-z0)*N).astype(int),0,N-1)])[0]
        near=lambda q:U[outer[((P[outer]-q)**2).sum(1).argmin()]]
        for i in range(len(R)-1):
            for j in range(0,sides):
                k0=near((pt(i,j)+pt(i+1,(j+1)))/2)
                for t in((0,0),(1,1),(0,1)),((0,0),(1,0),(1,1)):v+=[pt(i+p,j+q) for p,q in t];nn+=[no(j+q) for p,q in t];e+=[k0]*3
        k0=near(np.array([c[0],c[1]+R[-1][1],z1]));cc=np.array([c[0],c[1],z1])
        for j in range(sides):v+=[pt(len(R)-1,j),pt(len(R)-1,j+1),cc];nn+=[np.array([0,0,1.])]*3;e+=[k0]*3      # the muzzle is closed
        v,nn,e=np.array(v),np.array(nn),np.array(e);w=v.reshape(-1,3,3);b=(np.cross(w[:,1]-w[:,0],w[:,2]-w[:,0])*nn.reshape(-1,3,3).mean(1)).sum(1)<0
        for A in(v,nn,e):A.reshape(len(w),3,-1)[b]=A.reshape(len(w),3,-1)[b][:,::-1].copy()
        print('LEV outline',len(w),'triangles, radius',' '.join(f'{z:.2f}:{r:.3f}' for z,r in R));return v,nn,e
    def eval_dec(V_k, inv, uv_k, tex_i, bnm, is_plate, rr, planar=False):
        me=bpy.data.meshes.new('r');me.from_pydata(V_k.tolist(),[],inv.tolist());u=me.uv_layers.new();u.data.foreach_set('uv',uv_k[inv.ravel()].ravel());[me.materials.append(bpy.data.materials.get(str(t)) or bpy.data.materials.new(str(t))) for t in range(len(D['texn']))];me.polygons.foreach_set('material_index',tex_i.tolist());o=bpy.data.objects.new('r',me);S.collection.objects.link(o)
        bm=bmesh.new();bm.from_mesh(me);bmesh.ops.remove_doubles(bm,verts=bm.verts,dist=.0008);bm.to_mesh(me);bm.free();me.polygons.foreach_set('use_smooth',[True]*len(me.polygons));w=o.modifiers.new('d','DECIMATE')
        if planar:
            w.decimate_type='DISSOLVE';w.angle_limit=math.radians(5.0);w.delimit={'UV','MATERIAL'}
            tmod=o.modifiers.new('t','TRIANGULATE')
        else:
            if is_plate:
                bm2=bmesh.new();bm2.from_mesh(me);bm2.edges.ensure_lookup_table();bm2.verts.ensure_lookup_table()
                lock_vi={v.index for e in bm2.edges if len(e.link_faces)<2 for v in e.verts}
                bm2.free()
                if lock_vi and len(lock_vi)<int(.35*len(me.vertices)):
                    vg=o.vertex_groups.new(name='lock');vg.add(sorted(lock_vi),1.0,'REPLACE');w.vertex_group='lock';w.invert_vertex_group=True;w.vertex_group_factor=1.0
            w.ratio=min(1,max(rr,4/max(4,len(me.polygons))));w.use_collapse_triangulate=True
            if bnm=='recoil_0_0' or C.get('protect_uv'):
                w.delimit={'UV','MATERIAL'}
        dg=bpy.context.evaluated_depsgraph_get();g=bpy.data.meshes.new_from_object(o.evaluated_get(dg));g.set_sharp_from_angle(angle=math.radians(38));g.calc_loop_triangles();vi=np.array([t.vertices for t in g.loop_triangles]).reshape(-1,3)
        res=None
        if len(vi):
            li=np.array([t.loops for t in g.loop_triangles]);co=np.array([v.co for v in g.vertices]);lo_,hi_=V_k.min(0),V_k.max(0);out_=(np.maximum(lo_-co,co-hi_).max(1)>.02).sum();co=np.clip(co,lo_,hi_) if out_ else co
            no=np.array([l.vector for l in g.corner_normals]);uv=np.array([x.uv for x in g.uv_layers[0].data]);tx=np.array([t.material_index for t in g.loop_triangles]);res=(co,vi,no,li,uv,tx)
        bpy.data.objects.remove(o);bpy.data.meshes.remove(g);bpy.data.meshes.remove(me)
        return res
    def corner_ok(V_k, inv, co, vi):
        if len(vi)==0:return False
        sb=BVHTree.FromPolygons(V_k.tolist(),inv.tolist())
        uverts=co[np.unique(vi)]
        return max((lambda x:9. if x[3] is None else x[3])(sb.find_nearest(p)) for p in uverts.tolist())<=.025
    def plate_ok(V_k, inv, co, vi):
        if not corner_ok(V_k, inv, co, vi):return False
        nb=BVHTree.FromPolygons(co.tolist(),vi.tolist())
        tr=V_k[inv];ar_v=np.linalg.norm(np.cross(tr[:,1]-tr[:,0],tr[:,2]-tr[:,0]),axis=1)/2.;at=float(ar_v.sum())
        if at<=1e-9:return True
        g=np.random.default_rng(7);ns=400;ti=g.choice(len(inv),size=ns,p=ar_v/at);a,b=g.random(ns),g.random(ns);fl=a+b>1;a[fl]=1-a[fl];b[fl]=1-b[fl]
        pts=tr[ti,0]+a[:,None]*(tr[ti,1]-tr[ti,0])+b[:,None]*(tr[ti,2]-tr[ti,0])
        ok_cnt=sum((lambda x:9. if x[3] is None else x[3])(nb.find_nearest(p))<=.020 for p in pts.tolist())
        return (ok_cnt/ns)>=.985
    def make(r):
        R=[];wt=isinstance(C.get('tube'),list) and tag in C['tube'];sd=C.get('shell_d',2);wr=C.get('wheel_min_r',{}).get(tag,0);bmr=C.get('bone_min_r',{}).get(tag,{});skip_w=(f'wheels_{tag}' in C)
        if wt and 'recoil_0_0' in names:
            rb=names.index('recoil_0_0');ri=np.where(bn==rb)[0]
            if len(ri):
                t0=max(set(D['tex'][ri].tolist()),key=lambda z:int((D['tex'][ri]==z).sum()))
                tsides=int(C.get('tube_sides',{}).get(tag,(12,10)[tag=='l2']))
                v,n,e=(outline if C.get('tube_outline') else tube)(F[ri],tsides,t0);R.append((v,n,e,np.full(len(v)//3,t0),np.full(len(v)//3,rb)))
        for q,i,d,ar,cc,ext in keep:
            f=F[i];bnm=names[bn[i[0]]]
            if wt and bnm=='recoil_0_0':continue
            isw=len(bnm)==5 and bnm[:2] in('LR','RR') and bnm[2:].isdigit()
            if skip_w and isw:continue
            if bnm=='recoil_0_0' and len(f)>1000 and C.get('tube') is True:v,n,e=tube(f,(12,8)[tag=='l2'],D['tex'][i[0]]);R.append((v,n,e,np.full(len(v)//3,D['tex'][i[0]]),np.full(len(v)//3,bn[i[0]])));continue
            is_plate=prot and ext and bnm in('body','turret_0','weapon_0_1_2') and d>=.23 and ar>=.065
            is_lean=is_plate and (len(f)<=120 or ar/max(1,len(f))>=.005)
            keep_whole=(bn[i[0]] in trk) or (bnm in('antenna_0','antenna_1')) or in_kbox(cc,d) or (len(f)*r<4 and len(f)<12)
            if is_lean and (tag=='l0' or (tag=='l1' and len(f)<=44) or (tag=='l2' and len(f)<=28)):
                keep_whole=True
            if keep_whole:R.append((V[f].reshape(-1,3),D['n'][f].reshape(-1,3),D['uv'][f].reshape(-1,2),D['tex'][i],bn[i]));continue
            k,inv=np.unique(f,return_inverse=True);inv=inv.reshape(-1,3);V_k=V[k];uv_k=D['uv'][k]
            if is_plate:
                chosen=None
                if is_lean and tag!='l0':
                    # Try planar dissolve first, then gentle collapse if still heavy at l2, always guarded by plate_ok
                    res=eval_dec(V_k,inv,uv_k,D['tex'][i],bnm,True,1.0,planar=True)
                    if res and plate_ok(V_k,inv,res[0],res[1]):
                        chosen=res
                    if tag=='l2' and (chosen is None or len(chosen[1])>max(24,int(len(f)*max(r*2.5,.30)))):
                        for cand in (max(r*1.8,.18), max(r*3.0,.35), .55, .75):
                            if cand>=.95:break
                            res2=eval_dec(V_k,inv,uv_k,D['tex'][i],bnm,True,cand,planar=False)
                            if res2 and plate_ok(V_k,inv,res2[0],res2[1]):
                                if chosen is None or len(res2[1])<len(chosen[1]):
                                    chosen=res2
                                break
                else:
                    rr=max(r,C.get('plate_min_r',{}).get(tag,.10 if tag=='l0' else (.06 if tag=='l1' else .04)))
                    for cand in (rr, min(1.0,max(rr*1.8,.14)), min(1.0,max(rr*3.0,.25)), .42, .62, .80):
                        if cand>=.95:break
                        res=eval_dec(V_k,inv,uv_k,D['tex'][i],bnm,True,cand,planar=False)
                        if res and plate_ok(V_k,inv,res[0],res[1]):
                            chosen=res;break
                if chosen:
                    co,vi,no,li,uv,tx=chosen;R.append((co[vi].reshape(-1,3),no[li].reshape(-1,3),uv[li].reshape(-1,2),tx,np.full(len(vi),bn[i[0]])))
                else:
                    R.append((V[f].reshape(-1,3),D['n'][f].reshape(-1,3),D['uv'][f].reshape(-1,2),D['tex'][i],bn[i]))
                continue
            rr=max(r,bmr.get(bnm,0),wr) if isw else max(r,bmr.get(bnm,0)) if d<sd else max(r,bmr.get(bnm,0),C.get('shell',.6))
            res=eval_dec(V_k,inv,uv_k,D['tex'][i],bnm,False,rr,planar=False)
            if prot and bnm in('body','turret_0') and res and not corner_ok(V_k,inv,res[0],res[1]):
                chosen=None
                for cand in (min(1.0,max(rr*2.5,.35)), .65):
                    res2=eval_dec(V_k,inv,uv_k,D['tex'][i],bnm,False,cand,planar=False)
                    if res2 and corner_ok(V_k,inv,res2[0],res2[1]):
                        chosen=res2;break
                res=chosen
                if res is None:
                    R.append((V[f].reshape(-1,3),D['n'][f].reshape(-1,3),D['uv'][f].reshape(-1,2),D['tex'][i],bn[i]));continue
            if res:
                co,vi,no,li,uv,tx=res;R.append((co[vi].reshape(-1,3),no[li].reshape(-1,3),uv[li].reshape(-1,2),tx,np.full(len(vi),bn[i[0]])))
        return R
    w_est=(sum(1 for nm in names if len(nm)==5 and nm[:2] in('LR','RR') and nm[2:].isdigit())*8*int(C[f'wheels_{tag}'])) if (f'wheels_{tag}' in C) else 0
    if f'wheels_{tag}' in C:
        n0=sum(len(i) for q,i,d,ar,cc,ext in keep if bn[i[0]] not in trk and not (len(names[bn[i[0]]])==5 and names[bn[i[0]]][:2] in('LR','RR') and names[bn[i[0]]][2:].isdigit()))
    r=min(1,max(.01,(total-fixed-w_est)/max(1,n0)))
    ceil_lim=C.get('ceilings',{}).get(tag,0)
    for _ in range(8):
        R=make(r);n=sum(len(x[3]) for x in R)+w_est;print('LEV',tag,'ratio',round(r,3),'pieces',len(keep),'triangles',n,'(w_est',w_est,')')
        if (not ceil_lim or n<=ceil_lim) and abs(n-total)<.05*total:break
        tgt=min(total,int(ceil_lim*.97)) if (ceil_lim and n>ceil_lim) else total
        r=min(1.0,max(.005,r*(tgt/max(1,n))**1.3))
    v,nn,uv,tx,b=[np.concatenate([x[j] for x in R]) for j in range(5)];K=np.c_[v,nn,uv].round(5);u,inv=np.unique(K,axis=0,return_inverse=True);np.savez(O+f'lab_{tag}.npz',v=u[:,:3],n=u[:,3:6],uv=u[:,6:8],f=inv.ravel().reshape(-1,3),tex=tx,bone=b,names=D['names'],texn=D['texn'])
print('LEV DONE')
