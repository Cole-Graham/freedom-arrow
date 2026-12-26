# Does the general use what the picture tells him? (Osama 25 Dec 2026: "18% seems fine if it's quality information"; Virgil's NOTE60: every part of the state has to earn its place.) From his answers, for each part. A purchase or a move that would
# have come anyway proves nothing, so each rate stands beside the same rate without the reason. usage: use.py RUN...; report.py calls it
import json,re,sys,collections,functools
import classes,teams
from view import W
classes.RECON=0
AIR={'attack helicopter','transport helicopter','recon helicopter','strike plane','fighter'}; TANK={'medium tank','heavy tank','super heavy tank'}; FOOT={'line infantry','engineer squad','weapon team','elite infantry','AT infantry','recon infantry','AA infantry'}
# what answers it, by the class of the unit he asks for
ANSWER={'air':{'AA infantry','AA gun','short-range SAM','long-range SAM'},'tanks':{'AT infantry','AT vehicle','heavy tank','super heavy tank','attack helicopter'}}
@functools.lru_cache(None)
def kinds():
    d={}
    for u in classes.facts()[0].values():
        for n in (u.get('Name'),u.get('HUDName')):
            if n and (n.strip() not in d or u['CountryId']==2): d[n.strip()]=classes.cls(u['Id'])
    return d
def kind(name):
    n=(name or '').strip(); k=kinds(); return k.get(n) or next((v for q,v in k.items() if q.startswith(n) or n.startswith(q)),'?')
WORD=r'(?:(?:super heavy|heavy|medium|light) )?(?:tanks?|armou?r|IFVs?)|(?:AT|AA|line|elite|recon) infantry|infantry|squads|anti-tank teams?|ATGMs?|helicopters?|helos?|planes?|fighters?|bombers?|aircraft|artillery|guns|SAMs?|AA'
GAP=r"(?:(?!\b(?:with|and|refill\w*|fund\w*|buy\w*|add\w*|send|using|under|by|from|our)\b)[\w %-]){0,24}"   # "against 1050 known with tanks" are ours
THEIRS=re.compile(rf"(?:\b(?:against|by|from|enemy|enemies|his|facing|versus|vs)\b{GAP}\b(?:{WORD})\b)|(?:\b(?:{WORD}) (?:mass\b|known|seen|spotted))",re.I)
COMING=re.compile(r'\b(?:known|mass|enemy|enemies|wave|points?|force|column)\b[\w ]{0,12}\b(?:coming|approaching|inbound|incoming|closing|moving)\b|\b(?:counter-?attack|column)\b',re.I)   # the enemy's: "converging", "incoming 5B" are his own groups
MEMORY=re.compile(r'\b(?:remember\w*|last seen|seen (?:earlier|before)|was seen|\d+ ?s(?:ec\w*)? ago)\b',re.I); MOVES=re.compile(r"\b(?:can(?:not|'t)? move|can_move|movable|immobile|garrison\w*|pinned in buildings)\b",re.I)
def told(run):
    g=re.search(r'match (game-[\w-]+)',open(W+f'runs/{run}/Latest.log',errors='replace').read())
    D=[d for d in map(json.loads,(l for l in open(W+'ai-general.jsonl') if g and g[1] in l)) if d.get('level')=='general' and isinstance(d.get('answer'),dict) and d['state'].get('t',-1)>=60]
    for z in (z for d in D for z in d['state']['zones'] if z['known_enemy']=='unknown'): z['known_enemy']=0   # the switch "unknown_zones"
    return D
