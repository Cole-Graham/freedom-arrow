"""ROC model stage (ROC-only; never merged into the live model stage): every converted model's armory / battle / LOD .fam, .mat.json and .fat
files under stage/UserData/FAModels, plus roc-models.json = the models.json entries keyed by ROC card Name. A ROC Models version adds these
entries to the live models.json. usage: python3 stage_roc.py"""
import os,json,glob,shutil,struct
H=os.path.dirname(os.path.abspath(__file__))+'/..';V=H+'/veh';S=H+'/stage/UserData/FAModels'
# 13 Dec 2026 (random23333 #roc, aircraft task): F-16A, F-16V, UH-60M, AH-1W and AH-64E leave the ROC model set and use the vanilla models
# (US_F16block52, US_F16block70, US_UH60M, US_AH-1W Super_Cobra, US_AH64E) with ROC liveries from MirrorSkin (tools/roc/aircraft_livery).
CARD={'cm34':'ROC CM-34','cm33':'ROC CM-33',   # CM-33 back 27 Nov 18:4x as the Mk19 variant of the CM-32 (cm32_kitbash.py cm33)
     'cm11':'ROC CM-11','antelope':'ROC Antelope','m41d':'ROC M41D',
      'tb2000':'ROC Thunderbolt-2000','kf6':'ROC Kung Feng VI','tk3':'ROC Tien Kung III',   # CM-26 removed from the ROC set (Shawn 27 Nov 00:0x)
      'cm21':'ROC CM-21','cm32':'ROC CM-32','lsw2':'ROC Land Sword II','f5f':'ROC F-5F','m110a2':'ROC M110A2',
      'm60a3':'ROC M60A3 TTS','fck1':'ROC F-CK-1','c130':'ROC C-130HE','chx2':'ROC Chung Hsiang II',   # Shawn's 26 Nov uploads
      'mirage':'ROC Mirage 2000-5',
      'hf2e':'ROC Hsiung Feng IIE',
      # (ah1w: Shawn's AH-1W model, removed 13 Dec; the card uses the vanilla AH-1W + MirrorSkin livery)
      'mtwv':'ROC MTWV',   # Shawn 28 Nov 03:4x: Navistar 7400 cab/chassis + vanilla MTV bed and canvas
      'cm12':'ROC CM-12',   # Shawn 27 Nov 00:0x: the CM-12.zip model (file CM11.fbx) is the right CM-12
      'ec225':'ROC EC225',   # Shawn 27 Nov 00:2x, ROC SAR paint (livery_ec225.py)
      'cheetah105':'ROC Cheetah 105',
      'roclt':'ROC ROCLT'}   # Shawn1989 11 Dec 04:0x (#roc) "Go ahead with 93.5% of the M1A1": M41D hull + vanilla M1A1 HC turret/MGs + glacis ERA (pipeline/roclt_kitbash.py, finish_one.sh roclt 8.36 40000 30000)   # Shawn1989 9 Dec 15:2x (#roc): his Cloud Leopard 105 D2 model (work/cheetah105-model-1209/README.md)
# 12 Dec 2026 (Lateralus, build-inputs): the stage lives in work/build-inputs/roc-stage and H/stage is a link to it; rebuild the real folder.
_ST=os.path.realpath(H+'/stage');shutil.rmtree(_ST,ignore_errors=True);os.makedirs(S)
# Extra models.json fields per card. Shawn 28 Nov: "Fix this strange dust on the wheel" (Thunderbolt-2000): the M270 stand-in's dust_point
# nodes sit at its front track sprockets, which is on the TB2000's front wheels (the cab is at -z in the .fam, as the M270 model faces);
# move them inside the rearmost wheels (axle z +3.40, wheel outer face x 1.2, wheel centre y 0.7) so the driving dust comes from the rear tyres.
# 13 Dec 2026 (random23333 #roc, scale fixes): the TB2000 width fix (x0.938) moves the dust points inward: x 0.95 -> 0.891 (y 0.3 -> 0.276,
# z 3.40 -> 3.129 with the round-2 length fix); work/roc-scale-1213/fixed/roc-models.patch.json.
ENTRY_EXTRA={'ROC Thunderbolt-2000':{'dustPoint':[0.891,0.276,3.129],'yaw':180},   # Shawn 28 Nov 12:2x: "180 Degree turning to the front"
             # 13 Dec 2026: ROC AH-1W and ROC AH-64E use the vanilla models now (entries below removed with their CARD lines).
             }
