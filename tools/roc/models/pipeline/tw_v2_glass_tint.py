# Taiwan v2: strongly tinted, opaque glossy glass (Osama 5 Dec 00:3x "we should tint these windows, since the inside is empty"; "tint all of them strongly")
import sys,json,struct,numpy as np;sys.path.insert(0,'job2');from famread import read_fam
TINT=[0.025,0.033,0.042,1.0]   # linear (FAModels sets col.gamma): about sRGB 44,51,57, dark smoked blue-grey;TK='|'+','.join('%.4f'%x for x in TINT)
TK='|'+','.join('%.4f'%x for x in TINT)
def w_s(f,x):b=x.encode();f.write(struct.pack('<i',len(b)));f.write(b)
for s in ('tk3v2','kf6v2','lsw2v2','hf2ev2'):
    st=f'basic/fam/m_roc_{s}_static';parts=read_fam(st+'.fam');add=[];mj=json.load(open(st+'.mat.json'));n=0
    for b,ss in parts:
        for x in ss:
            k=x['tex']+'|'+','.join('%.4f'%c for c in x['col'])
            if mj.get(k,{}).get('clearGlass'):   # windows (triangle centre above 1.5 m) get the tint; lamp covers lower down stay clear glass
                P=np.array(x['pos']).reshape(-1,3);I=np.array(x['idx']).reshape(-1,3);w=P[I].mean(1)[:,1]>1.5
                if s in ('tk3v2','kf6v2'):w[:]=True
                if w.any():
                    vs,inv=np.unique(I[w].ravel(),return_inverse=True);U=np.array(x['uv']).reshape(-1,2);Nn=np.array(x['nrm']).reshape(-1,3)
                    add.append((ss,dict(tex='',col=TINT,pos=P[vs].ravel().tolist(),nrm=Nn[vs].ravel().tolist(),uv=U[vs].ravel().tolist(),idx=inv.tolist())));n+=int(w.sum())
                    x['idx']=I[~w].ravel().tolist()
    for ss,x in add:ss.append(x)
    for b,ss in parts:ss[:]=[x for x in ss if len(x['idx'])]
    mj[TK]={'metallic':0.0,'smoothness':0.95,'alpha':'OPAQUE','cutoff':0.5,'emissive':[0,0,0],'unlit':False}
    with open(st+'.fam','wb') as f:
        f.write(b'FAM1');f.write(struct.pack('<i',len(parts)))
        for bone,ss in parts:
            w_s(f,bone);f.write(struct.pack('<i',len(ss)))
            for sb in ss:
                w_s(f,sb['tex']);f.write(struct.pack('<4f',*sb['col']));nv=len(sb['pos'])//3;f.write(struct.pack('<i',nv))
                f.write(struct.pack('<%df'%(3*nv),*sb['pos']));f.write(struct.pack('<%df'%(3*nv),*sb['nrm']));f.write(struct.pack('<%df'%(2*nv),*sb['uv']))
                f.write(struct.pack('<i',len(sb['idx'])));f.write(struct.pack('<%di'%len(sb['idx']),*sb['idx']))
    json.dump(mj,open(st+'.mat.json','w'),indent=1);read_fam(st+'.fam');print(s,'glass tris tinted',n)
