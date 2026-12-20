"""block_uv.py: real texture coordinates for the Yongwu turret's front filler block and roof sight housing (Tim Gery 20 Dec 2026 05:0x #roc,
picture of the block: "I want to apply the same rendering to this piece of armor as well"; 05:1x "I hope to reduce this discrepancy").
patch2.py (11 Dec) gave every vertex of the block one texture point (u 0.58195, v 0.74091 = pixel 893,398 of the 1536 turret sheet) and the
sight housing another (963,684), so each showed one texel: one colour, one smoothness value and, for the block with the Cheetah's normal map,
one tilted normal (that texel lies on a bevel line).
- Block top (vertex normal mostly up): onto its own island (block_island.py; TOP), in the sheet's own orientation (u with x, v with z), so the
  island's bevel points outward.
- Block top shading normals = the normal of the plate to its right (NREF). The filler top is a twisted patch about 10 degrees off that
  plate, so with the same finish it still caught the light differently (render: block 81,94,80 against plate 75,88,75).
- Block walls: box-projected onto a clean plate-top area of the same sheet, RECT (all camo green, flat normal, smoothness 152).
- Sight housing (its own submesh on the turret sheet): box-projected onto a clean camo-brown plate area, BROWN (shade 0.98, smoothness 148).
Only these vertices' UVs (and the block-top normals) change in the four Yongwu levels. The Yongwu v2 (M60A3 MLU) has neither part. Usage: block_uv.py STAGE_DIR OUT_DIR"""
import sys,os,struct,numpy as np
sys.path.insert(0,'/home/sam/tars/work/ba-dev/replicas/codex/work/cheetah105-model-1209/tools3');from famread import read_fam
S,O=sys.argv[1:3];os.makedirs(O,exist_ok=True)
SIZE=1536;RECT=(711,436,126,122);SCALE=225.0;X0,Y0=RECT[0]+1.5,RECT[1]+2.0   # 225 px per metre = the turret sheet's own texel density
TOP=(50.5,54.0);EXT=(0.538,0.484)   # block_island.py: island origin of the block top, its extent x, z in metres
BROWN=(1144,473,112,74);POINT_SIGHT=[0.62682,0.55459]
NREF=np.array([0.004,0.902,0.419]);NREF=NREF/np.linalg.norm(NREF)   # shading normal of the plate to the block's right (area-weighted, Arsenal level)
def write(path,parts):   # as yongwu/merge_fams.py
    o=bytearray(b'FAM1');I=lambda v:o.extend(struct.pack('<i',v))
    def St(s):b=s.encode();I(len(b));o.extend(b)
    I(len(parts))
    for bone,subs in parts:
        St(bone);I(len(subs))
        for s in subs:
            St(s['tex']);o.extend(struct.pack('<4f',*s['col']));n=len(s['pos'])//3;I(n)
            for k in('pos','nrm','uv'):o.extend(struct.pack('<%df'%len(s[k]),*s[k]))
            I(len(s['idx']));o.extend(struct.pack('<%di'%len(s['idx']),*s['idx']))
    open(path,'wb').write(o)
