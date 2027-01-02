"""blender -b --python levels.py -- TANK : only for a tank whose levels 1 and 2 of today are torn (settings "levels"): new ones out of level 0, welded first, every loose piece reduced on its own, the small ones left out. Overwrites TANK/lab_l1.npz and lab_l2.npz"""
import sys,os,math;sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from rc import *
C,O,IN=tank(args[0]);_D=np.load(O+'lab_l0.npz');D={k:_D[k].copy() for k in _D.files};_D.close();names=[str(x) for x in D['names']];F=D['f'];V=D['v'];pc=pieces(V,F);bn=D['bone'];trk=[i for i,n in enumerate(names) if n.endswith('_Track')];drop_trk='links' in C
for tag,(total,small) in C['levels'].items():
    bpy.ops.wm.read_factory_settings(use_empty=True);S=bpy.context.scene;keep=[];n0=0
    for q in np.unique(pc):
        i=np.where(pc==q)[0];x=V[F[i]].reshape(-1,3);d=np.ptp(x,axis=0).max()
        if drop_trk and bn[i[0]] in trk:continue
        if bn[i[0]] in trk or d>=small:keep.append((q,i,d));n0+=len(i)*(bn[i[0]] not in trk)
    lo,hi=0.,1.;out=None;fixed=sum(len(i) for q,i,d in keep if bn[i[0]] in trk)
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
    def make(r):
        R=[]
        for q,i,d in keep:
            f=F[i]
            if names[bn[i[0]]]=='recoil_0_0' and len(f)>1000 and C.get('tube'):v,n,e=tube(f,(12,8)[tag=='l2'],D['tex'][i[0]]);R.append((v,n,e,np.full(len(v)//3,D['tex'][i[0]]),np.full(len(v)//3,bn[i[0]])));continue
            if bn[i[0]] in trk or len(f)*r<4 and len(f)<12:R.append((V[f].reshape(-1,3),D['n'][f].reshape(-1,3),D['uv'][f].reshape(-1,2),D['tex'][i],bn[i]));continue
            k,inv=np.unique(f,return_inverse=True);inv=inv.reshape(-1,3);me=bpy.data.meshes.new('r');me.from_pydata(V[k].tolist(),[],inv.tolist());u=me.uv_layers.new();u.data.foreach_set('uv',D['uv'][k][inv.ravel()].ravel());[me.materials.append(bpy.data.materials.get(str(t)) or bpy.data.materials.new(str(t))) for t in range(len(D['texn']))];me.polygons.foreach_set('material_index',D['tex'][i].tolist());o=bpy.data.objects.new('r',me);S.collection.objects.link(o)
            bm=bmesh.new();bm.from_mesh(me);bmesh.ops.remove_doubles(bm,verts=bm.verts,dist=.0008);bm.to_mesh(me);bm.free();me.polygons.foreach_set('use_smooth',[True]*len(me.polygons));w=o.modifiers.new('d','DECIMATE');w.ratio=min(1,max(r if d<2 else max(r,C.get('shell',.6)),8/max(8,len(me.polygons))));w.use_collapse_triangulate=True;dg=bpy.context.evaluated_depsgraph_get();g=bpy.data.meshes.new_from_object(o.evaluated_get(dg));g.set_sharp_from_angle(angle=math.radians(38));g.calc_loop_triangles();vi=np.array([t.vertices for t in g.loop_triangles]).reshape(-1,3)
            if len(vi):li=np.array([t.loops for t in g.loop_triangles]);co=np.array([v.co for v in g.vertices]);no=np.array([l.vector for l in g.corner_normals]);uv=np.array([x.uv for x in g.uv_layers[0].data]);tx=np.array([t.material_index for t in g.loop_triangles]);R.append((co[vi].reshape(-1,3),no[li].reshape(-1,3),uv[li].reshape(-1,2),tx,np.full(len(vi),bn[i[0]])))
            bpy.data.objects.remove(o);bpy.data.meshes.remove(g);bpy.data.meshes.remove(me)
        return R
    r=min(1,(total-fixed)/n0)
    for _ in range(4):
        R=make(r);n=sum(len(x[3]) for x in R);print('LEV',tag,'ratio',round(r,3),'pieces',len(keep),'triangles',n)
        if abs(n-total)<.06*total:break
        r=max(.01,r*(total/n)**1.3)
    v,nn,uv,tx,b=[np.concatenate([x[j] for x in R]) for j in range(5)];K=np.c_[v,nn,uv].round(5);u,inv=np.unique(K,axis=0,return_inverse=True);np.savez(O+f'lab_{tag}.npz',v=u[:,:3],n=u[:,3:6],uv=u[:,6:8],f=inv.ravel().reshape(-1,3),tex=tx,bone=b,names=D['names'],texn=D['texn'])
print('LEV DONE')