models={};n=0
for s,card in CARD.items():
    st=f'm_roc_{s}'
    fams=[f for f in glob.glob(f'{V}/models/{st}_*') if f.endswith(('.fam','.mat.json'))]
    for f in fams:shutil.copy(f,S);n+=1
# textures: only the .fat files a staged .fam uses (with their _n/_mask maps and @Scheme sets); 27 Nov: the CM-32/CM-33 rebuilds left old maps behind
import sys;sys.path.insert(0,H+'/tools');from famread import read_fam
used={x['tex'][:-4] for f in glob.glob(S+'/*.fam') for b,ss in read_fam(f) for x in ss if x['tex']}
for f in glob.glob(f'{V}/fat/m_roc_*.fat'):
    b=os.path.basename(f)[:-4].split('@')[0]
    for suf in ('_n','_mask'):
        if b.endswith(suf):b=b[:-len(suf)]
    if b in used:shutil.copy(f,S);n+=1
# 5-step Arsenal look on every ROC ground model, as China's ground vehicles got (Osama 30 Nov 00:1x "I want the same treatment entirely that
# the chinese got and give it to all the ROC ground models"): work/look5/roc (prep.py with LOOK5_STAGE = this stage, x2 Real-ESRGAN colour on the
# tank/IFV main sheets, Vengeance GPU bake, post.sh) -> look5/roc/fat; those colour, _mask and _n sheets replace the staged ones.
LOOK='/home/sam/tars/work/ba-dev/replicas/codex/work/look5/roc/fat';_lk=0
for f in glob.glob(LOOK+'/m_roc_*.fat'):
    b=os.path.basename(f)[:-4].split('@')[0]
    for suf in ('_n','_mask'):
        if b.endswith(suf):b=b[:-len(suf)]
    if b in used:shutil.copy(f,S);_lk+=1
# Cheetah 105 (Shawn1989 9 Dec 15:2x: "Enhance the textures by the same ways Osama did for other FA models"): the same 5-step bake on its own
# Arsenal sheets, run on the deck CPU (work/look5/cheetah105, run_local.sh + post_local.sh); its CM-34 parts use the CM-34's own look5 sheets.
for f in glob.glob('/home/sam/tars/work/ba-dev/replicas/codex/work/look5/cheetah105/fat/m_roc_*.fat'):shutil.copy(f,S);_lk+=1
print('look5 sheets',_lk)
# ROC quality pass (Osama 2 Dec 2026: "do a quality pass on Roc. Make sure they use source layers and have our 5 layers added where the seller
# didn't provide. Ignore the Blackhawk"; CM-34 rebuilt from the original file; AA units 99B-style look + clear glass; 21:0x "Queue up the new Roc
# models for next build"): work/roc-quality-1202 + work/cm34-rebuild-1202 wrote the finished set of each model straight into the stage. That set is
# kept in roc-20261125/quality-1202 (slugs.txt = the 26 models, every m_roc_<slug>_* file) and replaces the files above for those models, so a
# re-run of this script keeps it. The battle-texture budget below still applies.
Q=H+'/quality-1202'
if os.path.isdir(Q):
    _qs=open(Q+'/slugs.txt').read().split();_qn=0
    for s in _qs:
        for f in glob.glob(f'{S}/m_roc_{s}_*'):os.remove(f)
    for f in glob.glob(Q+'/FAModels/m_roc_*'):shutil.copy(f,S);_qn+=1
    print('quality-1202 overlay',len(_qs),'models',_qn,'files')
for s,card in CARD.items():
    st=f'm_roc_{s}'
    lods=[f'{st}_lo_static_{l}.fam' for l in ('l1','l2') if os.path.exists(f'{S}/{st}_lo_static_{l}.fam')]
    for need in (f'{st}_static.fam',f'{st}_lo_static.fam'):assert os.path.exists(f'{S}/{need}'),need
    if card:models[card]={'file':f'{st}_static.fam','battle':f'{st}_lo_static.fam','align':False,'lods':lods}
    if card in ENTRY_EXTRA:models[card].update(ENTRY_EXTRA[card])
