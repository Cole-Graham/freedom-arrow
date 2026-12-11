"""Yongwu finished set (roc-20261125/yongwu): every level = the staged M60A3 TTS hull (quality-1202 .fam: body tex3 + track tex10, with their 5-step
sheets, shared with the M60A3 card, so the hull looks the same on both) + the Yongwu turret parts from finish_one.sh (veh/models/m_roc_{SL}_*).
The Yongwu's own body/track submeshes (tex12/tex13) are dropped, and the duplicate sheets famconv made for two material copies of one image
(tex10 = tex1, tex11 = tex8, byte-identical PNGs) point at their twin. Run with pla-division/.venv/bin/python."""
import sys,os,json,shutil,filecmp,struct
R='/home/sam/tars/work/ba-dev/replicas/codex/work/roc-20261125';sys.path.insert(0,R+'/tools');from famread import read_fam
# SLUG=yongwu2 OWN=11,12 TWIN= for the Yongwu v2 model (its body/track sheets are tex11/tex12 and it has no twin sheets)
SL=os.environ.get('SLUG','yongwu');Q=R+'/quality-1202/FAModels';M=R+'/veh/models';F=R+'/veh/fat';O=R+'/'+SL;os.makedirs(O,exist_ok=True)
HULL=(3,10);OWN_HULL=tuple(int(x) for x in os.environ.get('OWN','12,13').split(','))
TWIN=dict(tuple(int(y) for y in x.split(':')) for x in os.environ.get('TWIN','10:1,11:8').split(',') if x)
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
for a,b in TWIN.items():
    for suf in('','_n','_mask'):
        x,y=f'{M}/m_roc_{SL}_static_tex{a}{suf}.png',f'{M}/m_roc_{SL}_static_tex{b}{suf}.png'
        assert os.path.exists(x)==os.path.exists(y) and (not os.path.exists(x) or filecmp.cmp(x,y,shallow=False)),(a,b,suf)
used=set();out={}
for lv in('static','lo_static','lo_static_l1','lo_static_l2'):
    sheet='static' if lv=='static' else 'lo_static'
    m60=read_fam(f'{Q}/m_roc_m60a3_{lv}.fam');yw=read_fam(f'{M}/m_roc_{SL}_{lv}.fam');assert len(m60)==len(yw)==1 and m60[0][0]==yw[0][0]=='root'
    hull=[s for s in m60[0][1] if s['tex'] in [f'm_roc_m60a3_{sheet}_tex{i}.png' for i in HULL]];assert len(hull)==2,lv
    tur=[]
    for s in yw[0][1]:
        t=s['tex']
        if t in [f'm_roc_{SL}_{sheet}_tex{i}.png' for i in OWN_HULL]:continue
        for a,b in TWIN.items():
            if t==f'm_roc_{SL}_{sheet}_tex{a}.png':t=f'm_roc_{SL}_{sheet}_tex{b}.png'
        tur.append(dict(s,tex=t))
    write(f'{O}/m_roc_{SL}_{lv}.fam',[('root',hull+tur)])
    mj={**{k:v for k,v in json.load(open(f'{Q}/m_roc_m60a3_{lv}.mat.json')).items() if k.split('|')[0] in [s['tex'] for s in hull]},
        **{k:v for k,v in json.load(open(f'{M}/m_roc_{SL}_{lv}.mat.json' if lv in ('static','lo_static') else f'{M}/m_roc_{SL}_lo_static.mat.json')).items() if k.split('|')[0] in [s['tex'] for s in tur]}}
    assert {s['tex']+'|%.4f,%.4f,%.4f,%.4f'%tuple(s['col']) for s in hull+tur}<=set(mj),lv
    json.dump(mj,open(f'{O}/m_roc_{SL}_{lv}.mat.json','w'),indent=1)
    used|={s['tex'][:-4] for s in tur if s['tex']}
    out[lv]=(sum(len(s['idx'])//3 for s in hull),sum(len(s['idx'])//3 for s in tur))
n=0;mb=0
for f in os.listdir(F):
    if not f.startswith(f'm_roc_{SL}_') or not f.endswith('.fat'):continue
    b=f[:-4]
    for suf in('_n','_mask'):
        if b.endswith(suf):b=b[:-len(suf)]
    if b in used:shutil.copy(f'{F}/{f}',O);n+=1;mb+=os.path.getsize(f'{F}/{f}')/1e6
for lv,(h,t) in out.items():print(lv,'hull (M60A3 staged)',h,'+ Yongwu turret',t,'=',h+t,'tris')
print('own .fat',n,'files %.1f MB'%mb,'sheets',sorted(used))