for lv in('static','lo_static','lo_static_l1','lo_static_l2'):
    name=f'm_roc_yongwu_{lv}.fam';parts=read_fam(f'{S}/{name}');write(f'{O}/{name}',parts);assert open(f'{O}/{name}','rb').read()==open(f'{S}/{name}','rb').read(),'writer round trip'
    tex=f"m_roc_yongwu_{'static' if lv=='static' else 'lo_static'}_tex8.png";done=[]
    for s in parts[0][1]:
        if s['tex']!=tex:continue
        p=np.array(s['pos']).reshape(-1,3);n=np.array(s['nrm']).reshape(-1,3);uv=np.array(s['uv']).reshape(-1,2).copy();i=np.array(s['idx']).reshape(-1,3)
        key,inv,cnt=np.unique(np.round(uv,5),axis=0,return_inverse=True,return_counts=True);inv=inv.ravel()
        for g in np.where(cnt>=8)[0]:
            m=inv==g;q=p[m];ext=q.max(0)-q.min(0)
            if ext.max()<0.05:continue   # collapsed points elsewhere on the turret
            tri=m[i].all(1)
            if not tri.any():continue   # 15 bolt-centre vertices share one point too (copies of one bolt); they are not the block
            if not (q[:,0].min()>0.35 and q[:,0].max()<1.15 and q[:,2].min()>0.0 and q[:,2].max()<0.65 and len(q)<400):continue   # the block's place only (not the roof sight housing)
            assert max(ext[0],ext[2])*SCALE<RECT[2]-2 and max(ext[2],ext[1])*SCALE<RECT[3]-3,(lv,ext)
            lo,hi=q.min(0),q.max(0);ax=np.abs(n[m]).argmax(1)
            a=np.where(ax==0,q[:,2]-lo[2],q[:,0]-lo[0]);b=np.where(ax==1,q[:,2]-lo[2],hi[1]-q[:,1])
            uv[m,0]=(X0+a*SCALE)/SIZE;uv[m,1]=1-(Y0+b*SCALE)/SIZE
            t=ax==1;tl,th=q[t].min(0),q[t].max(0);assert abs(th[0]-tl[0]-EXT[0])<2e-3 and abs(th[2]-tl[2]-EXT[1])<2e-3,(lv,th-tl)
            mt=np.where(m)[0][t];uv[mt,0]=(TOP[0]+(q[t][:,0]-tl[0])*SCALE)/SIZE;uv[mt,1]=1-(TOP[1]+(th[2]-q[t][:,2])*SCALE)/SIZE
            nrm=np.array(s['nrm']).reshape(-1,3).copy();nrm[mt]=NREF;s['nrm']=tuple(float(x) for x in nrm.ravel());ntop=len(mt)
            done.append((key[g].round(4).tolist(),int(m.sum()),int(tri.sum()),ext.round(3).tolist()))
        if (np.round(uv,5)==POINT_SIGHT).all():   # the sight housing submesh
            lo,hi=p.min(0),p.max(0);ext=hi-lo;ax=np.abs(n).argmax(1);assert max(ext[0],ext[2])*SCALE<BROWN[2]-4 and max(ext[2],ext[1])*SCALE<BROWN[3]-4,(lv,ext)
            a=np.where(ax==0,p[:,2]-lo[2],p[:,0]-lo[0]);b=np.where(ax==1,p[:,2]-lo[2],hi[1]-p[:,1])
            uv[:,0]=(BROWN[0]+2+a*SCALE)/SIZE;uv[:,1]=1-(BROWN[1]+2+b*SCALE)/SIZE;done.append(('sight housing',len(p),len(i),ext.round(3).tolist()))
        s['uv']=tuple(float(x) for x in uv.ravel())
    assert len(done)==2,(lv,done)
    write(f'{O}/{name}',parts);old=read_fam(f'{S}/{name}');new=read_fam(f'{O}/{name}')
    same=all(a[k]==b[k] for (_,x),(_,y) in zip(old,new) for a,b in zip(x,y) for k in('tex','col','pos','idx'))
    nch=sum(int((np.abs(np.array(a['nrm'])-np.array(b['nrm'])).reshape(-1,3).max(1)>0).sum()) for (_,x),(_,y) in zip(old,new) for a,b in zip(x,y));assert nch<=ntop,(nch,ntop)
    ch=sum(int((np.abs(np.array(a['uv'])-np.array(b['uv'])).reshape(-1,2).max(1)>0).sum()) for (_,x),(_,y) in zip(old,new) for a,b in zip(x,y))
    assert same and ch==sum(d[1] for d in done)
    print(name,os.path.getsize(f'{O}/{name}'),'bytes (same size)' if os.path.getsize(f'{O}/{name}')==os.path.getsize(f'{S}/{name}') else 'SIZE CHANGED','groups (old uv, verts, tris, extent m):',done,'| only these UVs changed:',ch,'| block-top normals set:',nch)
