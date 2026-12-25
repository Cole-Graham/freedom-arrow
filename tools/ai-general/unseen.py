# What the general is told about the enemy at the zones he sends groups to, against what stood there (Virgil, 25 Dec 2026, NOTE64 point 4: why was match g114 lost?). From second 240 on:
#  1. known_enemy of a zone under "take" against the price of the enemy's ground units nearest to that zone (within 1,000), by how near our nearest ground unit is
#  2. every new "take" (jobs and overrides) of a zone on the enemy's side, from second 60 on: told under 100 points there, not looked at for 90 s or never, a PROBE THE GAPS reminder for it, and what stood there at that moment
#  3. the zones that read "unknown" with the switch "unknown_zones" (AiGeneral.Unknown), or would: not ours, told nothing, not looked at for 90 s, none of ours on the ground within 900. The same count with the switch on and off, for its set (NOTE65)
#  4. how often he sends less than half of what stands there
# known_enemy counts a zone's enemies by its own rule, so "told" can also be more than what stands there. usage: unseen.py RUN...
import bisect,collections,json,math,re,statistics as st,sys
import report
from view import W,load
BY=('under 300','300-600','600-900','over 900')
def states(r):
    g=re.search(r'match (game-[\w-]+)',open(W+f'runs/{r}/Latest.log',errors='replace').read())[1]
    return [d for d in map(json.loads,(l for l in open(W+'ai-general.jsonl') if g in l)) if d.get('level')=='general' and d['state']['t']>=60]
def zones(r): return {z[0]:z for z in next(json.loads(l)['zones'] for l in open(W+f'runs/{r}/ai-track.jsonl') if '"zones"' in l)}
def ground(us,side): return [x for x in us.get(side,[]) if x[4] and x[6]!='aboard' and x[3] not in('Air','Heli')]
def there(us,Z,P):
    c=collections.Counter()
    for x in ground(us,'Bravo'):
        d,z=min((math.dist((q[1],q[2]),(x[4],x[5])),k) for k,q in Z.items())
        if d<1000: c[z]+=P.get(x[2],0)
    return c
def number(z): return 0 if z['known_enemy']=='unknown' else z['known_enemy']
def read(r,P):
    """1: distance class -> [(told, there)]; 2: new takes [(told, not looked at, reminder, there, unknown)]; the zones under take, state by state: [(points sent, there, unknown)]"""
    Z=zones(r); snap=load(r); T=sorted(snap); near=collections.defaultdict(list); new=[]; under=[]
    for d in states(r):
        s=d['state']; us=snap[T[max(0,bisect.bisect_right(T,s['t'])-1)]]; en=there(us,Z,P); zs={z['zone']:z for z in s['zones']}; order={g['group']:str(g.get('order')) for g in s['groups']}; ours=ground(us,'Alpha'); points={g['group']:g['points'] for g in s['groups']}
        away={z:min((math.dist((o[4],o[5]),(Z[z][1],Z[z][2])) for o in ours),default=9e9) for z in zs}
        blank=lambda z:zs[z]['owner']!='ours' and number(zs[z])==0 and (l if (l:=zs[z].get('looked_seconds_ago',-1))>=0 else s['t'])>=90 and away[z]>=900
        if s['t']>=240:
            for z in {o[5:] for o in order.values() if o.startswith('take ')} & set(zs):
                m=away[z]; near[0 if m<300 else 1 if m<600 else 2 if m<900 else 3].append((number(zs[z]),en[z])); under.append((sum(points[g] for g,o in order.items() if o=='take '+z),en[z],blank(z)))
        probe={m[1] for x in d.get('reminders') or [] if (m:=re.match(r'PROBE THE GAPS: (\w+)',x))}; a=d['answer']
        for j in (a.get('jobs') or [])+([a['override']] if isinstance(a.get('override'),dict) else []):
            z=zs.get(j.get('zone'))
            if z and j.get('task')=='take' and z['place']=='enemy side' and order.get(j.get('group'))!=f"take {j['zone']}": new.append((number(z),not 0<=z.get('looked_seconds_ago',-1)<=90,j['zone'] in probe,en[j['zone']],blank(j['zone'])))
    return near,new,under
def line(v): t=sum(x[1] for x in v); return f"{len(v)} times, told {sum(x[0] for x in v)/t:.0%} of {t/len(v):.0f}" if t else f'{len(v)} times'
def takes(n):
    low=[x for x in n if x[0]<100]; blind=[x for x in low if x[1]]
    return f"{len(n)} new takes on the enemy's side, told under 100: {len(low)}, of them not looked at for 90 s: {len(blind)}"+(f" (there stood {st.mean(x[3] for x in blind):.0f} on average, 300 or more in {sum(x[3]>=300 for x in blind)})" if blind else '')+f"; with the probe reminder {sum(x[2] for x in n)}"
def sent(n,u):
    dark=[x for x in n if x[4]]; far=[x for x in u if x[2]]
    return f"new takes on the enemy's side to \"unknown\" zones {len(dark)}, to others {len(n)-len(dark)}; zones under take, state by state {len(u)}: \"unknown\" {len(far)/max(1,len(u)):.0%}, twice his points or more there {sum(b>=2*a and b>0 for a,b,_ in u)/max(1,len(u)):.0%}"
def main(r):
    near,new,under=read(r,report.prices()); a=sum(map(len,near.values())); print(f"zones he attacks: one of ours on the ground within 900 in {1-len(near[3])/max(1,a):.0%} of {a}; {sent(new,under)}")
if __name__=='__main__':
    P=report.prices(); A=collections.defaultdict(list); N=[]; U=[]
    for r in sys.argv[1:]:
        near,new,under=read(r,P); N+=new; U+=under
        for k,v in near.items(): A[k]+=v
        print(r,'|',' | '.join(f'{BY[k]}: {line(near[k])}' for k in range(4) if near[k])); print('    ',takes(new)); print('    ',sent(new,under))
    if len(sys.argv)>2: print('all','|',' | '.join(f'{BY[k]}: {line(A[k])}' for k in range(4) if A[k])); print('    ',takes(N)); print('    ',sent(N,U))