# infantry bodies (inf/, 25-26 Nov) and their add-on rules; the T91 rifle (t91/) and its hand rules
WT='/home/sam/tars/work/ba-dev/replicas/codex/work/sd-dev-wt/tools/roc/models'   # 2 Dec: codex/development copy (roc-wt is the retired ROC branch; its rules lacked Tim Gery's Kestrel 5067 bodies)
BODY={l.rsplit('_',1)[0]+'_' for r in json.load(open(WT+'/infantry-bodies-roc.json')) for l in r['lods']+r.get('alt',[])}   # 27 Nov: + Reserver alt body   # only bodies a rule uses (27 Nov: SF Scout -> roc_sf4)
inf=[f for f in glob.glob(H+'/inf/lod/roc_*.fas')+glob.glob(H+'/inf/fat/roc_*.fat') if any(os.path.basename(f).startswith(b) for b in BODY)]+[WT+'/infantry-bodies-roc.json']
t91=[f for f in glob.glob(H+'/t91/models/w_roc_*') if f.endswith(('.fam','.mat.json'))]+glob.glob(H+'/t91/fat/w_roc_*.fat')   # T91 + Kestrel-1 (27 Nov)
for f in inf+t91:shutil.copy(f,S);n+=1
for r in json.load(open(WT+'/infantry-bodies-roc.json')):
    for f in r['lods']+r.get('alt',[]):assert os.path.exists(f'{S}/{f}'),f
# Shawn1989 12 Dec (#roc, ROC faces): a body .fas may name a second texture (the face variants roc_infantry_f1..f6 put Shawn's head on
# roc_faceN.png). Stage every texture a staged body names (and its _b battle copy), and check none is missing.
def _fas_tex(p):
    b=open(p,'rb').read();nb=struct.unpack_from('<i',b,4)[0];o=8
    for _ in range(nb):o+=4+struct.unpack_from('<i',b,o)[0]
    ns=struct.unpack_from('<i',b,o)[0];o+=4;out=[]
    for _ in range(ns):
        k=struct.unpack_from('<i',b,o)[0];out.append(b[o+4:o+4+k].decode());o+=4+k;nv=struct.unpack_from('<i',b,o)[0];o+=4+64*nv;ni=struct.unpack_from('<i',b,o)[0];o+=4+4*ni
    return out
for r in json.load(open(WT+'/infantry-bodies-roc.json')):
    for f in r['lods']+r.get('alt',[]):
        for t in _fas_tex(f'{S}/{f}'):
            for x in (t[:-4]+'.fat',t[:-4]+'_b.fat'):
                if os.path.exists(f'{H}/inf/fat/{x}') and not os.path.exists(f'{S}/{x}'):shutil.copy(f'{H}/inf/fat/{x}',S);n+=1
            assert os.path.exists(f'{S}/{t[:-4]}.fat'),(f,t)
shutil.copy(H+'/t91/rules.json',H+'/stage/roc-weapon-rules.json')
# Shawn 27 Nov 14:4x in game: the CM-34 faced backwards (turret at the front); the M41D was ~70 % of its size (5.8 m with the gun; real M41 8.2 m
# with the gun, 3.2 m wide; model 2.3 m wide). FAModels entries take yaw (degrees) and scale for both the Arsenal and battle models.
# Shawn 27 Nov 15:0x: "CM-22 Model is too poor, replace it by the model of CM-21" (same M113-family hull; the CM-22's own files stay unshipped).
if 'ROC CM-21' in models:models['ROC CM-22']=dict(models['ROC CM-21'])
for card,extra in {'ROC CM-34':{'yaw':180},'ROC M41D':{'scale':1.4},'ROC Cheetah 105':{'yaw':180}}.items():   # Cheetah 105: built on the CM-34 .fam, same facing
    if card in models:models[card].update(extra)
