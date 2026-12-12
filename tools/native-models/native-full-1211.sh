#!/usr/bin/env bash
# BA Codex 11 Dec 2026 (Osama 02:5x: "I want to be able to test the build that has all natively loaded models ... paint schemes ...
# animations ... sound effects ... fire effects"). Hybrid test install on this PC: dev.6 + Models & music 0.2.162, every static FA model
# (no moving parts, no loadout variants) rebuilt native from the 0.2.162 files; animated and variant models stay on FAModels.
# Steps print "STEP n"; result in ~/ba-native/full-1211.status. Revert: reinstall from the launcher.
set -eu
G=$HOME/.steam/steam/steamapps/common/broken_arrow; N=$HOME/ba-native; P=$N/pkg; B=$N/base-0913d6; ST=$N/full-1211.status
U=$HOME/Unity/Hub/Editor/6000.3.24f1/Editor/Unity
log(){ echo "$(date +%H:%M:%S) $*" | tee -a $ST; }
: > $ST
for p in $(ps -eo pid,args | grep '[S]:.*BrokenArrow.exe' | awk '{print $1}'); do kill $p; done
log "STEP 1 install dev.6 + Assets 0.2.162"
rm -rf $G/UserData/FreedomArrow/Native; rm -f $G/Mods/FANative.dll $G/Mods/FAFrameLog.dll
python3 - $G $P <<'P'
import zipfile,sys
G,P=sys.argv[1],sys.argv[2]
for f in ('FreedomArrow-Assets-0.2.162.bamod','FreedomArrow-0.9.13-dev.6.bamod'):
    z=zipfile.ZipFile(P+'/'+f);n=[x for x in z.namelist() if not x.endswith('/') and x not in ('mod.json','README.md')]
    z.extractall(G,n);print(f,len(n),'files')
P
mkdir -p $B
cp -p $G/UserData/FreedomArrow/constants/units.json $G/UserData/FreedomArrow/constants/turrets.json $G/UserData/FAModels/models.json \
      $G/UserData/FreedomArrow/skin-donors.json $G/UserData/FreedomArrow/payload-manifest.json $G/UserData/FreedomArrow/pla-package-manifest.json $B/
cp -p $G/Mods/FAModels.dll $B/FAModels.dll; cp -p $G/UserData/FAAssets/manifest.json $B/FAAssets-manifest.json
log "STEP 2 survey"
python3 - $G $N <<'P'
import json,sys
G,N=sys.argv[1],sys.argv[2]
gd=json.load(open(N+'/pla-gamedata.json'))
for k,r in json.load(open(G+'/UserData/FreedomArrow/constants/units.json')).items():
    if isinstance(r,dict) and r.get('Name') and r.get('ModelFileName'):gd['units'][r['Name']]={'Id':int(k),'ModelFileName':r['ModelFileName']}
json.dump(gd,open(N+'/pla-gamedata.json','w'))
P
sed -e "s#test-backup-1209/models.json#base-0913d6/models.json#" -e "s#if k.startswith('ROC '):st\['roc (done)'\]+=1;continue#pass#" $N/survey.py > $N/survey-1211.py
python3 $N/survey-1211.py | tee -a $ST
log "STEP 3 configs"
for s in PLA USRU; do python3 $N/mkset.py $s | tee -a $ST; done
log "STEP 4 Unity builds"
for low in pla usru; do python3 $HOME/ba-build/copy_templates.py $N/rip-all/ExportedProject/Assets $N/fa-native/Assets @$N/$low-templates.txt | tail -1 | tee -a $ST; done
for set in PLA USRU; do low=$(echo $set | tr A-Z a-z)
  rm -rf $N/fa-native/Assets/FA/$set $N/fa-native/Assets/FA/$set.meta $N/fa-native/ServerData/FA_$set
  FA_SET=$set FA_UNITS=$N/$low-config.json FA_IN=$N/in/$low timeout 3600 $U -batchmode -nographics -quit -buildTarget StandaloneWindows64 \
    -projectPath $N/fa-native -executeMethod FANative.BuildRocNative.Run -logFile $N/build-1211-$low.log || true
  log "$set built: $(grep -o "FANATIVE build error='[^']*'" $N/build-1211-$low.log | tail -1) $(du -sh $N/fa-native/ServerData/FA_$set | cut -f1) $(wc -l < $N/fa-native/ServerData/FA_$set/addresses.txt) addresses"
done
log "STEP 5 install native"
python3 - $G $B $N <<'P'
import json,sys,hashlib
G,B,N=sys.argv[1:4];U=G+'/UserData'
cfg=json.load(open(N+'/pla-config.json'))['units']+json.load(open(N+'/usru-config.json'))['units']
units=json.load(open(B+'/units.json'));sd=json.load(open(B+'/skin-donors.json'));mod=json.load(open(B+'/models.json'))
stand={};n=0
for u in cfg:
    rows=[k for k,r in units.items() if isinstance(r,dict) and r.get('Name')==u['name']]
    if not rows: print('NOT IN THIS INSTALL, skipped:',u['name']); continue
    stand.setdefault(u['address'].split('/')[1],{})[u['address']]=units[rows[0]]['ModelFileName']
    for k in rows: units[k]['ModelFileName']=u['address']; sd.get('units',{}).pop(k,None)
    mod.pop(u['name'],None);n+=1
for p,d in ((U+'/FreedomArrow/constants/units.json',units),(U+'/FAModels/models.json',mod),(U+'/FreedomArrow/skin-donors.json',sd)):
    json.dump(d,open(p,'w'),ensure_ascii=False,separators=(',',':'))
for k,v in stand.items():
    import os;os.makedirs(U+'/FreedomArrow/Native/'+k,exist_ok=True)
    open(U+'/FreedomArrow/Native/'+k+'/standins.txt','w').write(''.join(f'{a}\t{b}\n' for a,b in sorted(v.items())))
print('native units',n,'left on FAModels',sum(1 for v in mod.values() if isinstance(v,dict)))
P
for set in PLA USRU; do cp $N/fa-native/ServerData/FA_$set/* $G/UserData/FreedomArrow/Native/$set/; done
cp $N/loader/out/FANative.dll $G/Mods/FANative.dll; cp $N/famodels-src/out/FAModels.dll $G/Mods/FAModels.dll
python3 - $G $B <<'P'
import json,sys,hashlib
G,B=sys.argv[1],sys.argv[2]
h=lambda f:hashlib.sha256(open(G+'/'+f,'rb').read()).hexdigest()
T=('UserData/FreedomArrow/skin-donors.json','UserData/FreedomArrow/constants/units.json','UserData/FAModels/models.json','Mods/FAModels.dll','UserData/FAAssets/manifest.json')
def fix(path,src):
    d=json.load(open(src));c=[0]
    def w(o):
        if isinstance(o,dict):
            for k,v in list(o.items()):
                kk=k.replace('\\','/')
                if kk in T and isinstance(v,str) and len(v)==64:o[k]=h(kk);c[0]+=1
                else:w(v)
        elif isinstance(o,list):
            for v in o:w(v)
    w(d);json.dump(d,open(path,'w'),ensure_ascii=False);print(path.split('/')[-1],'hashes',c[0])
fix(G+'/UserData/FAAssets/manifest.json',B+'/FAAssets-manifest.json')
for n in ('payload-manifest.json','pla-package-manifest.json'):fix(G+'/UserData/FreedomArrow/'+n,B+'/'+n)
P
du -sh $G/UserData/FreedomArrow/Native/* | tee -a $ST
log "ALLDONE"
