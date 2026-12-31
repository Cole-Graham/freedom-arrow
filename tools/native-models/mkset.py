"""Native build inputs for one set of plain FA models (only a root part, no _faa_ animation files, no variants), on the PC:
~/ba-native/in/<set> (links to the installed FAModels files + flattened materials), ~/ba-native/<set>-config.json for BuildRocNative.cs
(FA_SET=<SET>, holder layout) and <set>-templates.txt. Templates from ~/ba-native/rip-all.
Usage: mkset.py SET   (PLA = the PLA units; USRU = every other non-ROC FA model; PLA2/USRU2 = their animated models, built static). Input: pla-units.json from survey.py."""
import json,os,re,glob,sys
import glass_map   # which vanilla glass each aircraft canopy gets
import surface     # shine and window values that differ from the model's own file
SET=sys.argv[1].upper();low=SET.lower()
H=os.environ.get('FA_NATIVE_HOME') or os.path.expanduser('~/ba-native');   # FA_NATIVE_HOME: a test copy (13 Dec Armory split test)
S=os.path.expanduser('~/.steam/steam/steamapps/common/broken_arrow/UserData/FAModels/')
A=H+'/rip-all/ExportedProject/Assets';D=H+'/in/'+low;os.makedirs(D,exist_ok=True)
plain=lambda u:u['bones']==['root'] and '_faa_' not in json.dumps(u['entry']) and not u['entry'].get('variants')
# PLA2/USRU2 (9 Dec, Osama: "Just build it and ignore the animations"): the models with moving parts, built static (flat=True).
# Models with loadout variants stay on FAModels: a native model has no per-option swap.
ANIM=SET.endswith('2');pla=SET.startswith('PLA')   # 13 Dec (Lateralus 0.9.13b): PLA2/USRU2 no longer flat: parts go on their bones (BuildRocNative.AttachToBones)
pick=(lambda u:not plain(u) and not u['entry'].get('variants')) if ANIM else plain
U=[u for u in json.load(open(H+'/pla-units.json')) if pick(u) and (u['name'].startswith('PLA ')==pla)]
idx={}
for r,_,fs in os.walk(A+'/Resources_moved/ModelPrefabs'):
    if '/Turrets' in r: continue   # 9 Dec: turret prefabs have no UnitPrefabRoot (ZBD-86 matched Turrets/RU_BMD2_base, 'Couldn''t load unit')
    for f in fs:
        if f.endswith('.prefab'):idx.setdefault(f[:-7].lower(),[]).append(os.path.relpath(os.path.join(r,f),A))
norm=lambda x:re.sub(r'[^a-z0-9]','',x.lower())
nidx={}
for k,v in idx.items():nidx.setdefault(norm(k),[]).extend(v)
ALIAS={'us_c-130_harvest_hawk':'us_kc130_harvesthawk','ru_bmd_2_base':'ru_bmd2','ru_bmp3':'ru_bmp3_base','ru_t72b':'ru_t72b_base'}   # export name differs from the game address
def find(addr):
    leaf=addr.replace('\\','/').split('/')[-1].lower();leaf=ALIAS.get(leaf,leaf);c=idx.get(leaf,[]) or nidx.get(norm(leaf),[])
    if len(c)>1:c=[x for x in c if '/'.join(addr.replace('\\','/').lower().split('/')[:-1]) in x.lower()] or c
    return c[0] if c else None
def flat(mjpath,out):
    d=json.load(open(mjpath)) if os.path.exists(mjpath) else {};items=[]
    for k,v in d.items():
        if v.get('cockpitDonor'):
            fb=v.get('fallback') or {};v={**v,**fb};v.setdefault('clearGlass',True);v.setdefault('opacity',0.025)
        items.append(dict(key=k,metallic=v.get('metallic',0),smoothness=v.get('smoothness',0),cutoff=v.get('cutoff',0.5),alpha=v.get('alpha','OPAQUE'),
            clearGlass=bool(v.get('clearGlass')),opacity=v.get('opacity',1.0),preserveSpecular=bool(v.get('preserveSpecular')),emissive=v.get('emissive') or [0,0,0],
            metallicRemap=v.get('metallicRemap') or [0,1],smoothnessRemap=v.get('smoothnessRemap') or [0,1]))
        if v.get('sourceCanopy'):items[-1]['sourceCanopy']=True   # optional keys only when set: a changed input file rebuilds the unit
        g=glass_map.donor(os.path.basename(out)[:-13],k,bool(v.get('clearGlass') or v.get('sourceCanopy')))
        if g and glass_map.own_film(os.path.basename(out)[:-13]):items[-1]['ownFilm']=True
        if g:items[-1]['donor']=g   # vanilla glass copied at build (glass_map.py, glass-donors/)
    surface.apply(os.path.basename(out)[:-13],items);json.dump(dict(items=items),open(out,'w'))