# Shawn1989 9 Dec 19:2x (#roc): "Add this model to the CM-11 Brave Tiger Era option ... When upgrading to Era version. Can switch to the model."
# His file = our CM-11 Arsenal mesh (exported 5 Dec) + a 10,433-triangle ERA kit on its own 1024 sheet. work/cm11era-1209/tools/build_era.py adds
# the kit to the staged CM-11 Arsenal, battle and LOD .fams (ERA cut with lod2.py: 5,925 / 5,067 / 4,473 in battle / l1 / l2); the ERA Arsenal
# sheet gets the 5-step bake (work/look5/cm11era), battle uses a 512 copy. The finished set is kept in roc-20261125/cm11era. The CM-11 entry
# switches to it when the loadout has the ERA option (FAModels OptionVariants.cs; option Name from tools/roc/roc.py ARMOR_ADD).
ERA=H+'/cm11era'
if os.path.isdir(ERA) and 'ROC CM-11' in models:
    _ef=glob.glob(ERA+'/m_roc_cm11era_*');[shutil.copy(f,S) for f in _ef]
    for need in ('m_roc_cm11era_static.fam','m_roc_cm11era_lo_static.fam','m_roc_cm11era_lo_static_l1.fam','m_roc_cm11era_lo_static_l2.fam',
                 'm_roc_cm11era_static_tex0.fat','m_roc_cm11era_lo_static_tex0.fat'):assert os.path.exists(f'{S}/{need}'),need
    models['ROC CM-11']['variants']=[{'options':['ROC CM-11 ERA'],'file':'m_roc_cm11era_static.fam','battle':'m_roc_cm11era_lo_static.fam',
                                      'lods':['m_roc_cm11era_lo_static_l1.fam','m_roc_cm11era_lo_static_l2.fam']}]
    print('CM-11 ERA variant',len(_ef),'files')
# Tim Gery 11 Dec 2026 (#roc): "Yongwu Project" M60A3 TTS option (tools/roc/yongwu_1211.py) -> M60A3 hull + Cheetah 105 turret, XT112 and RWS
# (preview v8 + M60A3 camo on the turret and gun = v14). Recipe: pipeline/yongwu/ (kitbash chain, camo.py, export.py, finish_one.sh yongwu 10.300
# 91000 53000, merge_fams.py). The finished set in roc-20261125/yongwu uses the staged M60A3 hull submeshes and sheets (tex3 body, tex10 track),
# so only the turret sheets are its own. The M60A3 entry switches to it when the loadout has the Yongwu option (FAModels OptionVariants.cs).
# Tim Gery 11 Dec 07:4x: the Yongwu v2 option has its own model, roc-20261125/yongwu2 (his preview v2: turret 0.4 m forward, sight in the
# turret front; turret 110 % with gun and RWS at original size, scale3.py; same camo, export, finish_one.sh yongwu2 10.300 91000 53000,
# SLUG=yongwu2 OWN=11,12 TWIN= merge_fams.py).
# Tim Gery 11 Dec 09:3x: both versions turret 95 % (gun and RWS original size) and 0.2 m rearward: pipeline/yongwu/scale5.py, LENGTH 9.723 (a 09:4x 0.1 m forward step was reverted at 09:5x).
_yv=[]
for _sl,_opt in (('yongwu','ROC M60A3 Yongwu'),('yongwu2','ROC M60A3 Yongwu v2')):
    YW=H+'/'+_sl
    if not (os.path.isdir(YW) and 'ROC M60A3 TTS' in models):continue
    _yf=glob.glob(YW+f'/m_roc_{_sl}_*');[shutil.copy(f,S) for f in _yf]
    for f in glob.glob(S+f'/m_roc_{_sl}_*.fam'):
        for t in {x['tex'][:-4] for b,ss in read_fam(f) for x in ss if x['tex']}:assert os.path.exists(f'{S}/{t}.fat'),(f,t)
    _yv.append({'options':[_opt],'file':f'm_roc_{_sl}_static.fam','battle':f'm_roc_{_sl}_lo_static.fam',
                'lods':[f'm_roc_{_sl}_lo_static_l1.fam',f'm_roc_{_sl}_lo_static_l2.fam']});print(_opt,'variant',len(_yf),'files')
