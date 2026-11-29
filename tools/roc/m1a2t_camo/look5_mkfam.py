"""5-step look for the ROC M1A2T camo (Osama 29 Nov 04:0x "looks great, bake it with the 5 step layering we do"). The bake scripts
(vanilla-look-1127: vanilla_look.py AO + worn edges, vanilla_mask.py, normal_bake.py) read a .fam, so the extracted vanilla US_M1A2SEP2 meshes
are written as two .fam files: LOD0 (Chassis, turret, BaseArmor paint -> FA_ROC_M1A2T_ALBEDO.png) and LOD1 (02_* -> FA_ROC_M1A2T_FAR_ALBEDO.png).
Tracks and the BaseArmor glass go in as occluders ('rest'). Positions/normals/UVs as extracted (Unity space, Unity UVs), as famconv writes them.
Also writes in/: base colour (current camo), base mask (R metallic 0.1, G 1, B 0, A smoothness 0.3, prep.py defaults), flat normal; jobs.txt."""
import os,struct,numpy as np
from PIL import Image
W='/home/sam/tars/work/ba-dev/replicas/codex/work/m1a2t-camo-1129';D=W+'/out/US_M1A2SEP2/mesh/';B=W+'/look5/m1a2t';O=B+'/in';os.makedirs(O,exist_ok=True)
def s(x):b=x.encode();return struct.pack('<i',len(b))+b
def sub(tex,m,f):
    z=np.load(D+m+'.npz');F=z[f].astype(np.int32);used=np.unique(F);remap=np.full(len(z['v']),-1);remap[used]=np.arange(len(used))
    v,n,uv=z['v'][used],z['n'][used],z['uv'][used];I=remap[F].ravel()
    return s(tex)+struct.pack('<4f',1,1,1,1)+struct.pack('<i',len(v))+v.astype('<f4').tobytes()+n.astype('<f4').tobytes()+uv.astype('<f4').tobytes()+struct.pack('<i',len(I))+I.astype('<i4').tobytes()
FAMS={'m_roc_m1a2t_lod0':('FA_ROC_M1A2T_ALBEDO.png',[('Chassis_88763','f0'),('turret_1275','f0'),('BaseArmor_6939','f1')],[('RU_TanktrakL_28891','f0'),('RU_TanktrakR_69307','f0'),('BaseArmor_6939','f0')]),
      'm_roc_m1a2t_lod1':('FA_ROC_M1A2T_FAR_ALBEDO.png',[('02_Chassis_62586','f0'),('02_turret_12605','f0'),('02_BaseArmor_77842','f0')],[('02_RU_TanktrakL_5819','f0'),('02_RU_TanktrakR_68459','f0')])}
jobs=[]
for st,(tex,paint,rest) in FAMS.items():
    subs=[sub(tex,m,f) for m,f in paint]+[sub('rest',m,f) for m,f in rest]
    open(f'{O}/{st}.fam','wb').write(b'FAM1'+struct.pack('<i',1)+s('body')+struct.pack('<i',len(subs))+b''.join(subs))
    im=Image.open(f'{W}/out/roc/{tex}');im.convert('RGB').save(f'{O}/{tex}');w,h=im.size;t=tex[:-4]
    Image.fromarray(np.dstack([np.full((h,w),26),np.full((h,w),255),np.zeros((h,w)),np.full((h,w),77)]).astype(np.uint8),'RGBA').save(f'{O}/{t}_mask.png')
    Image.new('RGB',(w,h),(128,128,255)).save(f'{O}/{t}_n.png')
    jobs+=[f'look {st}.fam {tex} {tex}',f'mask {st}.fam {tex} {tex}',f'nrm {st}.fam {tex} {tex}']
open(B+'/jobs.txt','w').write('\n'.join(jobs)+'\n');print('\n'.join(jobs))
