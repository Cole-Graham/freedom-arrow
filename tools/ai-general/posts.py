# anti-tank teams and their posts, from the logs: seconds from an anchor goal of the officer to being in it, and the share of the teams' time spent in it, in another building, trees, the open. usage: posts.py [-v] RUN...
import json,sys,re,math,collections,statistics as st
W='/home/sam/tars/work/ba-dev/replicas/codex/work/llm-general-1222/'; v='-v' in sys.argv; AI=None
for run in [a for a in sys.argv[1:] if a!='-v']:
    L=open(W+f'runs/{run}/Latest.log',errors='replace').read(); m=re.search(r'match (game-[\w-]+?)[\s\r\n]',L)[1]; rows=[]; zone={}
    for l in open(W+f'runs/{run}/ai-track.jsonl'):
        try:r=json.loads(l)
        except: continue
        if 'zones' in r: zone.update({z[0]:z[1:3] for z in r['zones']})
        if isinstance(r.get('units'),list) and r['side']=='Alpha': rows.append(r)
    place={}; teams=set()
    for l in open(W+'ai-general.jsonl'):
        if m not in l: continue
        d=json.loads(l)
        if d['level']!='officer2' or not d.get('state'): continue
        s=d['state']; c=zone.get(s['zone']['name'])
        if c:
            for p in s['places']: place[s['group'],p['name']]=(c[0]+p['pos'][0],c[1]+p['pos'][1])
        teams|={q['squad'] for q in s['squads'] if q['kind']=='anti-tank team'}
    goals=collections.defaultdict(list)
    for g,t,rest in re.findall(r'officer (\d+[A-D]) t=(\d+) \([^|]*\| ([^\r\n]*)',L):
        for u,stays,task,p in re.findall(r'squad (\d+) (stays: )?(push|hold|anchor|fall_back) ([BT]\d+)',rest):
            if int(u) in teams and (g,p) in place: goals[int(u)].append((int(t),task,p,place[g,p],bool(stays)))
    at=collections.defaultdict(list)
    for r in rows:
        for x in r['units']:
            if x[0] in teams: at[x[0]].append((r['t'],x[4:6],x[8]))
    there=0; got=[]; never=[]; tm=collections.Counter()
    for u,l in goals.items():
        for i,(t,task,p,c,stays) in enumerate(l):
            if task!='anchor' or stays: continue
            end=l[i+1][0] if i+1<len(l) and l[i+1][2]!=p else 99999; tr=[q for q in at[u] if t<=q[0]<end]; hit=next((q[0]-t for q in tr if q[2]==9 and math.dist(q[1],c)<45),None); start=min((math.dist(q[1],c) for q in tr[:1]),default=None)
            if not tr: continue
            if tr[0][2]==9 and math.dist(tr[0][1],c)<45: there+=1; continue   # it was in the place already: shows nothing
            (got if hit is not None else never).append((u,p,t,hit if hit is not None else tr[-1][0]-t,round(start)))
    for u in teams:
        cur=None
        for t,pos,k in at[u]:
            if k==-1 or t<180: continue
            for q in goals[u]:
                if q[0]<=t: cur=q
            tm[{'anchor':'anchor post','hold':'hold post'}[cur[1]] if cur and cur[1] in('anchor','hold') and k==9 and math.dist(pos,cur[3])<45 else {9:'other building',2:'trees',3:'trees'}.get(k,'open')]+=1
    n=sum(tm.values()) or 1; h=[g[3] for g in got]
    print(run,f'{len(teams)} teams, anchor goals for a team that was not there yet {len(got)+len(never)} (and {there} for one that was): reached {len(got)}, median {st.median(h) if h else "-"} s (from {st.median(g[4] for g in got) if got else "-"} away), never {len(never)}; time after 3 min:',', '.join(f'{k} {100*x/n:.0f}%' for k,x in tm.most_common()))
    print('   anchor goals per team %.1f, for how many different places %.1f; over 300 away %d; the officer was refused: %d for a post too far, %d full'%(sum(q[1]=='anchor' and not q[4] for l in goals.values() for q in l)/max(1,len(teams)),sum(len({q[2] for q in l if q[1]=='anchor'}) for l in goals.values())/max(1,len(teams)),sum(g[4]>300 for g in got+never),len(re.findall(r'a post is at most',L)),len(re.findall(r'has no room for',L))))
    last={}
    for x in re.findall(r'FA_AI_MATCH_REPORT (\{.*)',L):
        b=re.search(r'"bot":(\d+),"side":"Alpha"',x)
        if b: last[b[1]]=x
    tl,no,nt=[sum(int((re.search(r'"%s":(\d+)'%k,x) or [0,0])[1]) for x in last.values()) for k in('tall_looks','tall_none','tall_none_teams')]
    if tl: print(f'   a tall building within 300 of the team: looked {tl} times, none there at all {no} times, {nt} different teams')
    # what the walk costs: legs to a post with an enemy in range, fire (R1, or R3 in the post) within 30 s after one, the team gone from the map within 30 s after one
    legs=[(int(t),int(u),w) for t,u,w in re.findall(r't=(\d+): squad (\d+) R5 to its post,? ?(sees nobody from this house|nobody shoots at it|out of a house|out of the trees)',L)]; fire=[(int(t),int(u)) for t,u in re.findall(r't=(\d+): squad (\d+) (?:R1 takes fire|R3 shot at)',L)]; end=max(r['t'] for r in rows)
    lost=[u for t,u,w in legs if at[u] and at[u][-1][0]<=t+30 and at[u][-1][0]<end-12]
    print('   post legs: out of a house',sum('house' in w for *_,w in legs),', out of the trees',sum('shoots' in w or 'trees' in w for *_,w in legs),'| fire (R1 or R3) within 30 s:',sum(any(q==u and t<=x<=t+30 for x,q in fire) for t,u,w in legs),'| lost within 30 s:',len(lost))
    if v: print('  reached',got); print('  never (squad, place, given at, seconds watched, distance)',never)