# 12 Dec (Lateralus: J-31 Armory model all white in dev.10): the textures a .fam's own sub-meshes name are linked too. Only the
# .mat.json keys were linked, so a texture used by the mesh but not listed there (J-31 body, its borrowed J-35N wing sheet, Z-9 body,
# K21 105) never reached the builder, and BuildRocNative.Fat() made those materials without a colour map (white).
import struct
def famtex(path,bones=None):   # bones: a set that gets the part names
    d=open(path,'rb').read();assert d[:4]==b'FAM1',path;o=4;out=set()
    np_=struct.unpack_from('<i',d,o)[0];o+=4
    for _ in range(np_):
        n=struct.unpack_from('<i',d,o)[0];o+=4+n;ns=struct.unpack_from('<i',d,o)[0];o+=4;bones is None or bones.add(d[o-4-n:o-4].decode())
        for _ in range(ns):
            n=struct.unpack_from('<i',d,o)[0];o+=4;t=d[o:o+n].decode();o+=n+16
            nv=struct.unpack_from('<i',d,o)[0];o+=4+nv*32;ni=struct.unpack_from('<i',d,o)[0];o+=4+ni*4
            if t:out.add(t)
    return out
def turretpart(path):b=set();famtex(path,b);return bool(b-{'root'})
def link(f):
    if os.path.exists(S+f) and not os.path.exists(D+'/'+f):os.symlink(S+f,D+'/'+f)
slug=lambda n:re.sub(r'[^a-z0-9]+','',n.lower().replace('pla ','').replace('catalogue','cat'))[:40]
# Loadout weapons hang on the stand-in's bones turret_<n>. MOUNTS puts those bones onto our model's own pylons (metres from the model's origin: x right, y up, z forward), in battle and in the Armory.
# Tiger HAP v2 (Osama 28 Dec 2026: "hellfires added to tiger"): the AH-1W's pylons are 1.00 and 1.59 m out, the Tiger's 1.42 and 2.01 m; the seller's fixed pods are off the model.
MOUNTS={'FR Tiger HAP v2':'turret_1=-1.415,1.72,0.13;turret_2=1.415,1.72,0.13;turret_3=-2.005,1.57,0.13;turret_4=2.005,1.57,0.13'}
# Rotors (Osama 30 Dec 2026: "in live we have basic rigging like helo rotors and turrets", Virgil V568, V571): the .fam has the blades as parts named after the stand-in's rotor joints; the joints go to our hubs and the game's own
# Torque component turns them, no script. The tail joint of the AH-6 is canted, ours stands straight: angles 0,0,0. Only in battle: the Armory needs no rigging.
ROTORS={'TEST UK Lynx AH':'rot_blade_1=0,2.8,0.545;tail=-0.475,2.515,-6.76','TEST UK Scout AH.1':'rot_blade_1=0,2.48,1.15;tail1=-0.325,2.035,-4.735,0,0,0',
 'ROC EC225':'rot_blade_1=-0.062,3.745,2.14,2.42,0,0;tail=0.34,3.058,-6.9,0,0,0'}   # EC225 (Osama 30 Dec 2026 21:58, Virgil V590): its disc leans 2.4 degrees forward, the joint too, or it wobbles. The Dutch Cougar uses the same model
# Muzzle point of the main gun on our own barrel end, not the stand-in's (Virgil V612, 30 Dec 2026: the turrets of these tanks turn now, sorted by him). Only in battle, as the rotors.
ROTORS|={'PLA ZTZ-99A':'shell_spawn_0_0=-0.008,1.942,5.102',
 'PLA ZTZ-99A GL-6 APS (ZTZ-99B)':'shell_spawn_0_0=-0.001,1.720,5.103',
 'PLA ZTZ-99A Full Upgrade Package (ZTZ-99B2)':'shell_spawn_0_0=0.009,1.696,5.103',
 'PLA ZTZ-96B GL-6 APS (ZTZ-96B1)':'shell_spawn_0_0=0.001,1.778,5.050',
 'PLA ZTZ-98':'shell_spawn_0_0=-0.000,1.806,5.350'}
