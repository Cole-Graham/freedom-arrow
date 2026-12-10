"""Cheetah 105 CM-34 parts read their CM-34 textures upside down (Shawn1989 10 Dec 02:5x screenshot: wrong texture/UV on hull and wheels,
incorrect shades). Shawn built the model on our 5 Dec FBX export (work/roc-fbx-shawn-1205), whose CM-34 PNGs are the vertical flip of the
sheets the game loads (checked: mean abs diff 0.0 flipped vs 10.6-17.9 as is, all three sheets). The conversion paired his UVs with the game
orientation, so every CM-34-textured submesh (Arsenal: m_roc_cm34_static_tex0/1/2; battle/LOD: own copies tex6/10/11 made from the same
sheets) gets V flipped: FAM v is stored as v-1 (render_fam_alpha uses 1+v), so v' = -v - 1. usage: vflip34.py FAM..."""
import sys,struct;sys.path.insert(0,'/home/sam/tars/work/ba-dev/replicas/codex/work/roc-20261125/tools');from famread import read_fam
def S(b):b=b.encode();return struct.pack('<i',len(b))+b
def write(path,parts):
    o=[b'FAM1',struct.pack('<i',len(parts))]
    for bone,ss in parts:
        o+=[S(bone),struct.pack('<i',len(ss))]
        for x in ss:
            nv=len(x['pos'])//3;o+=[S(x['tex']),struct.pack('<4f',*x['col']),struct.pack('<i',nv),struct.pack('<%df'%(3*nv),*x['pos']),struct.pack('<%df'%(3*nv),*x['nrm']),struct.pack('<%df'%(2*nv),*x['uv']),struct.pack('<i',len(x['idx'])),struct.pack('<%di'%len(x['idx']),*x['idx'])]
    open(path,'wb').write(b''.join(o))
CM34={'m_roc_cm34_static_tex0.png','m_roc_cm34_static_tex1.png','m_roc_cm34_static_tex2.png'}
for f in sys.argv[1:]:
    parts=read_fam(f);n=0
    for b,ss in parts:
        for x in ss:
            t=x['tex'];own=any(t.endswith(f'_tex{k}.png') for k in (6,10,11)) and '_lo_static' in t
            if t in CM34 or own:
                uv=list(x['uv']);uv[1::2]=[-v-1 for v in uv[1::2]];x['uv']=uv;n+=1
    write(f,parts);print(f.split('/')[-1],'flipped submeshes',n)
