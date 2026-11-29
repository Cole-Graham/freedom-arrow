"""F-CK-1 front windscreen = one glass layer (Shawn 28 Nov 22:4x: "This 2 textures still look different? Double check! Especially the
reflection"). The canopy and windscreen share one glass key (vanilla F-16 glass, donorAlpha 0.45), but the windscreen piece (the body
triangles fck1_windscreen2.py moved to glass) is two shells: 1,070 triangles, half facing out, half facing in. Two layers of tinted glass read
darker, with a second reflection. Glass triangles facing in (towards a point inside the cockpit) are dropped; the rear canopy is one outward
shell already and is unchanged. All four .fam files; originals in veh/x/fck1/pre-glass-single/."""
import sys,os,struct,shutil
import numpy as np
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)));from famread import read_fam
D=os.path.dirname(os.path.abspath(__file__))+'/../veh/models';B=D+'/../x/fck1/pre-glass-single';os.makedirs(B,exist_ok=True)
GL=(0.85,0.9,0.95,0.15)
def S(b):b=b.encode();return struct.pack('<i',len(b))+b
def write(path,parts):
    o=[b'FAM1',struct.pack('<i',len(parts))]
    for bone,ss in parts:
        o+=[S(bone),struct.pack('<i',len(ss))]
        for x in ss:
            nv=len(x['pos'])//3;o+=[S(x['tex']),struct.pack('<4f',*x['col']),struct.pack('<i',nv),struct.pack('<%df'%(3*nv),*x['pos']),struct.pack('<%df'%(3*nv),*x['nrm']),struct.pack('<%df'%(2*nv),*x['uv']),struct.pack('<i',len(x['idx'])),struct.pack('<%di'%len(x['idx']),*x['idx'])]
    open(path,'wb').write(b''.join(o))
isgl=lambda x:not x['tex'] and all(abs(a-b)<1e-3 for a,b in zip(x['col'],GL))
for st in ('m_roc_fck1_static','m_roc_fck1_lo_static','m_roc_fck1_lo_static_l1','m_roc_fck1_lo_static_l2'):
    if not os.path.exists(f'{D}/{st}.fam'):continue
    if not os.path.exists(f'{B}/{st}.fam'):shutil.copy(f'{D}/{st}.fam',f'{B}/{st}.fam')
    parts=read_fam(f'{B}/{st}.fam')
    G=np.concatenate([np.array(x['pos']).reshape(-1,3) for b,ss in parts for x in ss if isgl(x)]);C=G.mean(0);C[1]-=0.6
    new=[];drop=0;tot=0
    for bone,ss in parts:
        keep=[]
        for x in ss:
            if not isgl(x):keep.append(x);continue
            P=np.array(x['pos']).reshape(-1,3);N=np.array(x['nrm']).reshape(-1,3);U=np.array(x['uv']).reshape(-1,2);T=np.array(x['idx']).reshape(-1,3)
            fn=np.cross(P[T[:,1]]-P[T[:,0]],P[T[:,2]]-P[T[:,0]]);out=(fn*(P[T].mean(1)-C)).sum(1)>0;tot+=len(T);drop+=int((~out).sum())
            if out.all():keep.append(x);continue
            used=np.unique(T[out]);rm=-np.ones(len(P),int);rm[used]=np.arange(len(used))
            keep.append(dict(tex=x['tex'],col=x['col'],pos=P[used].ravel().tolist(),nrm=N[used].ravel().tolist(),uv=U[used].ravel().tolist(),idx=rm[T[out]].ravel().tolist()))
        new.append((bone,keep))
    write(f'{D}/{st}.fam',new);print(st,'glass triangles',tot,'inner layer dropped',drop)