if _yv:models['ROC M60A3 TTS']['variants']=_yv
# Tim Gery 5 Dec 10:4x (#roc): the CM-34 AACV Support card (tools/roc/cm34_aacv_1205.py) uses the CM-34 model (with its yaw).
if 'ROC CM-34' in models:models['ROC CM-34 AACV']=dict(models['ROC CM-34'])
json.dump(models,open(H+'/stage/roc-models.json','w'),indent=1,ensure_ascii=False)
# paint schemes (Shawn 26 Nov: "2 basecolor skins for Mirage 2000, make them options"): <tex>@<Scheme>.fat came with the fat/ glob above;
# paint-schemes-roc.json is an add-on read by the ROC-branch FAModels; button swatches = 256x144 crop of the armory colour texture centre
from PIL import Image
PAINT={'ROC Mirage 2000-5':('m_roc_mirage_static_tex0',['GreyCamo']),
       'ROC Hsiung Feng IIE':('m_roc_hf2e_static_tex4',['Camo']),
       'ROC CM-34':('m_roc_cm34_static_tex0',['Dust','Mosaic']),
       'ROC CM-34 AACV':('m_roc_cm34_static_tex0',['Dust','Mosaic']),   # Tim Gery 5 Dec 18:5x (#roc): "the same camouflage options as the CM34" (own paint choice, not in the CM-32 group)
       'ROC MTWV':('m_roc_mtwv_static_tex2',['Woodland']),   # Shawn 28 Nov 03:4x: plain olive base + woodland option (camo3d.py woodland_mtwv.json)
       # Shawn1989 9 Dec 15:2x: "Add 3 paint scheme in the folder as options": Default / Dust / Mosaic from his Cloud Leopard 105 D2 files
       'ROC Cheetah 105':('m_roc_cheetah105_static_tex12',['Dust','Mosaic']),
       'ROC CM-32':('m_roc_cm34_static_tex0',['Dust','Mosaic']),'ROC CM-33':('m_roc_cm34_static_tex0',['Dust','Mosaic'])}   # Shawn 27 Nov 02:2x: CM-32 with the CM-34 sets (camo3d.py blocks)   # Shawn 27 Nov 02:1x: the SHAMO (desert) and MAISAIKE (mosaic) sets from his folder   # Shawn 26 Nov 21:5x: optional Woodland camo (camo_hf2e.py)
os.makedirs(S+'/paint',exist_ok=True)
def swatch(f):
    im=Image.open(f).convert('RGB');w,h=im.size;cw,ch=int(w*0.5),int(w*0.5*144/256);x,y=(w-cw)//2,(h-ch)//2;return im.crop((x,y,x+cw,y+ch)).resize((256,144),Image.LANCZOS)
pf=lambda u:''.join(c if c.isalnum() else '_' for c in u)
for u,(tex,schemes) in PAINT.items():
    swatch(f'{V}/models/{tex}.png').save(f'{S}/paint/{pf(u)}@Default.png')
    for sc in schemes:
        assert os.path.exists(f'{S}/{tex}@{sc}.fat'),(tex,sc);swatch((glob.glob(f'{V}/x/*/scheme*/out/{tex}@{sc}.png')+glob.glob(f'{V}/x/*/camo_maps/{tex}@{sc}.png')+glob.glob(f'{V}/x/*/schemes/{tex}@{sc}.png'))[0]).save(f'{S}/paint/{pf(u)}@{sc}.png')
