"""Spread Shawn's 6 ROC faces over the ROC infantry cards (Shawn1989 12 Dec 2026, #roc: 13:38 "add them to all the ROC infantry models
including marines and reservists"; 14:05 "Do not change anything on ASSC A and Marine SF for now"; 14:24 "A" = the 8 other bodies, two
random faces per squad, the current face kept in the mix). Head 0 = the body's current head (roc_KEY_*), 1-6 = roc_KEY_fN_*.
FAModels shows a card's main body on soldiers 0, 2, 4... and its alt body on soldiers 1, 3, 5...; crews use the main body only.
Cards whose main body is ASSC A or Marine SF keep their main body; their alt body (ASSC B) may take a face. Fixed seed.
usage: python assign_faces2.py RULES.json"""
import json,random,sys,re
p=sys.argv[1];R=json.load(open(p))
FACES={'infantry','infjp','reservist','reservist2','marine','sf4','sf2','assc_b'}   # bodies that take the faces (not assc_a, marinesf)
def key(lods):return re.match(r'roc_(.+?)(_f\d)?_0\.fas$',lods[0]).group(1)
def lods(k,h):return [f'roc_{k}_{l}.fas' if h==0 else f'roc_{k}_f{h}_{l}.fas' for l in range(3)]
rng=random.Random(1212);used={h:0 for h in range(7)}
def pick(avoid=None):
    lo=min(used.values());c=[h for h in range(7) if used[h]==lo and h!=avoid] or [h for h in range(7) if h!=avoid];h=rng.choice(c);used[h]+=1;return h
for r in sorted(R,key=lambda r:r['unitId']):
    mk=key(r['lods']);ak=key(r['alt']) if r.get('alt') else None;a=None
    if mk in FACES:a=pick();r['lods']=lods(mk,a)
    if r.get('crew'):continue
    if ak in FACES:r['alt']=lods(ak,pick(a if ak==mk else None))
    elif ak is None and mk in FACES:
        r['alt']=lods(mk,pick(a))
        if r.get('cutout'):r['altCutout']=True   # SF Snipers ghillie: the alt copy of a cut-out body is cut out too
json.dump(R,open(p,'w'),indent=1,ensure_ascii=False);open(p,'a').write('\n')
for r in sorted(R,key=lambda r:r['unitId']):print(r['unitId'],'crew ' if r.get('crew') else 'squad',r['lods'][0],(r.get('alt') or ['-'])[0])
print('face use (0 = current):',used)
