"""ROC aircraft liveries on vanilla atlases (random23333 in #roc, 13 Dec 2026).
usage: paint.py SPEC.json  -> writes spec['out'] (RGBA PNG, vanilla alpha kept) and spec['out'] + '.report.json'

Unity model space: z = length (nose +z), y = up, x = starboard. Views: L = port side seen from -x (nose left), R = starboard side seen
from +x (nose right), T = from above (nose up), B = from below (nose up, port on the right).
1. Recolour: texels near the vanilla paint colour take the new colour times their vanilla brightness ratio (keeps panel lines, dirt, AO).
2. Erase: inside 3D boxes the ratio is replaced by its smoothed value, so the vanilla US markings disappear.
3. Decals: projected along the view onto the visible surface only (depth test); text is drawn per side, so digits and characters read
   left to right on both sides. A decal texel that the other side's triangles also use (mirrored UVs) is counted and reported."""
import sys,json,os,math,numpy as np
from PIL import Image,ImageDraw,ImageFont,ImageFilter
H=os.path.dirname(os.path.abspath(__file__))+'/..'
CJK='/nix/store/02m1nildcklbx1zpiaxy0cncp202r1d9-noto-fonts-cjk-sans-2.004/share/fonts/opentype/noto-cjk/NotoSansCJK-VF.otf.ttc'
def hexc(h):h=h.lstrip('#');return np.array([int(h[i:i+2],16) for i in (0,2,4)],float)/255
def font(px,cjk=False,bold=True):
    if cjk:
        for idx in range(10):
            f=ImageFont.truetype(CJK,px,index=idx)
            if 'TC' in ' '.join(f.getname()):
                try:f.set_variation_by_name('Bold')
                except Exception:pass
                return f
    f=ImageFont.truetype(CJK,px,index=0)
    try:f.set_variation_by_name('Bold' if bold else 'Medium')
    except Exception:pass
    return f
# ---------- decal art (RGBA, top row first) ----------
SERIF='/nix/store/i0q0cxpjs9j3xc0qx3xiasl6rw50sk55-noto-fonts-cjk-serif-2.003/share/fonts/opentype/noto-cjk/NotoSerifCJK-VF.otf.ttc'
def font_file(path,px,want=None):
    for idx in range(10):
        try:f=ImageFont.truetype(path,px,index=idx)
        except Exception:break
        if want is None or want in ' '.join(f.getname()):return f
    return ImageFont.truetype(path,px)
