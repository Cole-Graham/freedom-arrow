#!/usr/bin/env python3
"""kd.py RUNDIR: value killed and lost by the kind of ground unit (each kill goes to the last shooter of that round whose target it was)"""
import json,sys,collections,math
R='/home/sam/tars/work/ba-dev/replicas/codex/work/ai-sim-1222/';d=sys.argv[1]
U={u['Id']:u for u in json.load(open(R+'tables/Units.json'))};info={}
for l in open(d+'/ai-track.jsonl'):
    try:j=json.loads(l)
    except Exception:continue
    if 'bot' in j:
        for u in j['units']: info.setdefault(u[1],[]).append((j['t'],u[3],u[6],u[2]))
S=[]
for l in open(d+'/match.log'):
    if l.startswith('S '):
        x={}
        for q in l.split()[2:]:
            a=q.split(':')
            if len(a)>5 and float(a[5])>0:x[int(a[0])]=int(a[1]=='E'),int(a[2])
        S.append((int(l.split()[1]),x))
last={}
for t,x in S:
    for e,v in x.items():last[e]=(t,v)
end=S[-1][0];sh=collections.defaultdict(list);hit={}
for l in open(d+'/shots.jsonl'):
    try:j=json.loads(l)
    except Exception:continue
    if j['kind']=='shot':sh[j['data']['ammo']].append((j['t'],j['data']['shooter']))
    elif j['kind']=='hit':hit[j['data']['target']['e']]=(j['t'],j['data'])
K=collections.Counter();L=collections.Counter();N=collections.Counter()
def kind(e,fid):
    i=info.get(e);r=i[-1][1] if i else None;f=i[-1][2] if i else ''
    if r=='AT' or (r in('Recon',) ): r+=' (watch)' if any('watch' in x[2] for x in i) else ' (other)'
    return r or {1:'?'}.get(1)
for e,(t,v) in last.items():
    c=(U.get(v[1]) or {}).get('Cost') or 0
    if t>=end-5 or e not in hit or not c:continue
    L[kind(e,v[1])]+=c;ht,h=hit[e];side='Alpha' if v[0] else 'Bravo'
    c2=[s for q,s in sh[h['ammo']] if ht-40<q<=ht and s['team']==side]
    if c2:k=kind(c2[-1]['e'],0);K[k]+=c;N[k]+=1
print('kind: killed / lost');[print(f'  {k:16} {K[k]:5} / {L[k]:5}   {N[k]} kills') for k in sorted(set(K)|set(L),key=lambda k:-K[k])]