json.dump({u:sc for u,(t,sc) in PAINT.items()},open(S+'/paint-schemes-roc.json','w'),indent=1)
json.dump({'ROC CM-32':['ROC CM-33','ROC CM-34']},open(S+'/paint-groups-roc.json','w'),indent=1)   # 28 Nov: variants follow the CM-32 card's paint choice
mb=sum(os.path.getsize(f'{S}/{f}') for f in os.listdir(S))/1e6
print('ROC stage',n,'files',round(mb,1),'MB;',len(models),'card entries:',', '.join(models))
# ROC audit 28 Nov (Shawn 17:1x "check whether any global optimization changes need to be applied to ROC assets"): the 0.9.8 battle pass rule
# (work/battle-vanilla-1127/plan_tex.py, Osama 27 Nov "Bring them all to vanilla level"): battle textures of a model above the vanilla median of its
# role (MB, vanilla parent's role, /tmp/rocaudit 28 Nov from battle-vanilla-1127 audit data) drop top mip levels of their .fat files (exact, no
# re-encoding) until they fit (+2 %). Only files the battle .fams use and the Armory .fam does not; @Scheme paint sets are left as they are.
import struct,re
BATTLE_TEX_MB={'tk3':9.35,'lsw2':10.7,'uh60m':5.3,'fck1':9.3,'f16a':9.3,'hf2e':13.3,'ah1w':9.3,'mtwv':12.7,'cm12':7.3,'cm11':7.3,'tb2000':10.7,
               'kf6':10.7,'cm34':10.7,'cm33':10.7,'cm32':10.7,'cm21':10.7,'antelope':10.7,'m41d':7.3,'f5f':9.3,'m110a2':9.0,'m60a3':7.3,
               'c130':9.3,'chx2':4.0,'f16v':9.3,'ah64e':9.3,'mirage':9.3,'ec225':9.5,
               'cheetah105':10.7,'roclt':7.3,
               'yongwu':4.0,'yongwu2':4.0}   # Yongwu: its own turret sheets only (the hull sheets are the M60A3's and count in its 7.3)   # ROCLT: M1A1 HC stand-in, MBT role as the CM-11 / M60A3   # Stryker MGS parent: IFV role, as the CM-34
