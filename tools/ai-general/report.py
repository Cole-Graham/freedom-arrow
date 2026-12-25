# one match for Virgil's NOTE42 (25 Dec 2026): minute by minute the zone points each side holds and the money each side gets and spends; destroyed and lost by kind; every zone the general's side lost, with what stood there. usage: report.py RUN...
# money: the FA_ECONOMY_AUDIT lines of the log (bots only). Losses: the unit whose last hit took its last health (shots.jsonl), at its card price from the game's tables (default loadout), so the sum differs a little from the game's own (we_lost, we_destroyed)
import json,os,re,sys,math,collections,statistics
import teams,missiles
from view import W,load
K={'Armor':'tanks','Ifv':'IFVs','Inf':'squads','AT':'anti-tank','Recon':'recon','AA':'AA','Arty':'artillery','Transport':'transports','Supply':'supply','Heli':'helicopters','Air':'planes'}
def prices():
    r=lambda n:json.load(open(teams.D+n+'.json')); mod={m['Id']:m['UnitId'] for m in r('ModificationsJson')}; add=collections.Counter()
    for o in r('OptionsJson'):
        if o.get('IsDefault') and o['ModificationId'] in mod: add[mod[o['ModificationId']]]+=o.get('Cost') or 0
    return {u['Id']:(u.get('OriginalCost') or u['Cost'])+add[u['Id']] for u in r('Units')}
def left_open(joined,run,snap,Z,me):
    """NOTE68: a group sent back to A takes its squads out of their houses (CommanderForces.cs). For each (second, bot, letter): the zones of ours it had squads in (within 300) when it was last there, in the 60 s before, and those of them that were lost in the 120 s after"""
    had={}; out=[]
    for l in open(W+f'runs/{run}/ai-track.jsonl'):
        try: r=json.loads(l)
        except ValueError: continue
        if r.get('side')==me:
            for x in r.get('groups') or []: had.setdefault((r['bot'],x[0]),[]).append((r['t'],set(x[6])))
    for t,bot,part in joined:
        q=[x for x in had.get((bot,part),[]) if t-60<=x[0]<=t and x[1]]
        if not q: out.append((t,f'{bot}{part}',None,[])); continue
        t0,units=q[-1]; squads=[x for x in snap[min(snap,key=lambda k:abs(k-t0))].get(me,[]) if x[0] in units and x[3] in ('Inf','AT') and x[4] and x[6]!='aboard']; own=min(Z,key=lambda x:abs(x[0]-t0))[1]
        held=[z[0] for z in own if z[4]==me and any(math.dist(x[4:6],z[1:3])<300 for x in squads)]; out.append((t,f'{bot}{part}',held,[z for z in held if any(t0<=t1<=t+120 and y[0]==z and y[4]!=me for t1,z1 in Z for y in z1)]))
    return out
