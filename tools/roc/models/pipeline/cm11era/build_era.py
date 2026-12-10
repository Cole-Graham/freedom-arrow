"""CM-11 ERA variant (Shawn1989 9 Dec, #roc): our staged CM-11 .fams + Shawn's ERA mesh (conv/m_roc_cm11era_raw.fam submesh tex0, same space,
checked by tools/cmp.py: 0 of 49,121 hull vertices off). Step 1 (no args): Arsenal fam + look5 inputs + ERA-only fam for LOD cuts.
Step 2 (merge): battle and LOD fams = staged CM-11 battle/LOD fams + the cut ERA pieces (models/era_*.fam)."""
import sys,struct,json,shutil,os
sys.path.insert(0,'/home/sam/tars/work/ba-dev/replicas/codex/work/roc-20261125/tools');from famread import read_fam
from PIL import Image;import numpy as np
ST='/home/sam/tars/work/ba-dev/replicas/codex/work/roc-20261125/stage/UserData/FAModels';T='src/textures/m_roc_cm11_armor_tex1'
def write(path,parts):
    o=bytearray(b'FAM1');I=lambda v:o.extend(struct.pack('<i',v))
    def S(s):b=s.encode();I(len(b));o.extend(b)
    I(len(parts))
    for bone,subs in parts:
        S(bone);I(len(subs))
        for s in subs:
            S(s['tex']);o.extend(struct.pack('<4f',*s['col']));n=len(s['pos'])//3;I(n)
            for k in('pos','nrm','uv'):o.extend(struct.pack('<%df'%len(s[k]),*s[k]))
            I(len(s['idx']));o.extend(struct.pack('<%di'%len(s['idx']),*s['idx']))
    open(path,'wb').write(o)
def era(tex):
    # 10 Dec: models/era_src.fam = the kit + Shawn's 3 extra glacis bricks (tools/add_bricks.py); was conv/m_roc_cm11era_raw.fam's ERA submesh (10,433)
    s=[s for b,ss in read_fam('models/era_src.fam') for s in ss];assert len(s)==1 and len(s[0]['idx'])==3*10655
    return dict(s[0],tex=tex)
def add(base,e,out,tex_from=None):
    p=read_fam(f'{ST}/{base}.fam');assert len(p)==1 and p[0][0]=='root';write(f'models/{out}.fam',[('root',p[0][1]+e)])
    mj=json.load(open(f'{ST}/{base}.mat.json'));k=e[0]['tex']+'|1.0000,1.0000,1.0000,1.0000'
    mj[k]={'metallic':0.0,'smoothness':0.0,'alpha':'OPAQUE','cutoff':0.5,'emissive':[0.0,0.0,0.0],'unlit':False}
    json.dump(mj,open(f'models/{out}.mat.json','w'),indent=1)
    print(out,'tris',sum(len(s['idx'])//3 for s in p[0][1]+e))
if __name__=='__main__' and len(sys.argv)==1:
    A='m_roc_cm11era_static_tex0.png'
    add('m_roc_cm11_static',[era(A)],'m_roc_cm11era_static')
    write('models/era_full.fam',[('root',[era('m_roc_cm11era_lo_static_tex0.png')])])
    # look5 inputs (2048: the seller sheet is 1024 for a 3.4 x 4.2 m kit; the bake's edge lines need the room). Mask in = the CM-11 input
    # layout (R metal 0, G AO 255, B 0, A smoothness), A 24 as the CM-11 (Shawn's _n_s map is edge wear, not smoothness).
    shutil.copy('models/m_roc_cm11era_static.fam','in/');shutil.copy('models/m_roc_cm11era_static.mat.json','in/')
    c=Image.open(T+'.png').convert('RGB').resize((2048,2048),Image.LANCZOS);c.save('in/m_roc_cm11era_static_tex0.png')
    Image.open(T+'_n.jpg').convert('RGB').resize((2048,2048),Image.LANCZOS).save('in/m_roc_cm11era_static_tex0_n.png')
    a=24
    m=np.zeros((2048,2048,4),np.uint8);m[...,1]=255;m[...,3]=a;Image.fromarray(m,'RGBA').save('in/m_roc_cm11era_static_tex0_mask.png')
elif __name__=='__main__':
    L='m_roc_cm11era_lo_static_tex0.png'
    for base,piece in (('m_roc_cm11_lo_static','era_battle'),('m_roc_cm11_lo_static_l1','era_l1'),('m_roc_cm11_lo_static_l2','era_l2')):
        e=[s for b,ss in read_fam(f'models/{piece}.fam') for s in ss];assert all(s['tex']==L for s in e)
        add(base,e,base.replace('cm11','cm11era'))
