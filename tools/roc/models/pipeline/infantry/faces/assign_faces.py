"""Spread Shawn's 6 ROC faces (Shawn1989, 12 Dec 2026, #roc: "replace some of the current infantry model's face and randomly arrange
these faces to different models") over the cards that use the ROC Infantry body. Heads: 0 = the current head (roc_infantry_*), 1-6 =
roc_infantry_f1..f6_*. A squad card shows its main body on soldiers 0, 2, 4... and its alt body on soldiers 1, 3, 5... (FAModels
InfantryBodies.cs: every second soldier), so each squad gets two different heads. Vehicle crews (rule crew) take the main body only.
Fixed seed, so a re-run gives the same arrangement. Every head is used at least twice. usage: python assign_faces.py RULES.json"""
import json,random,sys
p=sys.argv[1];R=json.load(open(p))
def lods(h):return [f'roc_infantry_{l}.fas' if h==0 else f'roc_infantry_f{h}_{l}.fas' for l in range(3)]
cards=[r for r in R if r['lods'][0] in ('roc_infantry_0.fas',) or r['lods'][0].startswith('roc_infantry_f')]
squads=[r for r in cards if not r.get('crew')];crews=[r for r in cards if r.get('crew')]
rng=random.Random(1212)
while True:
    pool=list(range(7))*2;pool+=rng.sample(range(7),2*len(squads)+len(crews)-len(pool));rng.shuffle(pool)
    pairs=[(pool[2*i],pool[2*i+1]) for i in range(len(squads))]
    if all(a!=b for a,b in pairs):break
for r,(a,b) in zip(sorted(squads,key=lambda r:r['unitId']),pairs):
    r['lods']=lods(a);r['alt']=lods(b);r.pop('altCutout',None)
for r,h in zip(sorted(crews,key=lambda r:r['unitId']),pool[2*len(squads):]):
    r['lods']=lods(h);r.pop('alt',None)
json.dump(R,open(p,'w'),indent=1,ensure_ascii=False);open(p,'a').write('\n')
for r in sorted(cards,key=lambda r:r['unitId']):print(r['unitId'],'crew' if r.get('crew') else 'squad',r['lods'][0],r.get('alt',['-'])[0])
