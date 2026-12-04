"""CM-32/33/34 Arsenal hull mapping fix (Osama 3 Dec 20:3x-21:2x, #roc: "the textures on the side seem stretched across through the middle.
Kind of bent", "the whole texture is not mapped right", "Option 1"). The Arsenal .fam hulls (tex0, 18,248 triangles) bend the seller's texture
layout; the battle hulls (4,978 triangles, the seller's own mesh and UVs) map it straight. Each Arsenal .fam gets its battle hull sub-mesh
(same game space, checked by bounding box), renamed to the Arsenal sheet. Originals go to pre_hullfix/. usage: cm3x_hull_from_battle.py DIR..."""
import sys,os,shutil,struct
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)));from famread import read_fam
def S(b):b=b.encode();return struct.pack('<i',len(b))+b
def write(path,parts):   # as cm32_kitbash.write
    o=[b'FAM1',struct.pack('<i',len(parts))]
    for bone,ss in parts:
        o+=[S(bone),struct.pack('<i',len(ss))]
        for x in ss:
            nv=len(x['pos'])//3;o+=[S(x['tex']),struct.pack('<4f',*x['col']),struct.pack('<i',nv),struct.pack('<%df'%(3*nv),*x['pos']),struct.pack('<%df'%(3*nv),*x['nrm']),struct.pack('<%df'%(2*nv),*x['uv']),struct.pack('<i',len(x['idx'])),struct.pack('<%di'%len(x['idx']),*x['idx'])]
    open(path,'wb').write(b''.join(o))
for D in sys.argv[1:]:
    BK=os.path.join(D,'..','pre_hullfix') if D.endswith('FAModels') else os.path.join(D,'pre_hullfix');BK=os.path.normpath(BK);os.makedirs(BK,exist_ok=True)
    for u in ('cm34','cm32','cm33'):
        a=f'{D}/m_roc_{u}_static.fam';b=f'{D}/m_roc_{u}_lo_static.fam'
        if not os.path.exists(a):continue
        if not os.path.exists(f'{BK}/m_roc_{u}_static.fam'):shutil.copy(a,f'{BK}/m_roc_{u}_static.fam')
        lo=[dict(x,tex='m_roc_cm34_static_tex0.png') for _,ss in read_fam(b) for x in ss if x['tex']=='m_roc_cm34_lo_static_tex0.png']
        assert len(lo)==1,(u,len(lo))
        parts=[];n=0
        for bone,ss in read_fam(f'{BK}/m_roc_{u}_static.fam'):
            out=[]
            for x in ss:
                if x['tex']=='m_roc_cm34_static_tex0.png':out.append(dict(lo[0],col=x['col']));n+=1
                else:out.append(x)
            parts.append((bone,out))
        assert n==1,(u,n);write(a,parts);print(D,u,'hull triangles',len(lo[0]['idx'])//3)
