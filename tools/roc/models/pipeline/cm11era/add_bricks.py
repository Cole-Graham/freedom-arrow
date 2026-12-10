"""Shawn1989 10 Dec 02:4x (#roc): "add more ERA on the front hull as shown in the image" ("Add 3 x ERA on the front of hull").
His marks (screenshot vs our render from the same angle, probe/): the rear (upper) glacis row of 5 bricks (x -0.60..0.88, z 1.45..1.75) gets
one more brick at its +X end (viewer-left from the front) and two at its -X end (viewer-right). Each new brick is a copy of the row's end brick
with its 4 bolts, moved along X by whole brick pitches (0.295 m); the glacis is flat across X, so height and slope stay. Same UVs (same look).
Writes conv/m_roc_cm11era_raw.fam's ERA submesh + 3 bricks to models/era_src.fam (Unity space)."""
import sys;sys.path.insert(0,'/home/sam/tars/work/ba-dev/replicas/codex/work/cm11era-1209/tools');from pieces import pieces
sys.path.insert(0,'/home/sam/tars/work/ba-dev/replicas/codex/work/roc-20261125/tools');from famread import read_fam
import numpy as np,struct
PITCH=0.295
def write(path,parts):
    o=bytearray(b'FAM1');I=lambda v:o.extend(struct.pack('<i',v))
    def S(s):b=s.encode();I(len(b));o.extend(b)
    I(len(parts))
    for bone,subs in parts:
        S(bone);I(len(subs))
        for s in subs:
            S(s['tex']);o.extend(struct.pack('<4f',*s['col']));I(len(s['pos'])//3)
            for k in('pos','nrm','uv'):o.extend(struct.pack('<%df'%len(s[k]),*s[k]))
            I(len(s['idx']));o.extend(struct.pack('<%di'%len(s['idx']),*s['idx']))
    open(path,'wb').write(o)
s=[s for b,ss in read_fam('conv/m_roc_cm11era_raw.fam') for s in ss if s['tex'].endswith('_tex0.png')][0]
P,pc=pieces(s);N=np.array(s['nrm']).reshape(-1,3);UV=np.array(s['uv']).reshape(-1,2);I0=list(s['idx'])
def unit(xlo):   # brick of the rear row starting at xlo + the bolts on it
    b=[(lo,hi,T) for lo,hi,n,T in pc if n==10 and abs(lo[0]-xlo)<0.02 and abs(lo[2]-1.45)<0.02 and abs(lo[1]-1.23)<0.03];assert len(b)==1,(xlo,len(b))
    lo,hi,T=b[0];bolts=[T2 for lo2,hi2,n2,T2 in pc if n2==16 and lo2[0]>=lo[0]-0.01 and hi2[0]<=hi[0]+0.01 and lo2[2]>=lo[2]-0.01 and hi2[2]<=hi[2]+0.01 and lo2[1]>=lo[1]-0.05 and hi2[1]<=hi[1]+0.06]
    print("brick",xlo,"bolts",len(bolts));assert len(bolts)>=2,(xlo,len(bolts));return np.concatenate([T]+bolts)
pos=P.tolist();nrm=N.tolist();uv=UV.tolist();idx=I0[:]
def add(T,dx):
    vi=np.unique(T);m={v:len(pos)+i for i,v in enumerate(vi)}
    for v in vi:p=P[v].copy();p[0]+=dx;pos.append(p.tolist());nrm.append(N[v].tolist());uv.append(UV[v].tolist())
    idx.extend(m[i] for i in T.ravel())
left=unit(0.59);right=unit(-0.60)
add(left,PITCH);add(right,-PITCH);add(right,-2*PITCH)
out=dict(s,tex='m_roc_cm11era_static_tex0.png',pos=np.ravel(pos).tolist(),nrm=np.ravel(nrm).tolist(),uv=np.ravel(uv).tolist(),idx=idx)
write('models/era_src.fam',[('root',[out])])
print('ERA tris',len(I0)//3,'->',len(idx)//3)
