"""Native PLA (plain units) build inputs on the PC: ~/ba-native/in/pla (links to the installed FAModels files + flattened materials) and
~/ba-native/pla-config.json for BuildRocNative.cs (FA_SET=PLA, holder layout). Templates from ~/ba-native/rip-all."""
import json,os,re,glob
H=os.path.expanduser('~/ba-native');S=os.path.expanduser('~/.steam/steam/steamapps/common/broken_arrow/UserData/FAModels/')
A=H+'/rip-all/ExportedProject/Assets';D=H+'/in/pla';os.makedirs(D,exist_ok=True)
U=json.load(open(H+'/pla-plain.json'))
idx={}
for r,_,fs in os.walk(A+'/Resources_moved/ModelPrefabs'):
    if '/Turrets' in r: continue   # 9 Dec: turret prefabs have no UnitPrefabRoot (ZBD-86 matched Turrets/RU_BMD2_base, 'Couldn''t load unit')
    for f in fs:
        if f.endswith('.prefab'):idx.setdefault(f[:-7].lower(),[]).append(os.path.relpath(os.path.join(r,f),A))
norm=lambda x:re.sub(r'[^a-z0-9]','',x.lower())
nidx={}
for k,v in idx.items():nidx.setdefault(norm(k),[]).extend(v)
ALIAS={'us_c-130_harvest_hawk':'us_kc130_harvesthawk','ru_bmd_2_base':'ru_bmd2'}   # export name differs from the game address
def find(addr):
    leaf=addr.replace('\\','/').split('/')[-1].lower();leaf=ALIAS.get(leaf,leaf);c=idx.get(leaf,[]) or nidx.get(norm(leaf),[])
    if len(c)>1:c=[x for x in c if '/'.join(addr.replace('\\','/').lower().split('/')[:-1]) in x.lower()] or c
    return c[0] if c else None
def flat(mjpath,out):
    d=json.load(open(mjpath));items=[]
    for k,v in d.items():
        if v.get('cockpitDonor'):
            fb=v.get('fallback') or {};v={**v,**fb};v.setdefault('clearGlass',True);v.setdefault('opacity',0.025)
        items.append(dict(key=k,metallic=v.get('metallic',0),smoothness=v.get('smoothness',0),cutoff=v.get('cutoff',0.5),alpha=v.get('alpha','OPAQUE'),
            clearGlass=bool(v.get('clearGlass')),opacity=v.get('opacity',1.0),preserveSpecular=bool(v.get('preserveSpecular')),emissive=v.get('emissive') or [0,0,0],
            metallicRemap=v.get('metallicRemap') or [0,1],smoothnessRemap=v.get('smoothnessRemap') or [0,1]))
    json.dump(dict(items=items),open(out,'w'))
def link(f):
    if os.path.exists(S+f) and not os.path.exists(D+'/'+f):os.symlink(S+f,D+'/'+f)
slug=lambda n:re.sub(r'[^a-z0-9]+','',n.lower().replace('pla ','').replace('catalogue','cat'))[:40]
cfg=[];miss=[]
for u in U:
    e=u['entry'];b=find(u['body'])
    if not b:miss.append((u['name'],u['body']));continue
    fams=[e['battle']]+e.get('lods',[]) if e.get('battle') else [e['file']]
    for f in fams:
        link(f);stem=f[:-4]
        if os.path.exists(S+stem+'.mat.json'):flat(S+stem+'.mat.json',D+'/'+stem+'.matflat.json')

        d=json.load(open(S+stem+'.mat.json')) if os.path.exists(S+stem+'.mat.json') else {}
        for k in d:
            t=k.split('|')[0]
            if t:
                for suf in ('','_n','_mask'):link(t[:-4]+suf+'.fat')
    cfg.append(dict(name=u['name'],unit=u['unit'],slug=slug(u['name']),address='FA/PLA/'+slug(u['name']),body='Assets/Rip/'+b,fams=fams,
        yaw=e.get('yaw',0),scale=e.get('scale',1),offset=e.get('offset',[0,0,0]),dustPoint=e.get('dustPoint',[]),turrets=[],holder=True,keep=e.get('keep','')))
json.dump(dict(units=cfg),open(H+'/pla-config.json','w'),indent=1)
open(H+'/pla-templates.txt','w').write('\n'.join(sorted(set(c['body'][11:] for c in cfg))))
print(len(cfg),'units; missing templates',miss);print(len(os.listdir(D)),'input files')
