# Taiwan v2 glass + layers job setup (Osama 4 Dec: "fix the glass, make it....glass not solid black, and add the layers on it")
import json,os,shutil,glob
B='basic';J='job2'
GLASS_TEX={'m_roc_tk3v2_static_tex3.png','m_roc_kf6v2_static_tex1.png'}   # seller window sheets (alpha glass)
for slug in ('tk3v2','kf6v2','lsw2v2','hf2ev2'):
    st=f'm_roc_{slug}_static';d=f'{J}/{st}';os.makedirs(d+'/tex',exist_ok=True)
    shutil.copy(f'{B}/fam/{st}.fam',f'{d}/in.fam')
    for p in glob.glob(f'{B}/png/{st}_*.png'):shutil.copy(p,f'{d}/tex/')
    mj=json.load(open(f'{B}/fam/{st}.mat.json'));n=0
    for k,v in mj.items():
        t,c=k.split('|');c=[float(x) for x in c.split(',')]
        if t in GLASS_TEX or (not t and max(c[:3])<0.01 and c[3]<0.999):   # seller glass: black at 25-99 % opacity drew as dark panels
            v.update(clearGlass=True,opacity=0.1,alpha='BLEND',metallic=0.0,smoothness=0.95);n+=1
    json.dump(mj,open(f'{d}/mat.json','w'),indent=1)
    cfg=json.load(open(f'job/m_tw796601_static/cfg.json'));cfg.update(stem=st,flat=True,flat_min=0.06)
    json.dump(cfg,open(f'{d}/cfg.json','w'),indent=1);print(st,'glass keys',n,'tex',len(os.listdir(d+'/tex')))