def main(run,me='Alpha'):
    L=open(W+f'runs/{run}/Latest.log',errors='replace').read(); foe='Bravo' if me=='Alpha' else 'Alpha'; P=prices(); print(f'== {run}')
    for k in ('FA_BUILD ','FA_TEST_INCOME '):
        m=re.search(k+r'[^\r\n]*',L); print(m[0] if m else k+'NOT IN THE LOG')
    money=collections.defaultdict(lambda:collections.Counter())
    # the map has five slots a side, a test match three playing bots: the empty slots get income as well and never buy
    A=re.findall(r'FA_ECONOMY_AUDIT minute (\d+): (?:bot|player) .*?\(uid (\d+), (\w+)\):.*?flat \+(-?\d+), K/D \+(-?\d+)\); plane-sale payouts \+(-?\d+).*?commander spent (-?\d+)',L); plays={x[1] for x in A if int(x[6])>0}
    for mi,uid,side,flat,kd,pl,sp in A:
        if uid in plays: c=money[int(mi)]; c[side,'n']+=1; c[side,'flat']+=int(flat); c[side,'in']+=int(flat)+int(kd)+int(pl); c[side,'out']+=int(sp)
    Z=[]; snap=load(run)
    for l in open(W+f'runs/{run}/ai-track.jsonl'):
        try: r=json.loads(l)
        except ValueError: continue
        if 'zones' in r: Z.append((r['t'],r['zones']))
    full=[m for m in money if money[m][me,'n']]; print('flat income a bot, minute by minute (us / them):',' '.join(f"{money[m][me,'flat']/max(1,money[m][me,'n']):.0f}/{money[m][foe,'flat']/max(1,money[m][foe,'n']):.0f}" for m in full))
    print('min | zone points us:them (mean) | received us:them (with plane refunds and K/D) | spent us:them; what a side buys in the deployment is before minute 1'); tot=collections.Counter()
    for m in range(1,int(Z[-1][0]//60)+2):
        z=[(sum(q[3] for q in zs if q[4]==me),sum(q[3] for q in zs if q[4]==foe)) for t,zs in Z if (m-1)*60<=t<m*60]; c=money.get(m,collections.Counter())
        for k in ('in','out'): tot[me,k]+=c[me,k]; tot[foe,k]+=c[foe,k]
        if z: print(f"{m:3} | {sum(a for a,_ in z)/len(z):4.0f}:{sum(b for _,b in z)/len(z):<4.0f} | {c[me,'in']}:{c[foe,'in']} | {c[me,'out']}:{c[foe,'out']}")
    a,b=(sum(sum(q[3] for q in zs if q[4]==s) for _,zs in Z) for s in (me,foe)); e=[sum(q[3] for q in Z[-1][1] if q[4]==s) for s in (me,foe)]
    T=collections.Counter()
    for mi,uid,side,flat,kd,pl,sp in A:
        if uid in plays: T[side,'flat']+=int(flat); T[side,'kd']+=int(kd); T[side,'planes']+=int(pl)
    new=[T[s,'flat']+T[s,'kd'] for s in (me,foe)]
    print(f'zone share {100*a/max(1,a+b):.0f} %, end {e[0]}:{e[1]}, spent {tot[me,"out"]}:{tot[foe,"out"]}'); print(f'new income {new[0]}:{new[1]} = {new[1]/max(1,new[0]):.2f} x (K/D bonus in it {T[me,"kd"]}:{T[foe,"kd"]}); money back for sold planes {T[me,"planes"]}:{T[foe,"planes"]}')
    # "Kills and zones" (Osama 25 Dec 2026 11:58, on what "beat" means): both, by the game's own count of destroyed and lost points in the general's last state, less the missiles in it (missiles.py)
    g=re.search(r'match (game-[\w-]+)',L); D=[]
    if g:
        for l in open(W+'ai-general.jsonl'):
            if g[1] in l and (d:=json.loads(l)).get('match')==g[1]: D.append(d)
    S=[d['state'] for d in D if (d.get('state') or {}).get('we_lost') is not None]; V=[]
    for l in open(W+f'runs/{run}/events.jsonl',errors='replace') if os.path.exists(W+f'runs/{run}/events.jsonl') else ():
        if '"conquest_tick"' in l:
            try: V.append(json.loads(l)['data']['award'])
            except (ValueError,KeyError): pass
    # minute 14 lies beside the 14-minute matches g109 and g110 (NOTE44); the general's state and the score tick nearest to it, each with its own second
    def at(T,what):
        zs=[q for t,q in Z if t<=T]; a,b=(sum(sum(q[3] for q in x if q[4]==s) for x in zs) for s in (me,foe)); e=[sum(q[3] for q in zs[-1] if q[4]==s) for s in (me,foe)]; n=[sum(1 for q in zs[-1] if q[4]==s) for s in (me,foe)]
        st=min(S,key=lambda x:abs(x['t']-T),default=None); v=[x for x in V if x['Scheduled']<=T+5]; r=f"{what}: zone share {100*a/max(1,a+b):.0f} %, zones held {n[0]}:{n[1]} ({e[0]}:{e[1]} points)"
        if st:
            m=missiles.at(run,st['t']) if not st.get('memory') else collections.Counter(); d,l=st['we_destroyed']-100*m[foe],st['we_lost']-100*m[me]; st=dict(st,real=(d,l))
            r+=f", destroyed {d} : lost {l} ({d/max(1,l):.2f}, at {st['t']} s{'; missiles shot down left out by the game code' if st.get('memory') else str()}"
            if not st.get('memory'): r+=f"; the game's count {st['we_destroyed']} : {st['we_lost']} takes each missile shot down for 100 points, {m[foe]} of theirs, {m[me]} of ours"
            r+=')'
        if v: r+=f", game score {v[-1]['Total'+me]}:{v[-1]['Total'+foe]} (at {v[-1]['Scheduled']} s)"
        print(r); return st,a>b,e[0]>e[1]
    if Z[-1][0]>=900: at(840,'at minute 14')
    # "Kills and zones" (Osama 25 Dec 2026 11:58, on what "beat" means): both, by the game's own count of destroyed and lost points in the general's last state, less the missiles in it (missiles.py)
    st,share,held=at(Z[-1][0],f'at the end ({Z[-1][0]} s)')
    if st: kills=st['real'][0]>st['real'][1]; print(f"{'WON' if share and held and kills else 'NOT WON'}: zones {'yes' if share and held else 'no'}, kills {'yes' if kills else 'no'}")
    # the picture of the enemy (Virgil's NOTE45 and NOTE49): what he was shown, what was ever spotted and is not known dead, what was there; how often somebody was "coming", and if the zone was lost within 60 s of it
    seen=[tuple(map(float,x)) for x in re.findall(r'FA_GENERAL picture t=(\d+) new=(\d) shown=(\d+) ever=(\d+) alive=(\d+) estimate=(\d+)',L)]; B=[p for p in seen if p[0]>=300 and p[4]>0]
    if B:
        med=lambda f:statistics.median(f(p) for p in B); print(f"picture ({'new' if B[-1][1] else 'old'}), {len(B)} questions from 300 s on, median: shown {med(lambda p:p[2]/p[4]):.0%} of the enemy alive, ever spotted and alive {med(lambda p:p[3]/p[4]):.0%}, estimate {med(lambda p:p[5]/p[4]):.0%} of it")
        k=collections.defaultdict(lambda:[0]*6); n=0
        for t,row in re.findall(r'FA_GENERAL picture t=(\d+) [^|]*\| ([^\r\n]*)',L):
            if int(t)<300: continue
            n+=1
            for c,*v in re.findall(r'([A-Za-z][A-Za-z -]*?) (\d+):(\d+)/(\d+):(\d+)/(\d+):(\d+)',row):
                for i,x in enumerate(v): k[c][i]+=int(x)
        print('  by class, mean number shown / ever spotted / alive:',', '.join(f'{c} {v[0]/n:.1f}/{v[2]/n:.1f}/{v[4]/n:.1f}' for c,v in sorted(k.items(),key=lambda q:-q[1][5])))
        # fog: of those alive, how many had never been spotted by then (NOTE59); the picture cannot tell him about these
        dark=sorted(((v[4]-v[2],v[4],v[5]-v[3],c) for c,v in k.items() if v[4]>0),key=lambda q:-q[2]); print(f"  never spotted, of those alive, mean from 300 s on ({sum(q[2] for q in dark)/max(1,sum(v[5] for v in k.values())):.0%} of the points):",', '.join(f'{c} {d/n:.1f} of {al/n:.1f} ({d/al:.0%})' for d,al,_,c in dark if d/n>=.05))
        gone=[(t1,q[0]) for (t0,z0),(t1,z1) in zip(Z,Z[1:]) for q in z1 if q[4]!=me and dict((x[0],x[4]) for x in z0).get(q[0])==me]; C=[(s['t'],z['zone']) for s in S for z in s['zones'] if z.get('coming')]
        q=[s for s in S if s['t']>=300 and s.get('enemy_total_estimate')]; live={int(p[0]):p[4] for p in seen}; near=lambda t:min(live,key=lambda k:abs(k-t)); err=[abs(s['enemy_total_estimate']-live[near(s['t'])])/live[near(s['t'])] for s in q if live[near(s['t'])]>0]
        takes=lambda s:len({g['order'][5:] for g in s['groups'] if str(g.get('order')).startswith('take ')}); out=[s for s in q if s['enemy_total_estimate']>=2*s['our_points']]; rest=[s for s in q if s not in out]
        print(f"  his estimate is off by {statistics.median(err):.0%} in the median; zones under 'take' at once: {statistics.mean(map(takes,out)) if out else 0:.1f} in the {len(out)} states with an enemy of 2 x his points or more, {statistics.mean(map(takes,rest)) if rest else 0:.1f} in the other {len(rest)}")
        # planes and helicopters, question by question: how many he was told against how many were there (NOTE53: in g113 98 % of what he was told and was not there were fighters)
        T3=[(int(t),{c:(int(n),int(pt),int(an),int(ap)) for c,n,pt,_,_,an,ap in re.findall(r'([A-Za-z][A-Za-z -]*?) (\d+):(\d+)/(\d+):(\d+)/(\d+):(\d+)',row)}) for t,row in re.findall(r'FA_GENERAL picture t=(\d+) [^|]*\| ([^\r\n]*)',L)]
        for c in ('fighter','strike plane'):
            q=[(t,d.get(c,(0,0,0,0))) for t,d in T3]; print(f"  {c}: told {statistics.mean(v[0] for _,v in q):.1f} against {statistics.mean(v[2] for _,v in q):.1f} there on average, more than were there in {sum(v[0]>v[2] for _,v in q)} of {len(q)} questions, at most {max((v[0]-v[2],t) for t,v in q)[0]} too many; second told/there: {' '.join(f'{t}:{v[0]}/{v[2]}' for t,v in q[::max(1,len(q)//12)])}")
        over=collections.Counter()
        for t,d in T3:
            for c,v in d.items(): over[c]+=max(0,v[1]-v[3])
        if sum(over.values()): print('  told but not there, share of the points over all questions:',', '.join(f'{c} {v/sum(over.values()):.0%}' for c,v in over.most_common(4) if v),f'({sum(over.values())} in all)')
        lines=[z['coming'] for s in S for z in s['zones'] if z.get('coming')]; print(f"  coming lines: {len(lines)}, with 'from' {sum(' from ' in x for x in lines)}, without {sum(' from ' not in x for x in lines)}")
        # was the zone attacked within 90 s of "coming"? A zone that is not the enemy's and had no enemy in it: then one is in it, or it is lost. Beside it the same for zones without the word
        def hit(i,z): return any(y['zone']==z and (y['enemy_inside'] or y['owner']=='enemy') for s in S[i+1:] if s['t']<=S[i]['t']+90 for y in s['zones'])
        W2=[(bool(z.get('coming')),hit(i,z['zone'])) for i,s in enumerate(S) if s['t']>=60 for z in s['zones'] if z['owner']!='enemy' and not z['enemy_inside']]; y=[h for c,h in W2 if c]; n0=[h for c,h in W2 if not c]
        if y: print(f"  zones not the enemy's and with nobody in them: with 'coming' {sum(y)} of {len(y)} were attacked within 90 s ({sum(y)/len(y):.0%}), without it {sum(n0)} of {len(n0)} ({sum(n0)/max(1,len(n0)):.0%})")
        said=sum(bool(re.search(r'coming|approach|on (?:its|the|their) way|toward|moving',json.dumps([(d.get('answer') or {}).get(x) for x in ('plan','jobs','override')]),re.I)) for d in D if d.get('level')=='general')
        print(f"  coming: in {len({t for t,_ in C})} of {len(S)} states; {sum(any(0<=t1-t<=60 and z==y for t,y in C) for t1,z in gone)} of {len(gone)} zones lost had it in the 60 s before; {said} answers speak of an approach")
    # the size of a question as it is sent (no spaces), and of the parts the picture added; 5,498 and 5,471 characters with the old picture (g111, g112)
    G=[d for d in D if d.get('level')=='general']; c=lambda o:len(json.dumps(o,separators=(',',':'),ensure_ascii=False)); Q=[d['state'] for d in G if d['state'].get('t',0)>=300]; size=statistics.median(map(c,Q)); part=lambda f:statistics.median(map(f,Q))
    print(f"a state is {size:.0f} characters in the median from 300 s on, {size/5485-1:+.0%} against the old picture; remembered {part(lambda s:sum(c(z['remembered'])+13 for z in s['zones'] if z.get('remembered'))):.0f} (its classes {part(lambda s:sum(c(z['remembered']['units'])+9 for z in s['zones'] if z.get('remembered'))):.0f}), enemy_army {part(lambda s:c(s['enemy_army'])+14 if s.get('enemy_army') else 0):.0f}, coming {part(lambda s:sum(c(z['coming'])+10 for z in s['zones'] if z.get('coming'))):.0f}, can_move {part(lambda s:sum(c(g['can_move'])+12 for g in s['groups'] if g.get('can_move') is not None)):.0f}")
    print(f"general: {len(G)} questions, tokens in {sum(d.get('in') or 0 for d in G)} (cached {sum(d.get('cached') or 0 for d in G)}), out {sum(d.get('out') or 0 for d in G)}")
    # the audit's minute starts with the match object, the track's with the battle: up to a minute apart
    unit={}; dead={}
    for t in sorted(snap):
        for s,us in snap[t].items():
            for x in us: unit[x[1]]=(s,x[2] or unit.get(x[1],(0,0,0))[1],x[3])
    for l in open(W+f'runs/{run}/shots.jsonl'):
        try: r=json.loads(l)
        except ValueError: continue
        d=r['data']
        if r['kind']=='hit' and d.get('targetHpBefore') is not None and d['targetHpBefore']-d['damage']<=0.001: dead[d['target']['e']]=(d['target']['team'],d['target']['id'],d['target']['name'])
    C=collections.defaultdict(lambda:[0,0])
    for e,(team,i,n) in dead.items(): q=C[team,K.get(unit.get(e,(0,0,'other'))[2],'other')]; q[0]+=1; q[1]+=P.get(i,0)
    for s,w in ((foe,'destroyed'),(me,'lost')): l=sorted(((v[1],v[0],k[1]) for k,v in C.items() if k[0]==s),reverse=True); print(f'{w} (last hit): {sum(q[1] for q in l)} units, {sum(q[0] for q in l)} points: '+', '.join(f'{k} {n} ({v})' for v,n,k in l))
    n=0; ground=lambda x:x[6]!='aboard' and x[3] not in ('Heli','Air','Plane') and x[4]
    for (t0,z0),(t1,z1) in zip(Z,Z[1:]):
        o={q[0]:q[4] for q in z0}
        for q in z1:
            if o.get(q[0])==me and q[4]!=me:
                n+=1; at=lambda t,s:collections.Counter(K.get(x[3],x[3]) for x in snap[min(snap,key=lambda k:abs(k-t))].get(s,[]) if ground(x) and math.dist(x[4:6],q[1:3])<450); val=lambda c:', '.join(f'{v} {k}' for k,v in c.most_common()) or 'nothing'
                print(f"lost {q[0]} ({q[3]}) at {t1} s to {q[4] or 'nobody'}: they had {val(at(t1,foe))}; we had {val(at(t1,me))}, 60 s before {val(at(t1-60,me))}")
    print('zones lost:',n)
    import unseen; unseen.main(run)
    import use; use.main(run)   # here: use.py needs classes.py, and that needs prices() of this file
    # the opening (NOTE62): the middle zones at 3 and 5 min, and who took each of ours first: the units within 300 of it then, with their group
    mid={z['zone'] for x in S for z in x['zones'] if z['place']=='middle'}
    if mid and Z[-1][0]>=300:
        def held_at(T): q=min(Z,key=lambda x:abs(x[0]-T))[1]; return [f"{sum(x[3] for x in q if x[0] in mid and x[4]==s)} points ({', '.join(sorted(x[0] for x in q if x[0] in mid and x[4]==s)) or 'none'})" for s in (me,foe)]
        part={}   # second -> unit -> group
        for l in open(W+f'runs/{run}/ai-track.jsonl'):
            try: r=json.loads(l)
            except ValueError: continue
            for x in (r.get('groups') or []) if r.get('side')==me and r['t']<=600 else []: part.setdefault(r['t'],{}).update({u:f"{r['bot']}{x[0]}" for u in x[6]})
        first={}
        for (t0,z0),(t1,z1) in zip(Z,Z[1:]):
            for q in z1:
                if t1<=600 and q[0] in mid and q[4]==me and q[0] not in first:
                    near=[x for x in snap[min(snap,key=lambda k:abs(k-t1))].get(me,[]) if x[4] and x[3] not in ('Air','Heli') and math.dist(x[4:6],q[1:3])<300]; g=part.get(min(part,key=lambda k:abs(k-t1)),{}) if part else {}; first[q[0]]=(t1,', '.join(f"{K.get(x[3],x[3])[:-1] if K.get(x[3],'').endswith('s') else K.get(x[3],x[3])} {g.get(x[0],'of no group')}" for x in near[:4]) or 'nobody within 300')
        for T in (180,300): u,f=held_at(T); print(f"middle zones at {T} s: ours {u}, theirs {f}")
        print('  first taken by us:','; '.join(f'{z} at {t} s ({w})' for z,(t,w) in sorted(first.items(),key=lambda x:x[1][0])) or 'none',f"; never in 10 min: {', '.join(sorted(mid-set(first))) or 'none'}")
    # how each side attacks (Virgil's NOTE56 and NOTE57, for the rule against small groups): every wave that went in, with what it was worth then, and every wave that fell back. The log says it once for each; the unit track gives the same numbers
    w=collections.defaultdict(list); back=collections.Counter(); main_waves=[]; lines=re.findall(r'FA_COMMANDER bot (\d+) group(?: \d+([A-D]))? t=\d+: zone [^\n]*?\): ([^\n;]*)',L)
    for b,part,x in lines:
        side='Alpha' if int(b)<7 else 'Bravo'; q=re.match(r'wave of (\d+) worth (\d+) goes in',x)
        if q: w[side].append((int(q[1]),int(q[2])))
        if q and side==me and part in ('','A'): main_waves.append(int(q[2]))
        elif x.startswith('falls back'): back[side]+=1
    for s,name in ((me,'the general'),(foe,'the normal AI')):
        l=w[s]
        if l: print(f"waves of {name}: {len(l)}, median {statistics.median(x[1] for x in l):.0f} points and {statistics.median(x[0] for x in l):.0f} units, {sum(x[0]<3 for x in l)} of 1 or 2 units, {sum(x[1]<300 for x in l)} under 300 points, {sum(x[1]>=500 for x in l)} of 500 and more; fell back {back[s]} times ({back[s]/len(l):.0%})")
    # for the set of the rule against small groups (NOTE67)
    events=[e for d in D if d.get('level')=='general' for e in d['state']['events']]; rule=any(d['state'].get('one_group') for d in D if d.get('level')=='general')
    print(f"  waves of his groups A: {len(main_waves)}, {sum(x<300 for x in main_waves)} under 300 points; the rule of one group first is {'on' if rule else 'off'}: a second group refused {sum('no second group' in e for e in events)} times (told once in 45 s), sent back to A under 300 points {sum(bool(re.search(r'joined [0-9]+A: under 300',e)) for e in events)} times")
    J=left_open([(d['state']['t'],int(m[1]),m[2]) for d in D if d.get('level')=='general' for e in d['state']['events'] if (m:=re.match(r'(\d+)([B-D]) joined \d+A: under 300',e))],run,snap,Z,me)
    if J: print(f"  sent back to A: {len(J)}, {sum(bool(h) for _,_,h,_ in J)} of them with squads in a zone of ours ({sum(len(h or []) for _,_,h,_ in J)} zones), lost within 120 s: {sum(len(x) for *_,x in J)}"+''.join(f'; {g} at {t} s left {", ".join(x)}' for t,g,_,x in J if x)+(f"; {sum(h is None for _,_,h,_ in J)} not in the track" if any(h is None for _,_,h,_ in J) else ''))
    if len(lines)>=400: print('  the log stops after 400 lines of groups: the last waves are missing')
    # his groups: what each has and what of it can move (can_move since 319ac669), from 300 s on
    q=[g for d in D if d.get('level')=='general' and d['state'].get('t',0)>=300 for g in d['state']['groups'] if g['points']>0]
    if q:
        print(f"his groups from 300 s on: {len(q)/max(1,sum(d.get('level')=='general' and d['state'].get('t',0)>=300 for d in D)):.1f} at a time, median {statistics.median(g['points'] for g in q):.0f} points, {sum(g['points']<500 for g in q)/len(q):.0%} under 500")
        m=[g for g in q if g.get('can_move') is not None]; gather=[g for g in m if str(g.get('state')).startswith('gathers')]
        if m: print(f"  can move: {sum(g['can_move'] for g in m)/sum(g['points'] for g in m):.0%} of the points of all groups, {sum(g['can_move'] for g in gather)/max(1,sum(g['points'] for g in gather)):.0%} of those that gather; median {statistics.median(g['can_move'] for g in m):.0f} points a group; nothing at all in {sum(g['can_move']==0 for g in m)} of {len(m)}")
if __name__=='__main__':
    for r in sys.argv[1:]: main(r)