def _hdr(p):b=open(p,'rb').read(28);assert b[:4]==b'FAT1',p;return struct.unpack('<6i',b[4:28])
def _size(p,d):
    w,h,fmt,mips,lin,n=_hdr(p);return sum(((max(1,w>>L)+3)//4)*((max(1,h>>L)+3)//4)*16 for L in range(d,mips))
def _texs(f):return {x['tex'][:-4] for b,ss in read_fam(f) for x in ss if x['tex']}
budget={}
for s,mb in BATTLE_TEX_MB.items():
    st=f'm_roc_{s}';arm=f'{S}/{st}_static.fam'
    if not os.path.exists(arm):continue
    bt=set().union(*[_texs(f) for f in glob.glob(f'{S}/{st}_lo_static*.fam')])-_texs(arm)
    if s in ('yongwu','yongwu2'):bt={t for t in bt if t.startswith(st+'_')}   # never trim the shared M60A3 hull sheets twice
    fs=[f'{S}/{t}{x}.fat' for t in sorted(bt) for x in ('','_n','_mask') if os.path.exists(f'{S}/{t}{x}.fat')]
    drops={p:0 for p in fs};tot=lambda:sum(_size(p,drops[p]) for p in fs);before=tot();tgt=mb*2**20*1.02
    while tot()>tgt:
        cand=[p for p in fs if _hdr(p)[3]-drops[p]>1 and (_hdr(p)[0]>>(drops[p]+1))%4==0 and (_hdr(p)[1]>>(drops[p]+1))%4==0 and _hdr(p)[2] in (25,27)]
        if not cand:break
        p=max(cand,key=lambda p:(_size(p,drops[p]),1 if re.search(r'_(n|mask)\.fat$',p) else 0));drops[p]+=1
    for p,d in drops.items():
        if not d:continue
        b=open(p,'rb').read();w,h,fmt,mips,lin,n=struct.unpack('<6i',b[4:28])
        lv=[((max(1,w>>L)+3)//4)*((max(1,h>>L)+3)//4)*16 for L in range(mips)];assert sum(lv)==n and len(b)==28+n,p
        data=b[28+sum(lv[:d]):];open(p,'wb').write(b'FAT1'+struct.pack('<6i',w>>d,h>>d,fmt,mips-d,lin,len(data))+data)
    if any(drops.values()):budget[s]=(round(before/2**20,1),round(tot()/2**20,1),mb)
print('ROC battle textures to the vanilla role median (MB before, after, median):',budget)

# Taiwan v2 Arsenal models (Osama 4 Dec 2026 20:3x, blue dragons thread: "Yes V2 but they need the layers"): the teammate's Tien Kung III, Kung Feng VI,
# Land Sword II and Hsiung Feng II models with the layer pass (work/tw-models-1204/basic, redone 4 Dec 21:3x after "they are all broken": seller maps as shipped, metal off where the seller has no metal map; famconv, lod2 cut,
# 4 Dec 23:5x ("fix the glass, make it....glass not solid black, and add the layers on it"): job2/ownskin.py (5-step layers on textured + flat-colour parts, seller colours kept; seller glass -> clearGlass 0.1); old set in basic_pre_glass_1204.
# rename_v2.py -> v2/fam + v2/fat). Arsenal only: the v2 cards use the current ROC battle models. Cards: tools/roc/v2_cards_1204.py.
_V2=os.path.expanduser("~")+"/tars/work/ba-dev/replicas/codex/work/tw-models-1204/basic"
_v2f=glob.glob(_V2+"/fam/m_roc_*")+glob.glob(_V2+"/fat/m_roc_*.fat")
for f in _v2f:shutil.copy(f,S)
_rm=json.load(open(H+"/stage/roc-models.json"))
# Shawn1989 6 Dec 16:3x (#roc): "Select the V2 model for Land Sword II, dump the previous version" / "Select the v2 model for HF-III, hide the
# original version": these two cards show the v2 model in the Arsenal and have no separate v2 card (tools/roc/v2_cards_1204.py). Battle models unchanged.
# Osama 20 Dec 2026 03:3x (blue dragons thread): "For ROC, we want to use the V2 of the Tien Kung III and Kung Feng VI": the same for these two.
V2_MAIN={'lsw2','hf2e','tk3','kf6'}
for s,card in {"tk3v2":"ROC Tien Kung III v2","kf6v2":"ROC Kung Feng VI v2","lsw2v2":"ROC Land Sword II v2","hf2ev2":"ROC Hsiung Feng IIE v2"}.items():
    b=s[:-2]
    if b in V2_MAIN:_rm[CARD[b]]['file']=f"m_roc_{s}_static.fam";_rm.pop(card,None)
    else:_rm[card]=dict(_rm[CARD[b]],file=f"m_roc_{s}_static.fam")
json.dump(_rm,open(H+"/stage/roc-models.json","w"),indent=1,ensure_ascii=False)
print("ROC v2 Arsenal models",len(_v2f),"files")
# Cheetah 105 battle sheets (Tim Gery 11 Dec 03:5x #roc: hull near black in battle): rebuild lo tex12/tex2 from the Arsenal sheets, whose masks are right.
import subprocess
subprocess.run([sys.executable,'-I',os.path.join(os.path.dirname(os.path.abspath(__file__)),'cheetah105','lo_from_full_1211.py'),S,H+'/cheetah-lo-backup'],check=True)
# Shawn1989 11 Dec 00:2x (#roc, strange shadow on both front side armour plates of the Cheetah 105): the fixed Arsenal tex9 sheets
# (work/cheetah-shadow-1211/fat) were copied into the stage by hand, so a restage dropped them (found 11 Dec 09:4x). Copy them here.
_cs='/home/sam/tars/work/ba-dev/replicas/codex/work/cheetah-shadow-1211/fat';_cf=sorted(glob.glob(_cs+'/m_roc_cheetah105_static_tex9*.fat'))
assert len(_cf)==4,_cf;[shutil.copy(f,S) for f in _cf];print('Cheetah 105 shadow-fix sheets',len(_cf))

# Clear windows (Osama 28 Dec 2026): last, over every mat.json of the stage. See glass_clear.py.
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)));import glass_clear;print('clear windows',len(glass_clear.run(S)),'files')

# Arsenal texture limit (Lateralus 20 Dec 2026: "hard limit of 4x vanilla budget for arsenal"): this script stages the full-size files.
# Run tools/native-models/arsenal_budget.py fit <both stages> --scope frozen --apply afterwards; a model build stops on an Arsenal model over the limit.
print("NEXT: arsenal_budget.py fit (Arsenal 4x limit) - the stage now holds full-size Arsenal textures")
