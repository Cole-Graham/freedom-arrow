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
# Round 2 (random23333 13 Dec 00:3x #roc): chassis references. Factors are against the original stage files.
PAT=16.09   # vanilla US_PATRIOT_PAC2 body, measured in game (length target for the two tractor-trailers)
def bw(k):return D[k+' |battle']['W_body']
def fw(k):return D[k+' |file']['W_body']
def bl(k):return D[k+' |battle']['L_all']
def fl(k):return D[k+' |file']['L_all']
u=D['ROC CM-32 |battle']['L_hull']/D['ROC Cheetah 105 |battle']['L_hull']
JOBS['ROC Cheetah 105']=(['m_roc_cheetah105_static.fam']+lods('m_roc_cheetah105_lo_static'),2.70/bw('ROC Cheetah 105'),u,u,'CM-32 hull length 6.97 and width 2.70')
u=8.10/bl('ROC Kung Feng VI')
JOBS['ROC Kung Feng VI']=(['m_roc_kf6_static.fam']+lods('m_roc_kf6_lo_static'),2.49/bw('ROC Kung Feng VI'),u,u,'M813 (M809 series) 8.10 x 2.49')
u=8.10/fl('ROC Kung Feng VI v2');JOBS['ROC Kung Feng VI v2']=(['m_roc_kf6v2_static.fam'],u,u,u,'Armory v2 to 8.10 (width then 2.51)')
u=9.572/bl('ROC Thunderbolt-2000')
JOBS['ROC Thunderbolt-2000']=(['m_roc_tb2000_static.fam']+lods('m_roc_tb2000_lo_static'),2.55/bw('ROC Thunderbolt-2000'),u,u,'MAN TGS 8x8 9.572 x 2.55')
JOBS['ROC Land Sword II']=(lods('m_roc_lsw2_lo_static'),2.49/bw('ROC Land Sword II'),fl('ROC Land Sword II')/bl('ROC Land Sword II'),fl('ROC Land Sword II')/bl('ROC Land Sword II'),'battle to the Armory length 8.23 (TGM 4x4 8.42); width 2.49')
JOBS['ROC Land Sword II Armory']=(['m_roc_lsw2v2_static.fam'],2.49/fw('ROC Land Sword II'),1,1,'width 2.49 (TGM-MIL 4x4)')
u=PAT/bl('ROC Tien Kung III')
JOBS['ROC Tien Kung III']=(['m_roc_tk3_static.fam']+lods('m_roc_tk3_lo_static'),2.50/bw('ROC Tien Kung III'),u,u,'Patriot length 16.09; Actros width 2.50')
u=PAT/fl('ROC Tien Kung III v2');JOBS['ROC Tien Kung III v2']=(['m_roc_tk3v2_static.fam'],2.50/fw('ROC Tien Kung III v2'),u,u,'Armory v2: Patriot length 16.09; width 2.50')
JOBS['ROC Hsiung Feng IIE']=(lods('m_roc_hf2e_lo_static'),2.49/bw('ROC Hsiung Feng IIE'),1,1,'length 16.00 kept (Patriot 16.09); DAF width 2.49')
u=bl('ROC Hsiung Feng IIE')/fl('ROC Hsiung Feng IIE');JOBS['ROC Hsiung Feng IIE Armory']=(['m_roc_hf2ev2_static.fam'],2.49/fw('ROC Hsiung Feng IIE'),u,u,'Armory to the battle length 16.00; width 2.49')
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
