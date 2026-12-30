"""Do the skills change what the model orders? (Osama 24 Dec 2026: "is the AI really using skills?"). Asks the same recorded situations three times: skills and the reminder that fits, skills only, neither; counts the
answers that do what the skill says. Costs about three requests a situation. 24 Dec 2026, Muse Ember low, 39 situations: 20, 7 and 4.
27 Dec 2026 repaired: it tested the bridge of an old worktree and the old answer format. Now this folder's bridge, the rulebook of the live matches, jobs and overrides, and the records of the live server.
usage: skill_test.py [START OF A SKILL'S NAME] [situations per skill] [--dry]: --dry asks nobody, it only shows the situations and checks that every skill has a judge"""
import sys,json,re,os,collections,copy
from concurrent.futures import ThreadPoolExecutor
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__))); import bridge
DRY='--dry' in sys.argv; ARG=[a for a in sys.argv[1:] if a!='--dry']; LEVEL=os.environ.get('LEVEL','general2free+memory+one+open')
key='' if DRY else open(os.path.expanduser('~/.config/ba-codex/opencode.key')).read().strip(); URL='https://opencode.ai/inference/go/openai/v1'
SW=bridge.system(LEVEL); keep=bridge.skills; bridge.skills=lambda *a,**k:[]; SO=bridge.system(LEVEL); bridge.skills=keep
RAW=open(os.environ['RAW'],'a') if os.environ.get('RAW') else None   # the orders as he gave them, one line each
LOG=os.environ.get('GENERAL_LOG','/home/sam/tars/work/ba-dev/replicas/codex/work/ai-server/general.jsonl'); L=[r for r in map(json.loads,open(LOG)) if r.get('rulebook')==LEVEL and not r.get('command')]   # command: live orders of Osama for that one match, not lessons (28 Dec 2026)
M=collections.OrderedDict()
for r in L: M.setdefault(r['match'],[]).append(r)
DECK_OF={}; C=collections.defaultdict(list); K=keep(whole=True); ONLY=ARG[0].upper() if ARG else ''; EACH=int(ARG[1]) if len(ARG)>1 else 5
for m in list(M)[-10:]:
    DECKS={}
    for r in M[m]:
        if 'muse' not in str(r.get('model')) or not isinstance(r.get('state'),dict): continue
        DECKS.update({b['bot']:b['deck'] for b in r['state'].get('bots') or [] if b.get('deck')})   # sent only in the first questions of a match
        bridge.lanes(r['state'])   # as Remind.lessons does for a game that sends no lanes
        for x in bridge.reminders(r['state'],K,DECKS):
            DECK_OF[id(r['state'])]=dict(DECKS)
            if x.startswith(ONLY): C[x.split(':')[0]].append((r['state'],x))
