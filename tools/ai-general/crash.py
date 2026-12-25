# NOTE64 point 5: planes that died without a hit and with fuel left. From g113 on the game says it itself (FA_PLANE_DEATH: last damage 0, height, fuel); before that: a PILOT_RESCUE line that is not fuel_out, given to the plane of the track that is
# nearest in time and place (the last track line of a dying plane reads 0,0 and is left out), and no hit on that plane in shots.jsonl. The height is not known then, so it is "no hit, fuel left", not "hit the ground". usage: crash.py RUN...
import json,re,sys,collections,math
import missiles; from view import W,px
OUT=[]
for r in sys.argv[1:]:
    L=open(W+f'runs/{r}/Latest.log',errors='replace').read(); b=re.search(r'\[(\d\d:\d\d:\d\d\.\d+)\][^\n]*FA_COMMANDER buy t=0 ',L); sec=missiles.sec
    if not b: print(r,'no start'); continue
    t0=sec(b[1]); P={}
    for l in open(W+f'runs/{r}/ai-track.jsonl'):
        try:d=json.loads(l)
        except ValueError: continue
        for x in d.get('units') or []:
            if x[3]=='Air' and x[4]: P.setdefault((d['side'],x[0]),dict(e=x[1],id=x[2],first=d['t'],way=[]))['way'].append((d['t'],x[4],x[5],x[6]))
    hits=collections.defaultdict(list); shots=collections.defaultdict(list);
    for l in open(W+f'runs/{r}/shots.jsonl'):
        try:q=json.loads(l)
        except ValueError: continue
        if q['kind']=='hit' and q['data']['target']['unitType']==16: hits[q['data']['target']['e']].append(q['data']['damage'])
        if q['kind']=='shot' and q['data']['shooter'].get('unitType')==16: shots[q['data']['shooter']['e']].append((q['t'],q['data']['ammo']))
    said={int(u):(int(x),int(z),int(h),f) for u,x,z,h,f in re.findall(r'FA_PLANE_DEATH [^\n]*? uid (\d+) of \w+: last damage 0\.0 by nothing [^\n]*?at \((-?\d+),(-?\d+)\) height (-?\d+), fuel ([^\n]*?), last order',L)}
    new='FA_PLANE_DEATH' in L
    F=[(sec(h)-t0,k,n,tm,float(x),float(z)) for h,k,n,tm,x,z in re.findall(r'\[(\d\d:\d\d:\d\d\.\d+)\][^\n]*PILOT_RESCUE (\w+_(?:no_)?pilot) (.+?) team (\w+) at \((-?\d+),(-?\d+)\)',L)]
    used=set(); n=collections.Counter()
    for t,k,name,tm,x,z in F:
        c=sorted((abs(t-p['way'][-1][0])*150+((x-p['way'][-1][1])**2+(z-p['way'][-1][2])**2)**.5,u) for (s,u),p in P.items() if s==tm and abs(t-p['way'][-1][0])<12 and (s,u) not in used and math.dist((x,z),p['way'][-1][1:3])<2500)
        if not c: n[tm,'not found']+=1; continue
        u=c[0][1]; used.add((tm,u)); p=P[tm,u]; hit=hits[p['e']]
        kind='fuel' if k.startswith('fuel') else 'hit' if hit else 'NO HIT'; n[tm,kind]+=1
        if kind!='NO HIT' and (u not in said or kind=='fuel'): continue
        if new and u not in said: n[tm,'NO HIT']-=1; n[tm,'hit']+=1; continue   # the game's own line names a hit
        ls=[(sec(a)-t0,w) for a,w in re.findall(r'\[(\d\d:\d\d:\d\d\.\d+)\][^\n]*?FA_\w+ (?:bot \d+ t=-?\d+: )?((?:SEAD )?(?:plane|fighter) %d\b[^\n]{0,90})'%u,L) if sec(a)-t0<=t+1]
        w=[q for q in p['way']]; v=w[-1]; g=px(max(0,x),max(0,z))[0] if 0<=x<12000 and 0<=z<6000 else None
        heli=any('helicopter' in q[1] for q in ls)
        OUT.append((r,tm,p['first'],heli,u in said and (said[u][2]<200)))
        print(f"{r} {tm} {name} uid {u} bought at {p['first']:.0f}, died {t:.0f} ({k.split('_')[0]} half) | "+(f"height {said[u][2]}, ground there {g if g is None else round(g)}, fuel {said[u][3]}" if u in said else 'height not logged')+f" | state {w[-1][3] or '-'} | shots {len(shots[p['e']])} | "+' ; '.join(f'{a:.0f} {q}' for a,q in ls[-3:]))
    print('   ',r,dict(n))
c=collections.Counter((tm,'after a helicopter' if h else 'other') for _,tm,_,h,_ in OUT); print(dict(c))
