#!/usr/bin/env bash
# BA Codex 11 Dec 2026 (Osama 03:2x: "It needs to be built for release", "Animations can sit for now"): after native-full-1211.sh, the
# 173 models with moving parts are built static too (flat, as on 9 Dec; animations later), then all four sets are installed.
set -eu
G=$HOME/.steam/steam/steamapps/common/broken_arrow; N=$HOME/ba-native; B=$N/base-0913d6; ST=$N/full-1211.status
U=$HOME/Unity/Hub/Editor/6000.3.24f1/Editor/Unity
log(){ echo "$(date +%H:%M:%S) $*" | tee -a $ST; }
for p in $(ps -eo pid,args | grep '[S]:.*BrokenArrow.exe' | awk '{print $1}'); do kill $p; done
log "STEP 6 animated models built static"
for s in PLA2 USRU2; do python3 $N/mkset.py $s | tee -a $ST; done
for low in pla2 usru2; do python3 $HOME/ba-build/copy_templates.py $N/rip-all/ExportedProject/Assets $N/fa-native/Assets @$N/$low-templates.txt | tail -1 | tee -a $ST; done
for set in PLA2 USRU2; do low=$(echo $set | tr A-Z a-z)
  rm -rf $N/fa-native/Assets/FA/$set $N/fa-native/Assets/FA/$set.meta $N/fa-native/ServerData/FA_$set
  FA_SET=$set FA_UNITS=$N/$low-config.json FA_IN=$N/in/$low timeout 3600 $U -batchmode -nographics -quit -buildTarget StandaloneWindows64 \
    -projectPath $N/fa-native -executeMethod FANative.BuildRocNative.Run -logFile $N/build-1211-$low.log || true
  log "$set built: $(grep -o "FANATIVE build error='[^']*'" $N/build-1211-$low.log | tail -1) $(du -sh $N/fa-native/ServerData/FA_$set | cut -f1) $(wc -l < $N/fa-native/ServerData/FA_$set/addresses.txt) addresses"
done
rm -rf $G/UserData/FreedomArrow/Native
log "STEP 5 install native"
python3 - $G $B $N <<'P'
import json,sys,hashlib
G,B,N=sys.argv[1:4];U=G+'/UserData'
cfg=[u for s in ('pla','usru','pla2','usru2') for u in json.load(open(N+'/'+s+'-config.json'))['units']]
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
for set in PLA USRU PLA2 USRU2; do cp $N/fa-native/ServerData/FA_$set/* $G/UserData/FreedomArrow/Native/$set/; done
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
