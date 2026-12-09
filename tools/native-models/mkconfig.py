"""Native ROC build list from roc-units.json + the ripped project's prefabs (run on the PC). Writes units-config.json for BuildRocNative.cs.
Body = unit ModelFileName prefab. Turrets: only rows used by ROC units alone (2900xxx), templated on their vanilla turret prefab."""
import json,os,sys,re
A=os.path.expanduser('~/ba-native/rip-units2/ExportedProject/Assets');R=json.load(open(sys.argv[1]))
idx={}
for r,_,fs in os.walk(A+'/Resources_moved/ModelPrefabs'):
    for f in fs:
        if f.endswith('.prefab'):idx.setdefault(f[:-7].lower(),[]).append(os.path.relpath(os.path.join(r,f),A))
def find(addr):
    leaf=addr.split('/')[-1].lower();c=idx.get(leaf,[])
    if len(c)>1:c=[x for x in c if '/'.join(addr.lower().split('/')[:-1]) in x.lower()] or c
    return c[0] if c else None
slug=lambda n:re.sub(r'[^a-z0-9]+','',n.lower().replace('roc ',''))
out=[];miss=[]
for u in R:
    e=u['entry'];b=find(u['body'])
    if not b:miss.append(('body',u['name'],u['body']));continue
    tur=[]
    for tid,tn,tm,nunits in u['turrets']:
        if tid<2900000:continue
        p=find(tm)
        if not p:miss.append(('turret',u['name'],tm));continue
        tur.append(dict(id=tid,template='Assets/Rip/'+p,address=f'FA/ROC/T{tid}'))
    out.append(dict(name=u['name'],unit=u['unit'],slug=slug(u['name']),address='FA/ROC/'+slug(u['name']),body='Assets/Rip/'+b,
        fams=[e['battle']]+e.get('lods',[]),yaw=e.get('yaw',0),scale=e.get('scale',1),offset=e.get('offset',[0,0,0]),dustPoint=e.get('dustPoint',[]),turrets=tur))
json.dump(dict(units=out),open(sys.argv[2],'w'),indent=1)
print(len(out),'units;',sum(len(x['turrets']) for x in out),'turret prefabs; missing',miss)
print(sorted(set(x['body'] for x in out)|set(t['template'] for x in out for t in x['turrets'])))