def art_text(s,color,cjk=False,px=256,squeeze=1.0,bold=True,weight=None,fontfile=None,vref=None):
    if fontfile and '#' in fontfile:fp,want=fontfile.split('#',1)
    else:fp,want=fontfile,None
    if fp and not fp.startswith('/') and fp!='serif-tc':fp=H+'/'+fp
    f=(font_file(SERIF,px,'TC') if fp=='serif-tc' else font_file(fp,px,want)) if fontfile else font(px,cjk,bold)
    if weight:
        try:f.set_variation_by_name(weight)
        except Exception:pass
    im=Image.new('RGBA',(px*len(s)*2,px*2),(0,0,0,0));d=ImageDraw.Draw(im);d.text((px//2,px//2),s,font=f,fill=tuple(int(c*255) for c in color)+(255,))
    bb=im.getbbox()
    if vref:   # shared vertical box: crop top/bottom to the ink box of the reference string, so characters drawn separately share one baseline and scale
        rf=Image.new('L',(px*len(vref)*2,px*2),0);ImageDraw.Draw(rf).text((px//2,px//2),vref,font=f,fill=255);rb=rf.getbbox();bb=(bb[0],rb[1],bb[2],rb[3])
    im=im.crop(bb)
    if squeeze!=1.0:im=im.resize((max(1,int(im.width*squeeze)),im.height),Image.LANCZOS)
    return im
def art_sun(px,disc,sun,ring=None):
    """Blue Sky White Sun: disc colour, 12-ray sun, ring of disc colour between rays and the sun's centre disc."""
    S=px*4;im=Image.new('RGBA',(S,S),(0,0,0,0));d=ImageDraw.Draw(im);c=S/2;R=S/2-2
    col=lambda x:tuple(int(v*255) for v in x)+(255,)
    if disc is not None:d.ellipse([c-R,c-R,c+R,c+R],fill=col(disc))
    ro,ri=R*0.80,R*0.48
    pts=[]
    for k in range(24):
        a=math.pi/2+k*math.pi/12;r=ro if k%2==0 else ri;pts.append((c+r*math.cos(a),c-r*math.sin(a)))
    d.polygon(pts,fill=col(sun))
    rr=R*0.455;d.ellipse([c-rr,c-rr,c+rr,c+rr],fill=col(ring if ring is not None else disc))
    rs=R*0.40;d.ellipse([c-rs,c-rs,c+rs,c+rs],fill=col(sun))
    return im.resize((px,px),Image.LANCZOS)
def art_badge(px,gold,dark):
    """Simplified ROC Army Aviation badge: gold laurel wreath, gold wings and a gold star on a dark disc (placeholder art, not the official emblem)."""
    S=px*4;im=Image.new('RGBA',(S,S),(0,0,0,0));d=ImageDraw.Draw(im);c=S/2;R=S/2-8
    g=tuple(int(v*255) for v in gold)+(255,);k=tuple(int(v*255) for v in dark)+(255,)
    for sgn in (-1,1):
        for i in range(9):
            a=math.radians(-80+i*18);x=c+sgn*R*0.80*math.cos(a);y=c-R*0.80*math.sin(a)
            leaf=Image.new('RGBA',(int(R*0.36),int(R*0.16)),(0,0,0,0));ImageDraw.Draw(leaf).ellipse([0,0,leaf.width-1,leaf.height-1],fill=g)
            leaf=leaf.rotate(math.degrees(a)*sgn+90*sgn,expand=True);im.alpha_composite(leaf,(int(x-leaf.width/2),int(y-leaf.height/2)))
    d.polygon([(c-R*0.70,c-R*0.22),(c-R*0.18,c+R*0.02),(c-R*0.18,c-R*0.10)],fill=g);d.polygon([(c+R*0.70,c-R*0.22),(c+R*0.18,c+R*0.02),(c+R*0.18,c-R*0.10)],fill=g)
    d.ellipse([c-R*0.26,c-R*0.30,c+R*0.26,c+R*0.22],fill=g);d.ellipse([c-R*0.20,c-R*0.24,c+R*0.20,c+R*0.16],fill=k)
    pts=[]
    for i in range(10):
        a=math.pi/2+i*math.pi/5;r=R*0.15 if i%2==0 else R*0.06;pts.append((c+r*math.cos(a),c-R*0.04-r*math.sin(a)))
    d.polygon(pts,fill=g)
    return im.resize((px,px),Image.LANCZOS)
def art_badge2(px,gold,white):
    """ROC Army Aviation pylon badge (CH-47SD photo): small roundel on top, gold laurel wreath, crossed white weapons. Simplified art."""
    S=px*4;im=Image.new('RGBA',(S,S),(0,0,0,0));d=ImageDraw.Draw(im);c=S/2;R=S/2-8
    g=tuple(int(v*255) for v in gold)+(255,);wt=tuple(int(v*255) for v in white)+(255,)
    for sgn in (-1,1):
        for i in range(8):
            a=math.radians(-75+i*17);x=c+sgn*R*0.72*math.cos(a);y=c+R*0.12-R*0.62*math.sin(a)
            leaf=Image.new('RGBA',(int(R*0.34),int(R*0.15)),(0,0,0,0));ImageDraw.Draw(leaf).ellipse([0,0,leaf.width-1,leaf.height-1],fill=g)
            leaf=leaf.rotate(math.degrees(a)*sgn+90*sgn,expand=True);im.alpha_composite(leaf,(int(x-leaf.width/2),int(y-leaf.height/2)))
    for sgn in (-1,1):
        d.line([(c-sgn*R*0.55,c+R*0.55),(c+sgn*R*0.45,c-R*0.05)],fill=wt,width=int(R*0.09))
        d.polygon([(c+sgn*R*0.45,c-R*0.05),(c+sgn*R*0.58,c-R*0.17),(c+sgn*R*0.38,c-R*0.12)],fill=wt)
    sun=art_sun(int(R*0.62),np.array([0x2D,0x3F,0x6A])/255,white);im.alpha_composite(sun,(int(c-sun.width/2),int(c-R*0.92)))
    return im.resize((px,px),Image.LANCZOS)
def art_checker(cols,rows,a,b,px=24):
    im=Image.new('RGBA',(cols*px,rows*px));d=ImageDraw.Draw(im)
    for i in range(cols):
        for j in range(rows):d.rectangle([i*px,j*px,i*px+px-1,j*px+px-1],fill=tuple(int(v*255) for v in (a if (i+j)%2==0 else b))+(255,))
    return im
def art_crop(path,box,bg,tol=0.10,soft=0.06,drop_dark=0):
    """Cut a marking out of an existing atlas: alpha from colour distance to the background colour."""
    im=Image.open(H+'/'+path).convert('RGB').crop(box);a=np.asarray(im).astype(float)/255
    dist=np.linalg.norm(a-np.array(bg),axis=2);al=np.clip((dist-tol)/soft,0,1)
    if drop_dark:al*=np.clip((a.max(2)-drop_dark)/0.05,0,1)
    return Image.fromarray(np.dstack([a*255,al*255]).astype(np.uint8),'RGBA')
def make_art(d):
    t=d['art']
    if t=='text':return art_text(d['text'],hexc(d['color']),cjk=d.get('cjk',False),squeeze=d.get('squeeze',1.0),bold=d.get('bold',True),weight=d.get('weight'),fontfile=d.get('font'),vref=d.get('vref'))
    if t=='checker':return art_checker(d['cols'],d.get('rows',2),hexc(d['a']),hexc(d['b']))
    if t=='sun':return art_sun(512,hexc(d['disc']) if d.get('disc') else None,hexc(d['sun']),hexc(d['ring']) if d.get('ring') else None)
    if t=='badge2':return art_badge2(512,hexc(d.get('gold','#B8903A')),hexc(d.get('white','#E8EAEC')))
    if t=='badge':return art_badge(512,hexc(d.get('gold','#B8903A')),hexc(d.get('dark','#2A2E28')))
    if t=='crop':return art_crop(d['src'],d['box'],hexc(d['bg']),d.get('tol',0.10),d.get('soft',0.06),d.get('drop_dark',0))
    raise ValueError(t)
# ---------- geometry ----------
VIEW={'L':(np.array([-1.,0,0]),2,1,-1),'R':(np.array([1.,0,0]),2,1,1),'T':(np.array([0,1.,0]),0,2,1),'B':(np.array([0,-1.,0]),0,2,-1)}
def proj(view,P):
    """-> (a,b,depth): a = image right, b = image up, depth = distance toward the viewer (bigger = closer)."""
    dv,ia,ib,sgn=VIEW[view]
    if view=='L':return -P[...,2],P[...,1],-P[...,0]
    if view=='R':return P[...,2],P[...,1],P[...,0]
    if view=='T':return P[...,0],P[...,2],P[...,1]
    if view=='B':return -P[...,0],P[...,2],-P[...,1]
def raster_uv(UV,F,tris,S):
    """Yield (tri, rows, cols, w0,w1,w2) for texel centres inside each triangle in UV space (v up -> row = (1-v)*S)."""
    P=np.stack([UV[...,0]*S,(1-UV[...,1])*S],-1)
    for t in tris:
        p=P[F[t]];lo=np.floor(p.min(0)).astype(int);hi=np.ceil(p.max(0)).astype(int)
        if (hi-lo).max()>S//2 or (hi-lo).min()<0:continue
        xs=np.arange(lo[0],hi[0]+1)+0.5;ys=np.arange(lo[1],hi[1]+1)+0.5;X,Y=np.meshgrid(xs,ys)
        (x0,y0),(x1,y1),(x2,y2)=p;den=(y1-y2)*(x0-x2)+(x2-x1)*(y0-y2)
        if abs(den)<1e-12:continue
        w0=((y1-y2)*(X-x2)+(x2-x1)*(Y-y2))/den;w1=((y2-y0)*(X-x2)+(x0-x2)*(Y-y2))/den;w2=1-w0-w1
        m=(w0>=-0.02)&(w1>=-0.02)&(w2>=-0.02)
        if not m.any():continue
        r=(Y[m]-0.5).astype(int)%S;c=(X[m]-0.5).astype(int)%S
        yield t,r,c,w0[m],w1[m],w2[m]
def depth_map(V,F,view,box,res):
    """Max depth (closest surface) on a grid over the decal box, rasterised from triangle samples."""
    a0,a1,b0,b1=box;na=int((a1-a0)/res)+1;nb=int((b1-b0)/res)+1;D=np.full((nb,na),-1e9)
    a,b,dp=proj(view,V);A=a[F];Bv=b[F];Dp=dp[F]
    sel=np.where((A.max(1)>=a0)&(A.min(1)<=a1)&(Bv.max(1)>=b0)&(Bv.min(1)<=b1))[0]
    for t in sel:
        pa,pb,pd=A[t],Bv[t],Dp[t]
        i0=max(0,int((pa.min()-a0)/res));i1=min(na-1,int((pa.max()-a0)/res)+1);j0=max(0,int((pb.min()-b0)/res));j1=min(nb-1,int((pb.max()-b0)/res)+1)
        if i1<i0 or j1<j0:continue
        X,Y=np.meshgrid(a0+np.arange(i0,i1+1)*res,b0+np.arange(j0,j1+1)*res)
        den=(pb[1]-pb[2])*(pa[0]-pa[2])+(pa[2]-pa[1])*(pb[0]-pb[2])
        if abs(den)<1e-14:continue
        w0=((pb[1]-pb[2])*(X-pa[2])+(pa[2]-pa[1])*(Y-pb[2]))/den;w1=((pb[2]-pb[0])*(X-pa[2])+(pa[0]-pa[2])*(Y-pb[2]))/den;w2=1-w0-w1
        m=(w0>=0)&(w1>=0)&(w2>=0);z=w0*pd[0]+w1*pd[1]+w2*pd[2]
        sub=D[j0:j1+1,i0:i1+1];sub[m]=np.maximum(sub[m],z[m])
    return D
def _box(a,r):
    for ax in (0,1):
        c=np.cumsum(np.pad(a,[(r+1,r) if i==ax else (0,0) for i in (0,1)],mode='edge'),axis=ax)
        a=(np.take(c,range(2*r+1,c.shape[ax]),axis=ax)-np.take(c,range(0,c.shape[ax]-2*r-1),axis=ax))/(2*r+1)
    return a
def blur_masked(x,m,r):
    def g(a):
        r3=max(1,int(r/1.7))
        for _ in range(3):a=_box(a,r3)
        return a
    num=g(x*m);den=g(m.astype(np.float64));return num/np.maximum(den,1e-6),den
def main(spec):
    sp=json.load(open(spec));M=np.load(H+'/'+sp['mesh']);V=M['V'].astype(float);F=M['F'];UV=M['UV'].astype(float)
    src=Image.open(H+'/'+sp['atlas']).convert('RGBA');S=src.width;A=np.asarray(src).astype(float)/255;rgb=A[...,:3].copy();alpha=A[...,3]
    a,b,c=V[F[:,0]],V[F[:,1]],V[F[:,2]];FN=np.cross(b-a,c-a);FN/=np.maximum(np.linalg.norm(FN,axis=1),1e-12)[:,None]
    # texel -> triangle (LOD0) map, for normals/positions of texels
    T=np.full((S,S),-1,np.int32);BW=np.zeros((S,S,3),np.float32)
    for t,r,cc,w0,w1,w2 in raster_uv(UV,F,range(len(F)),S):T[r,cc]=t;BW[r,cc,0]=w0;BW[r,cc,1]=w1;BW[r,cc,2]=w2
    cov=T>=0;Pt=np.zeros((S,S,3));tt=T[cov];Pt[cov]=(BW[cov][:,0:1]*V[F[tt,0]]+BW[cov][:,1:2]*V[F[tt,1]]+BW[cov][:,2:3]*V[F[tt,2]])
    Nt=np.zeros((S,S,3));Nt[cov]=FN[tt]
    lum=rgb@np.array([0.299,0.587,0.114])
    ref=hexc(sp['ref']) if 'ref' in sp else None
    if ref is None:   # median of texels in ref boxes
        sel=np.zeros((S,S),bool)
        for bx in sp['ref_boxes']:
            x0,x1,y0,y1,z0,z1=bx;p=Pt;sel|=cov&(p[...,0]>=x0)&(p[...,0]<=x1)&(p[...,1]>=y0)&(p[...,1]<=y1)&(p[...,2]>=z0)&(p[...,2]<=z1)
        ref=np.median(rgb[sel],0)
    rl=float(ref@np.array([0.299,0.587,0.114]));chref=ref/max(rl,1e-4)
    ch=rgb/np.maximum(lum,1e-4)[...,None];cd=np.linalg.norm(ch-chref,axis=2)
    tol=sp.get('chroma_tol',0.18);w=np.clip(1-cd/tol,0,1)*np.clip((lum/rl-0.18)/0.12,0,1)*np.clip((sp.get('lum_hi',2.3)-lum/rl)/0.3,0,1)
    for ex in sp.get('keep',[]):   # texel boxes in atlas pixels kept vanilla (glass, lights)
        x0,y0,x1,y1=ex;w[y0:y1,x0:x1]=0
    ratio=lum/rl
    # erase vanilla markings
    er=np.zeros((S,S),bool)
    for e in sp.get('erase',[]):
        x0,x1,y0,y1,z0,z1=e['box'];p=Pt;m=cov&(p[...,0]>=x0)&(p[...,0]<=x1)&(p[...,1]>=y0)&(p[...,1]<=y1)&(p[...,2]>=z0)&(p[...,2]<=z1)
        if 'side' in e:m&=(Nt[...,0]*(1 if e['side']=='R' else -1))>0.2
        er|=m
    for e in sp.get('erase_px',[]):x0,y0,x1,y1=e;er[y0:y1,x0:x1]|=True
    if er.any():
        # two passes: local paint level from all paint texels, then again without the outliers; only outliers inside the boxes change
        dv_=sp.get('erase_dev',0.08);rb=sp.get('erase_blur',14)
        good=w>0.5;med,den=blur_masked(ratio,good,rb);out1=good&(np.abs(ratio-med)>dv_)
        med,den=blur_masked(ratio,good&~out1,rb)
        bad=er&((np.abs(ratio-med)>dv_)|(w<0.5))
        bad=np.asarray(Image.fromarray((bad*255).astype(np.uint8)).filter(ImageFilter.MaxFilter(3)))>0;bad&=er&(den>0.05)
        ratio=np.where(bad,np.clip(med,0.4,1.8),ratio);w=np.where(bad,1.0,w);rep_bad=int(bad.sum())
    if 'flatten' in sp:   # remove large blotches: divide by the local paint level, keep panel lines and small detail
        fr=sp['flatten'];low,_=blur_masked(ratio,(w>0.5)&cov,fr.get('radius',24));k=fr.get('keep',0.0)
        flat=ratio/np.maximum(low,0.2)*(k*low+(1-k)*float(np.median(ratio[(w>0.5)&cov])))
        ratio=np.where(w>0.05,flat,ratio)
    base=hexc(sp['base']);col=np.broadcast_to(base,(S,S,3)).copy()
    for z in sp.get('zones',[]):   # e.g. darker upper surfaces
        lo,hi=z.get('ny',[0.45,0.8]);t=np.clip((Nt[...,1]-lo)/(hi-lo),0,1);t=t*t*(3-2*t)*cov
        col=col*(1-t[...,None])+hexc(z['color'])*t[...,None]
    g=sp.get('gamma',1.0);new=col*np.clip(ratio,0,3)[...,None]**g
    out=rgb*(1-w[...,None])+np.clip(new,0,1)*w[...,None]
    # decals
    rep={'ref':[round(float(x*255)) for x in ref],'decals':[],'erase_box_texels':int(er.sum()),'erased_texels':rep_bad if er.any() else 0}
    sides_written={}
    for row in sp.get('rows',[]):
        ws={};zs={}
        for d in sp['decals']:
            b=d['name'].rsplit(' ',1)[0]
            if b in row and d['view']=='L':
                a=make_art(d);ws[b]=d.get('w',d['h']*a.width/a.height);zs[b]=d['zy'][0]
        F0=max(zs[b]+ws[b]/2 for b in zs);B0=min(zs[b]-ws[b]/2 for b in zs)
        for d in sp['decals']:
            b=d['name'].rsplit(' ',1)[0]
            if b in row and d['view']=='R':d['zy']=[F0+B0-zs[b],d['zy'][1]]
    for d in sp.get('decals',[]):
        art=make_art(d);
        if d.get('flip'):art=art.transpose(Image.FLIP_LEFT_RIGHT)
        h0=art.height
        if d.get('rot'):art=art.rotate(d['rot'],expand=True,resample=Image.BICUBIC)   # degrees, counter-clockwise in the view
        hscale=art.height/h0 if d.get('h_is_glyph') else 1.0
        if d.get('symmetric'):   # for UVs shared by both sides: an exactly left-right symmetric marking reads the same from either side
            a_=np.asarray(art).astype(float);art=Image.fromarray(((a_+a_[:,::-1])/2).astype(np.uint8),'RGBA')
        aw=np.asarray(art).astype(float)/255;ah,awd=aw.shape[:2]
        h=d['h']*hscale;wd=d.get('w',h*awd/ah);view=d['view']
        if 'zy' in d:d['at']=[(-1 if view=='L' else 1)*d['zy'][0],d['zy'][1]]
        if 'xz' in d:d['at']=[(-1 if view=='B' else 1)*d['xz'][0],d['xz'][1]]
        ca,cb=d['at']
        box=(ca-wd/2,ca+wd/2,cb-h/2,cb+h/2);dv=VIEW[view][0]
        pa,pb,pd=proj(view,V);Ta,Tb=pa[F],pb[F]
        cand=np.where((Ta.max(1)>=box[0])&(Ta.min(1)<=box[1])&(Tb.max(1)>=box[2])&(Tb.min(1)<=box[3])&(FN@dv>d.get('facing',0.35)))[0]
        if 'xr' in d:   # limit the depth band (e.g. only the boom, not the stabiliser behind it)
            cx=V[F[cand]].mean(1);cand=cand[(cx[:,0]>=d['xr'][0])&(cx[:,0]<=d['xr'][1])]
        Fd=F
        if 'xr' in d:   # also ignore parts outside the x band for occlusion (e.g. a tail rotor in front of the fin)
            ax=V[F].mean(1)[:,0];Fd=F[(ax>=d['xr'][0])&(ax<=d['xr'][1])]
        if 'yr' in d:   # ignore parts outside a height band (e.g. rotor blades above the top of the fuselage), for both painting and occlusion
            cy=V[F[cand]].mean(1)[:,1];cand=cand[(cy>=d['yr'][0])&(cy<=d['yr'][1])]
            ay=V[F].mean(1)[:,1];Fd=F[(ay>=d['yr'][0])&(ay<=d['yr'][1])]
        res=min(wd,h)/120;D=depth_map(V,Fd,view,box,res);n=0;conf=0;mine=[]
        opp={'L':'R','R':'L','T':'B','B':'T'}[view]
        for t,r,cc,w0,w1,w2 in raster_uv(UV,F,cand,S):
            P=(w0[:,None]*V[F[t,0]]+w1[:,None]*V[F[t,1]]+w2[:,None]*V[F[t,2]]);qa,qb,qd=proj(view,P)
            i=np.clip(((qa-box[0])/res).astype(int),0,D.shape[1]-1);j=np.clip(((qb-box[2])/res).astype(int),0,D.shape[0]-1)
            vis=(qd>=D[j,i]-d.get('depth_tol',0.04))&(qa>=box[0])&(qa<=box[1])&(qb>=box[2])&(qb<=box[3])
            if not vis.any():continue
            u=(qa[vis]-box[0])/wd*(awd-1);v=(box[3]-qb[vis])/h*(ah-1)
            u0=np.floor(u).astype(int);v0=np.floor(v).astype(int);fu=u-u0;fv=v-v0;u1=np.minimum(u0+1,awd-1);v1=np.minimum(v0+1,ah-1)
            px=(aw[v0,u0]*(1-fu)[:,None]*(1-fv)[:,None]+aw[v0,u1]*fu[:,None]*(1-fv)[:,None]+aw[v1,u0]*(1-fu)[:,None]*fv[:,None]+aw[v1,u1]*fu[:,None]*fv[:,None])
            al=px[:,3:4]*d.get('opacity',1.0);rr,cc2=r[vis],cc[vis]
            shade=np.clip(ratio[rr,cc2],0.75,1.15)[:,None]**d.get('shade',0.6)
            out[rr,cc2]=out[rr,cc2]*(1-al)+np.clip(px[:,:3]*shade,0,1)*al
            k=al[:,0]>0.3;n+=int(k.sum());mine.extend(zip(rr[k].tolist(),cc2[k].tolist()))
            for x,y in zip(rr[k],cc2[k]):sides_written.setdefault((x,y),set()).add(view)
        rep['decals'].append({'name':d.get('name',d.get('text',d['art'])),'view':view,'at':d['at'],'h':h,'w':round(wd,3),'texels':n,'tris':int(len(cand)),'_px':mine})
    clash=sum(1 for s in sides_written.values() if ('L' in s and 'R' in s) or ('T' in s and 'B' in s))
    rep['texels_written_by_both_sides']=clash
    # mirrored-UV check: decal texels also used by triangles facing the opposite way
    oppcov={k:np.zeros((S,S),bool) for k in 'LRTB'}
    for vname,(dv,_,_,_) in VIEW.items():
        Cx=V[F].mean(1)[:,0];side_ok=(Cx>0.05) if vname=='R' else (Cx<-0.05) if vname=='L' else np.ones(len(F),bool)
        for t,r,cc,*_ in raster_uv(UV,F,np.where((FN@dv>0.35)&side_ok)[0],S):oppcov[vname][r,cc]=True
    fcov={}
    for dd in rep['decals']:
        px=dd.pop('_px');o={'L':'R','R':'L','T':'B','B':'T'}[dd['view']]
        dd['mirrored_texels']=int(sum(1 for x,y in set(px) if oppcov[o][x,y]))
        # texels that a visible surface not facing this view also uses (roof, belly, fin edge ...): the decal shows there too.
        # Inner walls on the same side (facing back inward) are not counted.
        if dd['view'] not in fcov:
            dv=VIEW[dd['view']][0];C=V[F].mean(1);f=FN@dv;sel=np.where((f<0.2)&~((f<-0.35)&(C@dv>0)))[0];m=np.zeros((S,S),bool)
            for t,r,cc,*_ in raster_uv(UV,F,sel,S):m[r,cc]=True
            fcov[dd['view']]=m
        dd['also_on_other_surfaces']=int(sum(1 for x,y in set(px) if fcov[dd['view']][x,y]))-dd['mirrored_texels']
    for (x,y),s in sides_written.items():
        for v in s:
            o={'L':'R','R':'L','T':'B','B':'T'}[v]
            if oppcov[o][x,y]:rep.setdefault('mirrored',{}).setdefault(v,0);rep['mirrored'][v]+=1
    o=np.dstack([np.clip(out,0,1),alpha]);os.makedirs(os.path.dirname(H+'/'+sp['out']),exist_ok=True)
    Image.fromarray((o*255+0.5).astype(np.uint8),'RGBA').save(H+'/'+sp['out'])
    json.dump(rep,open(H+'/'+sp['out']+'.report.json','w'),indent=1);print(json.dumps(rep,ensure_ascii=False))
if __name__=='__main__':main(sys.argv[1])
