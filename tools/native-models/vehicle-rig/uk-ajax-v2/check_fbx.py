"""What Unity will read: node tree of the FBX with positions (Unity = -x,y,z), any rotation or scale that is not neutral, and skin of each mesh."""
import sys,os,importlib
from io_scene_fbx import parse_fbx
import numpy as np
for f in sys.argv[sys.argv.index('--')+1:]:
    root,ver=parse_fbx.parse(f);T={e.id:e for e in root.elems};ob=T[b'Objects'];con=T[b'Connections'];N={};G={}
    gs={p.props[0]:p.props[4:] for e in T[b'GlobalSettings'].elems if e.id==b'Properties70' for p in e.elems};print('CHK',os.path.basename(f),{k.decode():gs[k] for k in(b'UpAxis',b'FrontAxis',b'CoordAxis',b'UnitScaleFactor')})
    for e in ob.elems:
        if e.id==b'Model':
            p={q.props[0]:q.props[4:] for x in e.elems if x.id==b'Properties70' for q in x.elems};N[e.props[0]]=(e.props[1].split(b'\0')[0].decode(),e.props[2].decode(),p.get(b'Lcl Translation',(0,0,0)),p.get(b'Lcl Rotation',(0,0,0)),p.get(b'Lcl Scaling',(1,1,1)))
    par={c.props[1]:c.props[2] for c in con.elems if c.props[0]==b'OO' and c.props[1] in N and (c.props[2] in N or c.props[2]==0)}
    bad=[(n[0],np.round(n[3],3).tolist(),np.round(n[4],3).tolist()) for n in N.values() if np.abs(n[3]).max()>.01 or np.abs(np.array(n[4])-1).max()>.001];print('CHK nodes',len(N),'with a rotation or a scale:',bad)
    def wp(i):
        t=np.zeros(3)
        while i in N:t+=N[i][2];i=par.get(i,0)
        return t*[-1,1,1]
    for i,n in N.items():
        if n[1]!='Mesh':print('CHK  ',n[1],n[0],'<',N[par[i]][0] if par.get(i) in N else 'top',np.round(np.array(n[2])*[-1,1,1],3).tolist(),'world',np.round(wp(i),3).tolist())
    cl={e.props[0]:e for e in ob.elems if e.id==b'Deformer'};sk={}
    for c in con.elems:
        if c.props[0]==b'OO' and c.props[1] in cl and cl[c.props[1]].props[2]==b'Cluster' and c.props[2] in cl:sk[c.props[2]]=sk.get(c.props[2],0)+1
    print('CHK bones per skin',sorted(sk.values()))
    print('CHK meshes',[n[0] for n in N.values() if n[1]=='Mesh'],'skins',sum(e.id==b'Deformer' and e.props[2]==b'Skin' for e in ob.elems))