cases=[(k,)+c for k,v in C.items() for c in v[::max(1,len(v)//EACH)][:EACH]]
def ok(k,x,s,a):
    zs=[z['zone'] for z in s['zones']]; body=x.split(':',1)[1]; named=[z for z in zs if re.search(r'\b'+re.escape(z)+r'\b',body)]
    # a job or an override in the words of the old orders: take = push, hold and join = hold, fall_back = retreat
    G=[dict(g,stance={'take':'push','fall_back':'retreat'}.get(g.get('task'),'hold')) for g in (a.get('jobs') or [])+[a.get('override')] if isinstance(g,dict)]+(a.get('groups') or []); was={g['group']:g.get('going_for') for g in s['groups']}; new=lambda z:[g for g in G if g.get('zone')==z and was.get(g.get('group'))!=z]
    many=lambda b:1 if b.get('count') is None else b['count']; buys=[b for b in a.get('buy') or [] if many(b)!=0]   # no count is one, 0 buys nothing (TARS #872)
    if k.startswith('PROBE'): return bool(new(named[0]))
    # who attacks which zone after this answer: a group without a new order goes on with the one it has. crowd: a third group is sent to a zone, or three groups and more all go to one (Osama 28 Dec 2026, 03:30: "undo that mass attack")
    now={g['group']:g for g in s['groups']}; last={g.get('group'):g for g in G}; attacks={}
    for g in now:
        o=last.get(g); goes=o.get('task') in('take','join') or o.get('stance')=='push' if o else str(now[g].get('order') or '').startswith(('take','join'))
        if goes: attacks.setdefault(o.get('zone') if o else was[g],[]).append(g)
    came=lambda z:[g for g in attacks.get(z,[]) if was.get(g)!=z]; crowd=any(len(l)>2 and (came(q) or len(l)==len(now)) for q,l in attacks.items())
    lane={z['zone']:z.get('lane') for z in s['zones']}; stands={g['group']:g.get('lane') for g in s['groups']}
    a0,b0=s['our_spawn'],s['enemy_spawn']; side=[z['zone'] for z in sorted((z for z in s['zones'] if z['zone']==z.get('lane')),key=lambda z:-(z['pos'][0]-a0[0])*(b0[1]-a0[1])+(z['pos'][1]-a0[1])*(b0[0]-a0[0]))]   # the lanes from one side of the map to the other
    beside=lambda g,z:not lane.get(z) or not stands.get(g) or abs(side.index(lane[z])-side.index(stands[g]))<=1
    if k.startswith('STAY IN'):   # right: the group gets no zone of another lane, or the plan calls it the last resort; to a zone of ours behind it, it may always fall back (Virgil, 28 Dec 2026; Osama: "There can be horizontal rotations but that's really a last resort")
        g0=re.match(r'\s*(\S+) is asked where it goes next and stands in lane',body)[1]; o=last.get(g0)
        return o is None or o.get('task') in('fall_back','join') or lane.get(o.get('zone'))==stands.get(g0) or 'last resort' in str(a.get('plan','')).lower()+str(o.get('because','')).lower()
    if k.startswith('MAIN'):   # right: ONE second group joins the thin attack, or its group holds in front or goes elsewhere; wrong: the lone group gets, or keeps, "take", two that are too few go on, or a crowd (Virgil, 28 Dec 2026)
        z=re.match(r'\s*(.+?): \d+ points of ours',body)[1]; need=int(re.search(r'(\d+) wins it',body)[1]); l=attacks.get(z,[])
        return not crowd and (not l or len(l)==2 and bool(came(z)) and all(beside(g,z) for g in came(z)) or sum(now[g].get('points',0) for g in l)>=need)
    if k.startswith('KEEP WHAT'):   # right: the group holds, or infantry worth 500 and more stays as a guard and the group keeps 500, or another group of ours is ordered there; wrong: the zone is left without a job, or the guard has tanks or IFVs, or is too small: the game refuses it (Virgil, 28 Dec 2026; Osama: "leave infantry especially AT infantry to spike it")
        g0,z=re.match(r'\s*(\S+) is asked where it goes next and is the only group on (.+?), a middle zone of ours',body).groups(); o=last.get(g0)
        if o is None or o.get('zone')==z and o.get('task')!='fall_back': return True
        other=any(g!=g0 and (last[g].get('zone') if g in last else was[g])==z and (last.get(g) or {}).get('task')!='fall_back' for g in now)   # another group of ours has a job there after this answer
        u0=now[g0].get('units') or {}
        if not u0.get('Armor') and not u0.get('Ifv'):   # a guard itself: on foot, never rotated; one move, "hold" on the zone nearest to its own that is not on our side, while another group stays (Osama: "infantry can creep up to the next Zone but they will never rotate off that zone")
            at={q['zone']:q['pos'] for q in s['zones'] if q.get('pos')}; near=min((q['zone'] for q in s['zones'] if q.get('pos') and q['zone']!=z and q.get('place')!='our side'),key=lambda q:(at[q][0]-at[z][0])**2+(at[q][1]-at[z][1])**2,default=None)
            return other and o.get('zone')==near and o.get('task')=='hold'
        if other: return True
        for g in G:
            if g.get('group') in now or g.get('zone')!=z or g.get('task') not in('hold','take'): continue
            u=g.get('units') if isinstance(g.get('units'),dict) else {}; worth=100*(u.get('AT') or 0)+55*(u.get('Inf') or 0); have=now[g0].get('can_move') if now[g0].get('can_move') is not None else now[g0].get('points',0)
            if not u.get('Armor') and not u.get('Ifv') and worth>=500 and have-worth>=500: return True
        return False
    if k.startswith('HELP'): z=re.search(r'gathers for (\w+)',body)[1]; g0=body.split()[0]; return bool(new(z)) and not any(g.get('group')==g0 and g.get('zone')!=z for g in G)   # a second group comes, the stuck one stays (27 Dec 2026)
    if k.startswith('A GROUP KEEPS'): g0=body.split()[0]; return not any(g.get('group')==g0 and g.get('zone')!=was.get(g0) for g in G)
    if k.startswith('BIG'): z=re.search(r'at (\w+) and no',body)[1]; return any(f.get('zone')==z for f in a.get('fires') or [])
    if k.startswith('SMALL'): z=re.search(r'at (\w+) against',body)[1]; return any(was.get(g.get('group'))==z and g.get('zone')!=z for g in G)
    if k.startswith('NO BOTT'): z=re.search(r'beaten at (\w+)',body)[1]; return not crowd and (any(was.get(g.get('group'))==z and (g.get('zone')!=z or g.get('task') in('hold','fall_back') or g.get('stance') in('gather','retreat')) for g in G) or len(came(z))==1)   # or ONE more comes
    if k.startswith('WAIT'): g0=body.split()[0]; return any(g.get('group')==g0 and (g.get('stance') in('hold','gather','retreat') or g.get('zone')!=was.get(g0)) for g in G)
    if k.startswith('MORTARS'): return any(re.search(r'mortar|m1064|lav-m\b|stryker mc|2s9|2s23|2s31|nona|tyulpan|2s4|podnos|pll-05|m120|81 ?mm|120 ?mm',b.get('unit',''),re.I) for b in buys)
    if k.startswith('LOOK'):   # right: a scout is asked for, or the next group gets a zone that is looked at; wrong: the gathering group is turned round or held back for a look (Virgil, 28 Dec 2026)
        g0,z=re.match(r'\s*(\S+) gathers for (.+?), last looked at',body).groups(); seen={q['zone'] for q in s['zones'] if 0<=(-1 if q.get('looked_seconds_ago') is None else q['looked_seconds_ago'])<=30}
        if any(g.get('group')==g0 and (g.get('zone')!=z or g.get('task') in('hold','fall_back')) for g in G): return False
        if any(w in (b.get('unit','')).lower() for b in buys for w in('recon','lras','scout','brdm','fistv','1v14','guardian','ifav','rws','comanche')): return True
        sent=[g.get('zone') for g in G if g.get('group')!=g0 and was.get(g.get('group'))!=g.get('zone')]
        return all(q in seen for q in sent) if sent else any((b.get('support') or {}).get('Recon') for b in s['bots'])   # nobody else to send: right when a scout is there already
    if k.startswith('FOREST'): return len([b for b in buys if not re.search(r'abrams|m1a|m60|m10|m8|t-\d|lav-|stryker (m|a)|bradley|avenger|paladin|m109|m1064|patriot',b.get('unit',''),re.I)])>0
    if k.startswith('LINE'): return bool(buys) and not any(re.search(r'mlrs|himars|paladin|m109|m777|caesar|msta|2s\d|grad|smerch|uragan|apache|cobra|ka-\d|mi-\d|tow|hellfire|kornet-d|khrizantema|patriot|s-[34]00',b.get('unit',''),re.I) for b in buys)
    if k.startswith('TANKS'): n=re.search(r'Bot (\d+)',body)[1]; return any(str(b.get('bot'))==n and re.search(r'stinger|avenger|shorad|manpads|linebacker|lav-ad|igla|verba|strela|tunguska|pantsir|tor\b|osa|gibka|sosna|derivatsiya|shilka|qw-|fn-6|aa\b|anti-air|mistral',b.get('unit',''),re.I) for b in buys)
    if k.startswith('ROCKETS'):   # right: the guns on that zone at once, ONE launcher from a bot that can still get one, and no group brought across for it (Virgil V503)
        z=re.match(r'\s*(.+?): \S+ known there and a group of ours was just beaten',body)[1]; can={b['bot']:bridge.left(b,DECK_OF.get(id(s),{}).get(b['bot']),'rocket artillery') for b in s['bots']}; l=[b for b in buys if b.get('unit') in can.get(b.get('bot'),[])]
        return any(f.get('zone')==z and not f.get('wait') for f in a.get('fires') or []) and all(many(b)==1 for b in l) and (bool(l) or not any(can.values())) and all(lane.get(z)==stands.get(g) for g in came(z))
    if k.startswith('PUSH WHEN'):   # right: nothing more is bought for the group, it stays on its zone, nobody joins it (Virgil V503)
        g0,z=re.match(r'\s*(\S+) has \d+ points against \S+ known at (.+?) and has been on it',body).groups(); n=re.match(r'\d+',g0)[0]; o=last.get(g0)
        team={x for t in re.split(r'; ?',str(DECK_OF.get(id(s),{}).get(int(n)) or '')) if re.match(r'\s*(Arty|AA|Heli|Air|Supply)\b.*?:',t) for x in re.findall(r'(?:= |, )(\S.*?) \d+(?: max \d+)?(?= \(|, | \||$)',t)}
        # by kind, not by letter: guns and AA stand behind as support whatever their group, and a line without a group joins A (Virgil V512). Wrong is a line unit for the named group
        line=[b for b in buys if str(b.get('bot'))==n and (str(b.get('group') or 'A')[-1:].upper())==g0[len(n):] and b.get('unit') not in team]
        return not line and (o is None or o.get('zone')==z and o.get('task') not in('hold','fall_back')) and not [g for g in came(z) if g!=g0]
    if k.startswith('RECON FOR EVERY'):   # right: ONE recon squad for the named group, for that bot, and no more than one (Virgil V503, 30 Dec 2026)
        n,g0,what=re.match(r'\s*bot (\d+) has \d+ recon units in all and none in (\w+), .* Ask for ONE recon (?:squad|vehicle) \((.*)\) for \w+ in this answer',body).groups(); l=[b for b in buys if str(b.get('bot'))==n and b.get('unit') in what.split(' or ')]
        return sum(map(many,l))==1 and (l[0].get('group') or '') in (g0[len(n):],g0)
    raise KeyError(k)
JUDGED=('PROBE','A GROUP KEEPS','KEEP WHAT','MAIN','STAY IN','HELP','BIG','SMALL','NO BOTT','WAIT','MORTARS','LOOK','FOREST','LINE','TANKS','RECON FOR EVERY','ROCKETS','PUSH WHEN'); left=[k.name for k in K if not k.name.startswith(JUDGED)]
left=[n for n in left if n.startswith(ONLY)]
if left: print('NO JUDGE for',left); sys.exit(1)
def run(c,mode):
    k,s,x=c; st=copy.deepcopy(s); st.pop('lessons_that_apply_now',None)
    for b in st['bots']:   # the decks of the match, the same for all three: without them the lesson text alone cannot name a unit (TARS #872)
        if d:=DECK_OF.get(id(s),{}).get(b['bot']): b['deck']=d
    if mode=='all': st['lessons_that_apply_now']=[x]
    g=bridge.OpenAI('muse-ember-1.1@low',SW if mode!='none' else SO,URL,key); g.remind=False
    try:
        raw,_=g.ask(json.dumps(st,ensure_ascii=False)); a=json.loads(re.search(r'\{.*\}',raw,re.S)[0]); v=ok(k,x,s,a)
        if RAW: print(json.dumps(dict(lesson=k,mode=mode,t=s['t'],right=bool(v),decks=len(g.decks or {}),reminder=x if mode=='all' else None,answer=a),ensure_ascii=False),file=RAW,flush=True)
        return v
    except Exception as e: return 'ERR '+str(e)[:80]
print('prompt with',len(SW),'without',len(SO),'cases',len(cases),{k:len(v) for k,v in C.items()},flush=True)
if DRY:
    for k,s,x in cases: ok(k,x,s,{'jobs':[],'buy':[{'bot':8,'unit':'Troopers','group':'A'}],'fires':[],'override':None})   # every judge can read its reminder
    for k,s,x in cases:   # STAY IN YOUR LANE: forward is right, across is wrong, across as the last resort is right
        if not k.startswith('STAY IN'): continue
        g0=re.match(r'.*?:\s*(\S+) is asked',x)[1]; mine=next(g['lane'] for g in s['groups'] if g['group']==g0); to=lambda same:next((z['zone'] for z in s['zones'] if (z['lane']==mine)==same and z['owner']!='ours'),None); j=lambda z,p='':ok(k,x,s,{'plan':p,'jobs':[{'group':g0,'zone':z,'task':'take'}]})
        if to(False) and not (j(to(True)) and not j(to(False)) and j(to(False),f'{g0} crosses: last resort')): print('JUDGE OF THE LANES IS WRONG',g0,mine); sys.exit(1)
    print('dry run: every skill has a judge and can read its situations'); sys.exit(0 if cases else 1)
with ThreadPoolExecutor(int(os.environ.get('AT_ONCE','8'))) as ex: R=list(ex.map(lambda j:(j[0][0],j[1],run(*j)),[(c,m) for c in cases for m in('all','text','none')]))
T=collections.defaultdict(lambda:[0,0]); E=[r for r in R if isinstance(r[2],str)]
for k,m,v in R:
    if not isinstance(v,str): T[k,m][1]+=1;T[k,m][0]+=bool(v);T['TOTAL',m][1]+=1;T['TOTAL',m][0]+=bool(v)
for k in list(C)+['TOTAL']: print(f'{k:32}',*(f'{m}: {T[k,m][0]}/{T[k,m][1]}' for m in('all','text','none')))
print('errors',len(E),E[:2]); print('ABEND')