# Euro units stand still in the Armory (Osama 30 Dec 2026 21:50 "turn off the animations for euro in the Armory", Virgil V589): an Armory model with a turret part of its own is built in one piece (flat). FAModels.AttachNative hangs a
# part named after a joint on that joint when the Armory model is in place before the unit is finished (a card shown the second time), and there the game's idle list turns it. The 'still' units have an empty idle list.
EURO=re.compile(r'(TEST )?(UK|DE|FR|IT|NL|NLDE) ')
# parts.json (Osama 29 Dec 2026, his British packs): models whose armour and weapon choices show: joints, kits under the nodes the armour rows name, stations and turret prefabs of our own (BuildRocNative.AddParts).
PF=os.path.join(os.path.dirname(os.path.abspath(__file__)),'parts.json');PARTS=json.load(open(PF))['units'] if os.path.exists(PF) else {}
cfg=[];miss=[]
for u in U:
    e=u['entry'];b=find(u['body'])
    if not b:miss.append((u['name'],u['body']));continue
    # 13 Dec (Osama: "remove armory from battle lods ... don't touch the Armory models as they are displayed in the Armory"): the battle
    # address holds only the battle model and its lighter levels. A unit with its own FAModels Armory model ('file') also gets a second,
    # Armory-only address <address>_armory with that model alone; FANative asks for it when the menu's model builder (Armory, deck
    # builder) loads the unit, never in battle. (11-12 Dec the Armory model was the battle address's top level, so its mesh and textures
    # loaded in every battle: China native 10.5 GB -> 3.6 GB without it.)
    fams=[e['battle']]+e.get('lods',[]) if e.get('battle') else [e['file']]
    arm=bool(e.get('battle')) and e.get('file') and e['file']!=e['battle'] and os.path.exists(S+e['file'])
    pt=PARTS.get(u['name']);fine=''
    if pt and arm:   # Armory kits (Virgil V355, 29 Dec 2026): m_X_xa_PART.fam beside the battle kit m_X_x_PART.fam goes into the Armory prefab under the same node; FANative 0.4.2 puts it in the battle kit's place. All kits of a unit or none
        k=[(x.split('=')[0],x.split('=')[1].split(',')[0].replace('_x_','_xa_')) for x in pt['parts'].split(';') if x];n=[a for _,a in k if a and os.path.exists(S+a)]
        if n and len(n)<sum(1 for _,a in k if a):raise SystemExit(f"{u['name']}: Armory kits missing: {[a for _,a in k if a and a not in n]}")
        lone=[f for f in os.listdir(S) if f.startswith(e['file'].replace('_static.fam','_xa_')) and f.endswith('.fam') and f not in n]
        if lone:raise SystemExit(f"{u['name']}: Armory kits without a battle kit of the same name: {lone}")
        if n:fine=';'.join(f"{q.removesuffix('@body')}={a}" for q,a in k)   # @body: the joint a hull kit rocks with in a match; the Armory file hangs on no joint
    more=[f for p in ([pt['parts']]+[t['parts'] for t in pt['turrets']] if pt else []) for x in p.split(';') if x for f in x.split('=')[1].split(',') if f]+[x.split('=')[1] for x in fine.split(';') if x.split('=')[-1]]
    for f in fams+([e['file']] if arm else [])+more:
        link(f);stem=f[:-4]
        if os.path.exists(S+stem+'.mat.json') or stem in surface.OVER:flat(S+stem+'.mat.json',D+'/'+stem+'.matflat.json')

        d=json.load(open(S+stem+'.mat.json')) if os.path.exists(S+stem+'.mat.json') else {}
        for t in {k.split('|')[0] for k in d}|(famtex(S+f) if os.path.exists(S+f) else set()):
            if t:
                for suf in ('','_n','_mask'):link(t[:-4]+suf+'.fat')
    c=dict(name=u['name'],unit=u['unit'],slug=slug(u['name']),address='FA/'+SET+'/'+slug(u['name']),body='Assets/Rip/'+b,fams=fams,
        yaw=e.get('yaw',0),scale=e.get('scale',1),offset=e.get('offset',[0,0,0]),dustPoint=e.get('dustPoint',[]),turrets=[],holder=True,flat=False,armory=False,keep=e.get('keep',''))
    if u['name'] in MOUNTS|ROTORS:c['mounts']=(MOUNTS|ROTORS)[u['name']]
    if pt:
        if pt['mounts']:c['mounts']=pt['mounts']
        if pt['parts']:c['parts']=pt['parts']
        if any(t['parts'] for t in pt['turrets']) or pt['parts']:c['keep']='FAO_'
        c['turrets']=[dict(id=-(10*u['unit']+i),address='FA/'+SET+'/t_'+t['tag'],template=t['template'],parts=t['parts'],mounts=t['mounts'],**({'still':True} if pt.get('still') else {})) for i,t in enumerate(pt['turrets'])]
        if pt.get('still'):c['still']=True   # BuildRocNative.Still
    cfg.append(c)
    if arm:cfg.append({**{k:v for k,v in c.items() if k not in('parts','still') and not(k=='mounts' and u['name'] in ROTORS)},**({'parts':fine} if fine else {}),'turrets':[],'slug':c['slug']+'_armory','address':c['address']+'_armory','fams':[e['file']],'armoryOnly':True,**({'unrig':True} if c.get('still') and '@' in fine else {}),**({'whole':True} if pt and pt.get('whole') else {}),**({'flat':True} if EURO.match(u['name']) and not c.get('still') and turretpart(S+e['file']) else {})})
json.dump(dict(units=cfg),open(H+'/'+low+'-config.json','w'),indent=1)
open(H+'/'+low+'-templates.txt','w').write('\n'.join(sorted(set(c['body'][11:] for c in cfg))))
print(sum(1 for c in cfg if not c.get('armoryOnly')),'units,',sum(1 for c in cfg if c.get('armoryOnly')),'with an Armory-only address; missing templates',miss);print(len(os.listdir(D)),'input files')
