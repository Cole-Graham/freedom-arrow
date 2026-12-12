#!/usr/bin/env bash
# BA Codex 10 Dec 2026: install5 + FANative 0.1.4 stand-in effect links (Osama 10 Dec 23:1x "map effects from the stand ins to the new empty models"):
# writes Native/<set>/standins.txt = "<our address>\t<vanilla ModelFileName>" from the backed-up rows.
# Was install5: BA Codex 9 Dec 2026 (ROC, PLA, USRU + their animated sets PLA2/USRU2 built static; Osama: "do it for all the ROC units and lets test them in armory and in game"): all native ROC models on the PC install.
# Starts from the backups in ~/ba-native/test-backup-1209 (taken before the first test); revert: ~/ba-native/test-revert-1209.sh
set -eu
G=$HOME/.steam/steam/steamapps/common/broken_arrow; B=$HOME/ba-native/test-backup-1209
for p in $(ps -eo pid,args | grep '[B]rokenArrow.exe' | awk '{print $1}'); do kill $p; done
for i in $(seq 30); do ps -eo args | grep -q '[B]rokenArrow.exe' || break; sleep 1; done
python3 - "$G" "$B" <<'P'
import json,sys,hashlib
G,B=sys.argv[1],sys.argv[2];U=G+'/UserData'
import os
SETS=('units','pla','usru','pla2','usru2');SETN=('ROC','PLA','USRU','PLA2','USRU2')
stand={}
cfg={'units':json.load(open(sys.argv[2]+'/../units-config.json'))['units']+json.load(open(sys.argv[2]+'/../pla-config.json'))['units']+json.load(open(sys.argv[2]+'/../usru-config.json'))['units']+json.load(open(sys.argv[2]+'/../pla2-config.json'))['units']+json.load(open(sys.argv[2]+'/../usru2-config.json'))['units']}
units=json.load(open(B+'/units.json'));sd=json.load(open(B+'/skin-donors.json'));tur=json.load(open(B+'/turrets.json'));mod=json.load(open(B+'/models.json'))
for u in cfg['units']:
    # 9 Dec: rows are matched by Name in this install's own units.json, not by the config id. Config ids come from the survey data and
    # 12 TEST UK ids are one higher than in 0.9.11-dev.29 (7034 is FV438 here, not Challenger 1). All rows with the name go native.
    rows=[k for k,r in units.items() if isinstance(r,dict) and r.get('Name')==u['name']]
    if not rows: print('NOT IN THIS INSTALL, skipped:',u['name']); continue
    if rows!=[str(u['unit'])]: print('rows for',u['name'],rows,'(config id',u['unit'],')')
    stand.setdefault(u['address'].split('/')[1],{})[u['address']]=units[rows[0]]['ModelFileName']
    for k in rows: units[k]['ModelFileName']=u['address']; sd['units'].pop(k,None)
    mod.pop(u['name'],None)
    for t in u['turrets']:
        stand.setdefault(t['address'].split('/')[1],{})[t['address']]=tur[str(t['id'])]['ModelFileName'];tur[str(t['id'])]['ModelFileName']=t['address']
for p,d in ((U+'/FreedomArrow/constants/units.json',units),(U+'/FreedomArrow/constants/turrets.json',tur),(U+'/FAModels/models.json',mod),(U+'/FreedomArrow/skin-donors.json',sd)):
    json.dump(d,open(p,'w'),ensure_ascii=False,separators=(',',':'))
T=('UserData/FreedomArrow/skin-donors.json','UserData/FreedomArrow/constants/turrets.json','UserData/FreedomArrow/constants/units.json','UserData/FAModels/models.json')
for name in ('payload-manifest.json','pla-package-manifest.json'):
    d=json.load(open(B+'/'+name));n=0
    def walk(o):
        global n
        if isinstance(o,dict):
            for k,v in list(o.items()):
                kk=k.replace('\\','/')
                if kk in T and isinstance(v,str) and len(v)==64:o[k]=hashlib.sha256(open(G+'/'+kk,'rb').read()).hexdigest();n+=1
                else:walk(v)
        elif isinstance(o,list):
            for v in o:walk(v)
    walk(d);json.dump(d,open(U+'/FreedomArrow/'+name,'w'),ensure_ascii=False);print(name,'hashes',n)
json.dump(stand,open(G+'/../fa-standins.json','w'),indent=1)
print('stand-ins',{k:len(v) for k,v in stand.items()})
print('native units',len(cfg['units']),'turret rows',sum(len(u['turrets']) for u in cfg['units']))
P
cp $HOME/ba-native/loader/out/FANative.dll $G/Mods/FANative.dll
[ -f $B/FAModels.dll ] || cp -p $G/Mods/FAModels.dll $B/FAModels.dll; [ -f $B/FAAssets-manifest.json ] || cp -p $G/UserData/FAAssets/manifest.json $B/FAAssets-manifest.json
cp $HOME/ba-native/famodels-src/out/FAModels.dll $G/Mods/FAModels.dll
python3 - $G $B <<'Q'
import json,sys,hashlib
G,B=sys.argv[1],sys.argv[2]
h=lambda f:hashlib.sha256(open(G+'/'+f,'rb').read()).hexdigest()
d=json.load(open(B+'/FAAssets-manifest.json'))
def w(o):
    if isinstance(o,dict):
        for k,v in list(o.items()):
            if k=='Mods/FAModels.dll' and isinstance(v,str) and len(v)==64:o[k]=h(k)
            else:w(v)
    elif isinstance(o,list):
        for v in o:w(v)
w(d);json.dump(d,open(G+'/UserData/FAAssets/manifest.json','w'),indent=1,ensure_ascii=False)
for n in ('payload-manifest.json','pla-package-manifest.json'):
    p=G+'/UserData/FreedomArrow/'+n;d=json.load(open(p))
    def w2(o):
        if isinstance(o,dict):
            for k,v in list(o.items()):
                if k in('Mods/FAModels.dll','UserData/FAAssets/manifest.json') and isinstance(v,str) and len(v)==64:o[k]=h(k)
                else:w2(v)
        elif isinstance(o,list):
            for v in o:w2(v)
    w2(d);json.dump(d,open(p,'w'),ensure_ascii=False)
print('FAModels pinned')
Q
for set in ROC PLA USRU PLA2 USRU2; do rm -rf $G/UserData/FreedomArrow/Native/$set; mkdir -p $G/UserData/FreedomArrow/Native/$set; cp $HOME/ba-native/fa-native/ServerData/FA_$set/* $G/UserData/FreedomArrow/Native/$set/; done
python3 - $G <<'S'
import json,sys
G=sys.argv[1];st=json.load(open(G+'/../fa-standins.json'))
for k,v in st.items():open(G+'/UserData/FreedomArrow/Native/'+k+'/standins.txt','w').write(''.join(f'{a}\t{b}\n' for a,b in sorted(v.items())));print('standins',k,len(v))
S
du -sh $G/UserData/FreedomArrow/Native/*; echo INSTALLED
