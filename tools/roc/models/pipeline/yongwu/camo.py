"""blender -b yw_v8.blend -P camo.py -- OUT.blend
Yongwu v14 = v8 with the turret, roof sight and gun in the ROC M60A3 TTS woodland camo (Tim Gery 11 Dec 07:2x #roc: "Should I repaint the
turret in M60A3 camo? yes"). Colours: the three paint clusters of the M60A3 hull albedo (M60A3_body1_BaseColor). Pattern: 3D fbm noise blobs in
model space, so patches run across UV seams and parts; each repainted texel keeps its own shading relative to the old paint colour. Texels that
are not paint (glass, black rubber, bolts far from the paint colour) keep their colour. The RWS (graphite) is not repainted. Repainted sheets
are new images (FA_ROC_YONGWU_*); the Cheetah's own sheets are not changed."""
import bpy,sys,os,numpy as np
OUT=sys.argv[sys.argv.index('--')+1]
SIZE=float(os.environ.get('SIZE',1.1));RAD=26
OBJS=('CM105_D2_Turret_b','CM105_D2_Sight_b','CM105_D2_Barrel_b')
def px(img):
    a=np.empty(img.size[0]*img.size[1]*4,np.float32);img.pixels.foreach_get(a);return a.reshape(img.size[1],img.size[0],4)
lum=lambda c:c[...,0]*0.3+c[...,1]*0.59+c[...,2]*0.11
def kmeans(x,k,it=25,seed=1):
    c=x[np.random.default_rng(seed).choice(len(x),k,replace=False)]
    for _ in range(it):
        l=((x[:,None]-c[None])**2).sum(-1).argmin(1);c=np.array([x[l==j].mean(0) if (l==j).any() else c[j] for j in range(k)])
    return c,np.bincount(l,minlength=k)/len(l)
# 1. M60A3 paint colours (sRGB 0-255)
body=px(bpy.data.images['M60A3_body1_BaseColor'])[::4,::4,:3].reshape(-1,3)*255
c,share=kmeans(body[np.random.default_rng(0).choice(len(body),60000)],8)
def pick(f):return c[np.argmax([f(x)+3*s for x,s in zip(c,share)])]
GREEN=pick(lambda x:x[1]-max(x[0],x[2]));BROWN=pick(lambda x:min(x[0]-x[1],x[0]-x[2]));SLATE=pick(lambda x:(x[2]-x[0])-0.3*lum(x))
COL=np.array([GREEN,BROWN,SLATE])
print('M60A3 clusters',[(x.round().tolist(),round(s,3)) for x,s in zip(c,share)]);print('paint green/brown/slate',COL.round().tolist())
# shares of the three colours on the hull albedo (nearest of the three, paint texels only)
d=np.linalg.norm(body[:,None]-COL[None],axis=-1);near=d.min(1)<40;sh=np.bincount(d.argmin(1)[near],minlength=3)/near.sum()
COVER=[sh[1]/(sh[1]+sh[0]+sh[2]),sh[2]/(sh[0]+sh[2])]   # brown first over everything, then slate over what is left
print('hull shares g/b/s',sh.round(3).tolist(),'cover',np.round(COVER,3).tolist())
# 2. 3D value-noise fbm
rng=np.random.default_rng(7);PERM=rng.permutation(4096);VAL=rng.random(4096)
def vnoise(p):
    i=np.floor(p).astype(np.int64);f=p-i;f=f*f*(3-2*f);out=0
    for dx in(0,1):
        for dy in(0,1):
            for dz in(0,1):
                h=PERM[(PERM[(PERM[(i[:,0]+dx)&4095]+i[:,1]+dy)&4095]+i[:,2]+dz)&4095]
                w=(f[:,0] if dx else 1-f[:,0])*(f[:,1] if dy else 1-f[:,1])*(f[:,2] if dz else 1-f[:,2]);out=out+w*VAL[h]
    return out
def fbm(p,seed):
    p=p+seed*17.3;return vnoise(p)*0.6+vnoise(p*2.03+5.1)*0.28+vnoise(p*4.1+9.7)*0.12
smp=np.random.default_rng(4).uniform([-2,-5,0],[2,4,3],(200000,3))/SIZE
TH=[np.quantile(fbm(smp,k*3+1),1-cv) for k,cv in enumerate(COVER)]
def paint(P):
    q=P/SIZE;col=np.empty((len(q),3));col[:]=COL[0]
    for k in range(2):
        m=(col==COL[0]).all(1)&(fbm(q,k*3+1)>TH[k]);col[m]=COL[k+1]
    return col