def text(a): return ' | '.join(x for x in [a.get('plan'),(a.get('override') or {}).get('because')] if isinstance(x,str))
def numbers(s): return {int(x) for x in re.findall(r'\b\d{2,5}\b',s.replace(',',''))}
def main(run):
    D=told(run); n=len(D)
    if not n: print(f'use of the picture: no answers for {run}'); return
    new=any(d['state'].get('memory') for d in D); T=[text(d['answer']) for d in D]; hit=lambda r:[t for t in T if r.search(t)]
    a=hit(THEIRS); print(f"use of the picture ({'new' if new else 'old picture'}), {n} answers from 60 s on. In the plan or a \"because\": a class of enemy {len(a)} ({len(a)/n:.0%}), an approach {len(hit(COMING))}, something seen before {len(hit(MEMORY))}, what can move {len(hit(MOVES))}"+(f'; e.g. "{a[len(a)//2][:110]}"' if a else ''))
    # numbers he quotes: which part of the state has them. Only here: no other number of that state is the same
    q=collections.Counter()
    for d,t in zip(D,T):
        s=d['state']; Z=s['zones']; known={z['known_enemy'] for z in Z}; mem={z['known_enemy'] for z in Z if z.get('remembered') and not z.get('enemy_units')}; part={'remembered':{z['remembered']['points'] for z in Z if z.get('remembered')},'coming':{int(re.match(r'\d+',z['coming'])[0]) for z in Z if z.get('coming')},'can_move':{g['can_move'] for g in s['groups'] if g.get('can_move') is not None}}
        other=known|{g['points'] for g in s['groups']}|{g[k] for g in s['groups'] for k in('enemy_near','friends_near','in_wave') if g.get(k)}|{z['our_points_going'] for z in Z}|{s.get('even_share')}
        for x in numbers(t):
            q['all']+=1
            if x in known and x>=30: q['known_enemy of a zone']+=1; q['known_enemy that is memory only']+=x in mem
            for k,v in part.items(): q['only in '+k]+=x in v-other
    print('  numbers in them:',', '.join(f'{k} {v}' for k,v in q.items()))
    if not new: return buys(D,None)
    # a zone where all he knows is what he remembers: does he go in less than where he sees the same strength, or nothing?
    c=collections.defaultdict(lambda:[0,0])
    for d in D:
        s=d['state']; Z={z['zone']:z for z in s['zones']}; asked={x['group'] for x in s.get('decide') or []}
        for j in (d['answer'].get('jobs') or [])+[d['answer'].get('override') or {}]:
            z=Z.get(j.get('zone'))
            if not z or z['owner']=='ours' or j.get('task') not in('take','hold','fall_back'): continue
            k='remembered only, 200+' if z.get('remembered') and not z.get('enemy_units') and z['known_enemy']>=200 else 'seen now, 200+' if z.get('enemy_units') and z['known_enemy']>=200 else 'under 200'; c[k][0]+=j['task']=='take'; c[k][1]+=1
    print("  jobs at zones that are not ours, \"take\" of all:",', '.join(f'{k} {a} of {b}' for k,(a,b) in sorted(c.items())))
    buys(D,True)
def buys(D,army):
    """what he asks for new in an answer (not in his list before), and if it answers what has just come up in enemy_army"""
    ask=[]; was=collections.Counter()
    for d in D:
        now=collections.Counter(b.get('unit') for b in d['answer'].get('buy') or [] if isinstance(b,dict)); ask.append([kind(u) for u in (now-was).elements()]); was=now
    allk=collections.Counter(kind(b.get('unit')) for d in D for b in d['answer'].get('buy') or [] if isinstance(b,dict)); fresh=collections.Counter(k for a in ask for k in a); t=[d['state']['t'] for d in D]
    print(f"  what he asks for: {sum(allk.values())} lines, {sum(fresh.values())} of them new:",', '.join(f'{k} {v}' for k,v in fresh.most_common(8)),f"; AA {sum(v for k,v in allk.items() if k in ANSWER['air'])} lines")
    if not army: return
    for name,group in (('air',AIR),('tanks',TANK)):
        # it comes up: a class of this kind that was not in his list a minute ago, or more of it than ever
        top=collections.Counter(); up=[]
        for i,d in enumerate(D):
            for k,v in (d['state'].get('enemy_army') or {}).items():
                if k in group and v[0]>top[k]: top[k]=v[0]; up.append(i)
        up=sorted(set(up)); near={j for i in up for j in range(i,len(D)) if t[j]-t[i]<=60}; good=lambda J:sum(any(k in ANSWER[name] for k in ask[j]) for j in J); some=lambda J:sum(bool(ask[j]) for j in J); far=[j for j in range(len(D)) if j not in near]
        lean=lambda j:(D[j]['answer'].get('lean') or {}).get('AA' if name=='air' else 'AT'); L=[lean(j) for j in range(len(D)) if lean(j) is not None]
        print(f"  more {name} than ever in enemy_army {len(up)} times: he asks for {'AA' if name=='air' else 'something against tanks'} in {good(near)} of {len(near)} answers in the 60 s after it ({good(near)/max(1,len(near)):.0%}), in {good(far)} of {len(far)} others ({good(far)/max(1,len(far)):.0%}); anything new at all in {some(near)/max(1,len(near)):.0%} and {some(far)/max(1,len(far)):.0%} of them; \"lean\" on {'AA' if name=='air' else 'AT'} in {len(L)} answers{f', {min(L)} to {max(L)}' if L else ''}")
if __name__=='__main__':
    for r in sys.argv[1:]: print('==',r); main(r)
