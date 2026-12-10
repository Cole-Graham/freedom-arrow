"""Cheetah 105 .fam post-pass: (1) the Arsenal model's CM-34 parts use the shared CM-34 Arsenal sheets m_roc_cm34_static_tex0/1/2 (with their
5-step layers and Dust / Mosaic files), as the CM-32 does; their own copies are dropped. (2) M2 gun colour map: alpha cut-outs -> MASK 0.5;
ammo belt -> OPAQUE (famconv made both BLEND only because the maps carry alpha)."""
import sys,os,json,struct,glob
sys.path.insert(0,'/home/sam/tars/work/ba-dev/replicas/codex/work/pla-0.8/purchased-20261113');from famread import read_fam
def S(b):b=b.encode();return struct.pack('<i',len(b))+b
def write(path,parts):
    o=[b'FAM1',struct.pack('<i',len(parts))]
    for bone,ss in parts:
        o+=[S(bone),struct.pack('<i',len(ss))]
        for x in ss:
            nv=len(x['pos'])//3;o+=[S(x['tex']),struct.pack('<4f',*x['col']),struct.pack('<i',nv),struct.pack('<%df'%(3*nv),*x['pos']),struct.pack('<%df'%(3*nv),*x['nrm']),struct.pack('<%df'%(2*nv),*x['uv']),struct.pack('<i',len(x['idx'])),struct.pack('<%di'%len(x['idx']),*x['idx'])]
    open(path,'wb').write(b''.join(o))
CM34=json.load(open('/home/sam/tars/work/ba-dev/replicas/codex/work/roc-20261125/stage/UserData/FAModels/m_roc_cm34_static.mat.json'))
SHARE={'tex11':'m_roc_cm34_static_tex0.png','tex10':'m_roc_cm34_static_tex1.png','tex6':'m_roc_cm34_static_tex2.png'}
W='1.0000,1.0000,1.0000,1.0000'
for stem in ('m_roc_cheetah105_static','m_roc_cheetah105_lo_static'):
    f=f'models/{stem}.fam';parts=read_fam(f);mj=json.load(open(f'models/{stem}.mat.json'))
    for k in (f'{stem}_tex4.png|{W}',):mj[k]['alpha']='MASK';mj[k]['cutoff']=0.5
    mj[f'{stem}_tex5.png|{W}']['alpha']='OPAQUE'
    if stem.endswith('_lo_static'):
        # battle keeps its own 1024 copies of the CM-34 sheets (the CM-34 battle UVs differ); same finish as the CM-34
        for t,n in SHARE.items():mj[f'{stem}_{t}.png|{W}'].update({k:CM34[f'{n}|{W}'][k] for k in ('metallic','smoothness')})
    else:
        for b,ss in parts:
            for x in ss:
                t=x['tex'][len(stem)+1:-4]
                if t in SHARE:x['tex']=SHARE[t]
        for t,n in SHARE.items():
            mj.pop(f'{stem}_{t}.png|{W}');mj[f'{n}|{W}']=CM34[f'{n}|{W}']
            for g in glob.glob(f'models/{stem}_{t}.png')+glob.glob(f'models/{stem}_{t}_*.png'):os.remove(g)
        write(f,parts)
    json.dump(mj,open(f'models/{stem}.mat.json','w'),indent=1)
    print(stem,sorted({x['tex'] for b,ss in read_fam(f) for x in ss}))