# 3. which base-colour images the turret, sight and gun use, and their triangles (uv, world position)
def basecolor(m):
    if not m or not m.use_nodes:return None
    for n in m.node_tree.nodes:
        if n.type=='BSDF_PRINCIPLED':
            l=n.inputs['Base Color'].links
            if l and l[0].from_node.type=='TEX_IMAGE':return l[0].from_node
    return None
tris={}
for on in [n for n in OBJS if n in bpy.data.objects]:
    o=bpy.data.objects[on];me=o.data;me.calc_loop_triangles();uv=me.uv_layers.active.data;mw=o.matrix_world
    for t in me.loop_triangles:
        n=basecolor(me.materials[t.material_index]) if t.material_index<len(me.materials) else None
        if n is None or n.image is None:continue
        tris.setdefault(n.image.name,[]).append(([tuple(uv[l].uv) for l in t.loops],[tuple(mw@me.vertices[v].co) for v in t.vertices]))
newimg={}
for name,tl in tris.items():
    img=bpy.data.images[name];W,H=img.size;a=px(img);P=np.full((H,W,3),np.nan,np.float32)
    for uvs,ps in tl:
        u=np.array(uvs)*[W,H]-0.5;ps=np.array(ps)
        x0,y0=np.floor(u.min(0)).astype(int);x1,y1=np.ceil(u.max(0)).astype(int);x0=max(x0,0);y0=max(y0,0);x1=min(x1,W-1);y1=min(y1,H-1)
        if x1<x0 or y1<y0:continue
        X,Y=np.meshgrid(np.arange(x0,x1+1),np.arange(y0,y1+1));(ax,ay),(bx,by),(cx,cy)=u
        den=(by-cy)*(ax-cx)+(cx-bx)*(ay-cy)
        if abs(den)<1e-12:continue
        l0=((by-cy)*(X-cx)+(cx-bx)*(Y-cy))/den;l1=((cy-ay)*(X-cx)+(ax-cx)*(Y-cy))/den;l2=1-l0-l1;e=-0.6/max(1,np.sqrt(abs(den)))
        ins=(l0>=e)&(l1>=e)&(l2>=e)
        if ins.any():P[Y[ins],X[ins]]=(l0[ins,None]*ps[0]+l1[ins,None]*ps[1]+l2[ins,None]*ps[2])
    used=~np.isnan(P[...,0])
    for _ in range(3):   # bleed 3 px so island edges do not keep a line of old paint
        for dy,dx in((0,1),(0,-1),(1,0),(-1,0)):
            s=np.roll(P,(dy,dx),(0,1));m=np.isnan(P[...,0])&~np.isnan(s[...,0]);P[m]=s[m]
    used2=~np.isnan(P[...,0]);c=a[...,:3]*255
    x=c[used];k,share=kmeans(x[np.random.default_rng(1).choice(len(x),min(len(x),40000),replace=False)],6)
    OLD=k[(share>0.06)&(lum(k)>35)];REF=k[share.argmax()]   # dark clusters (bore, rubber) keep their colour
    near=np.linalg.norm(c[...,None,:]-OLD[None,None],axis=-1).min(-1)<RAD;mask=near&used2
    shade=np.clip(lum(c)/max(lum(REF),1),0.55,1.25)
    col=np.zeros_like(c);col[used2]=paint(P[used2].astype(float))
    new=np.where(mask[...,None],np.clip(col*shade[...,None],0,255),c)/255
    out=np.dstack([new,a[...,3:]]).astype(np.float32)
    ni=bpy.data.images.new('FA_ROC_YONGWU_'+name.replace('@','_'),W,H,alpha=True);ni.pixels.foreach_set(out.ravel());ni.pack();newimg[name]=ni
    print('%s %dx%d tris %d texels used %.1f%% repainted %.1f%% of them, paint clusters %s'%(name,W,H,len(tl),100*used.mean(),100*mask.sum()/max(used2.sum(),1),OLD.round().tolist()))
# 4. own copies of the materials on these objects, pointing at the repainted sheets
for on in [n for n in OBJS if n in bpy.data.objects]:
    me=bpy.data.objects[on].data
    for i,m in enumerate(me.materials):
        n=basecolor(m)
        if n is None or n.image is None or n.image.name not in newimg:continue
        nm=m.copy();nm.name='YW_'+m.name;basecolor(nm).image=newimg[n.image.name];me.materials[i]=nm
bpy.ops.wm.save_as_mainfile(filepath=OUT);print('SAVED',OUT)
