"""Write scaled copies of ROC .fam files to fixed/ (the stage is not touched). Scale is baked into vertices; normals use the inverse scale.
Factors (sx width, sy height, sz length) per unit, from the audit (roc-dims.json) and the real figures in REPORT.md."""
import json,struct,sys,os,numpy as np
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from famread import read_fam
S='/home/sam/tars/work/ba-dev/replicas/codex/work/build-inputs/roc-stage/UserData/FAModels/'
O='fixed/UserData/FAModels/';os.makedirs(O,exist_ok=True)
D=json.load(open('roc-dims.json'))
def lods(base):return [base+'.fam',base+'_l1.fam',base+'_l2.fam']
w=lambda k,real:real/D[k+' |battle']['W_body']
JOBS={   # unit: (files, sx, sy, sz, why)
 'ROC CM-11':(['m_roc_cm11_static.fam','m_roc_cm11era_static.fam']+lods('m_roc_cm11_lo_static')+lods('m_roc_cm11era_lo_static'),w('ROC CM-11',3.63),1,1,'width 3.63 (Wikipedia)'),
 'ROC M110A2':(['m_roc_m110a2_static.fam']+lods('m_roc_m110a2_lo_static'),w('ROC M110A2',3.15),1,1,'width 3.15 (GlobalSecurity)'),
 'ROC CM-32':(['m_roc_cm32_static.fam']+lods('m_roc_cm32_lo_static'),w('ROC CM-32',2.70),1,1,'width 2.7 (Wikipedia/Jane\'s)'),
 'ROC CM-33':(['m_roc_cm33_static.fam']+lods('m_roc_cm33_lo_static'),w('ROC CM-33',2.70),1,1,'width 2.7'),
 'ROC CM-34':(['m_roc_cm34_static.fam']+lods('m_roc_cm34_lo_static'),w('ROC CM-34',2.70),1,1,'width 2.7 (also CM-34 AACV)'),
 'ROC MTWV':(['m_roc_mtwv_static.fam']+lods('m_roc_mtwv_lo_static'),w('ROC MTWV',2.42),1,1,'width 2.42 (Navistar 7000-MV, low confidence)'),
 'ROC Thunderbolt-2000':(['m_roc_tb2000_static.fam']+lods('m_roc_tb2000_lo_static'),w('ROC Thunderbolt-2000',2.55),1,1,'width 2.55 (MAN TGS MIL 8x8 brochure)'),
}
u=D['ROC Land Sword II |file']['L_all']/D['ROC Land Sword II |battle']['L_all'];JOBS['ROC Land Sword II']=(lods('m_roc_lsw2_lo_static'),u,u,u,'battle model to the Armory model size')
u=D['ROC Hsiung Feng IIE |file']['L_all']/D['ROC Hsiung Feng IIE |battle']['L_all'];JOBS['ROC Hsiung Feng IIE']=(lods('m_roc_hf2e_lo_static'),u,u,u,'battle model to the Armory model length')
u=D['ROC Tien Kung III v2 |battle']['L_all']/D['ROC Tien Kung III v2 |file']['L_all'];JOBS['ROC Tien Kung III v2']=(['m_roc_tk3v2_static.fam'],u,u,u,'Armory model to the battle model size')
u=D['ROC Kung Feng VI v2 |battle']['L_all']/D['ROC Kung Feng VI v2 |file']['L_all'];JOBS['ROC Kung Feng VI v2']=(['m_roc_kf6v2_static.fam'],u,u,u,'Armory model to the battle model size')
def write_fam(path,parts,s):
    s=np.array(s,dtype=np.float64);b=[b'FAM1',struct.pack('<i',len(parts))]
    enc=lambda t:struct.pack('<i',len(t.encode()))+t.encode()
    for bone,subs in parts:
        b+=[enc(bone),struct.pack('<i',len(subs))]
        for x in subs:
            p=np.array(x['pos'],dtype=np.float64).reshape(-1,3)*s;n=np.array(x['nrm'],dtype=np.float64).reshape(-1,3)/s
            n/=np.maximum(np.linalg.norm(n,axis=1,keepdims=True),1e-12);nv=len(p)
            b+=[enc(x['tex']),struct.pack('<4f',*x['col']),struct.pack('<i',nv),p.astype('<f4').tobytes(),n.astype('<f4').tobytes(),
                np.array(x['uv'],dtype='<f4').tobytes(),struct.pack('<i',len(x['idx'])),np.array(x['idx'],dtype='<i4').tobytes()]
    open(path,'wb').write(b''.join(b))
log={}
for unit,(files,sx,sy,sz,why) in JOBS.items():
    for f in files:
        parts=read_fam(S+f);write_fam(O+f,parts,(sx,sy,sz))
        a=read_fam(O+f);assert [p[0] for p in a]==[p[0] for p in parts] and sum(len(x['idx']) for _,ss in a for x in ss)==sum(len(x['idx']) for _,ss in parts for x in ss)
    log[unit]={'files':files,'scale_xyz':[round(sx,4),round(sy,4),round(sz,4)],'why':why};print(unit,[round(sx,4),round(sy,4),round(sz,4)],len(files),'files',why)
json.dump(log,open('fixed/fix-log.json','w'),indent=1)
