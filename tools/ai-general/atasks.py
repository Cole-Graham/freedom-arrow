# what the officers told the anti-tank teams: tasks, distance, and the share of time in the place of their last goal, whatever the task. usage: atasks.py RUN...
import json,sys,re,math,collections,statistics as st
W='/home/sam/tars/work/ba-dev/replicas/codex/work/llm-general-1222/'
for run in sys.argv[1:]:
    L=open(W+f'runs/{run}/Latest.log',errors='replace').read(); m=re.search(r'match (game-[\w-]+?)[\s\r\n]',L)[1]; c=collections.Counter(); asked=0; dist=collections.defaultdict(list); near=[]; high=[]; teams=set(); goals=collections.defaultdict(list); zone={}; rows=[]
    for l in open(W+f'runs/{run}/ai-track.jsonl'):
        try:r=json.loads(l)
        except: continue
        if 'zones' in r: zone.update({z[0]:z[1:3] for z in r['zones']})
        if isinstance(r.get('units'),list) and r['side']=='Alpha': rows.append(r)
    for l in open(W+'ai-general.jsonl'):
        if m not in l: continue
        d=json.loads(l)
        if d['level']!='officer2' or not d.get('answer'): continue
        s=d['state']; P={p['name']:p for p in s['places']}; T={q['squad']:q for q in s['squads'] if q['kind']=='anti-tank team'}; teams|=set(T); z=zone.get(s['zone']['name'])
        for q in T.values():
            if q.get('decide'): asked+=1; near.append(sum(math.dist(p['pos'],q['pos'])<=300 and (p.get('height') or 0)>=8 for p in P.values()))
        for g in d['answer'].get('goals') or []:
            u=g.get('squad'); p=P.get(str(g.get('place')).upper())
            if u in T and p: c[g.get('task')]+=1; dist[g.get('task')].append(math.dist(p['pos'],T[u]['pos'])); high.append((p.get('height') or 0)>=8); goals[u].append((s['t'],(z[0]+p['pos'][0],z[1]+p['pos'][1])))
    n=k=0
    for r in rows:
        if r['t']<180: continue
        for x in r['units']:
            if x[0] in teams and x[8]!=-1:
                n+=1; g=[q for q in goals[x[0]] if q[0]<=r['t']]; k+=bool(g) and x[8]==9 and math.dist(x[4:6],g[-1][1])<45
    print(run,len(teams),'teams, asked',asked,'times; told',dict(c),'| median distance',{t:round(st.median(v)) for t,v in dist.items()},'| in a tall building',f'{100*sum(high)/max(1,len(high)):.0f}%','| tall buildings within 300 on his list, median',st.median(near) if near else '-','| time in the place of the last goal, any task',f'{100*k/max(1,n):.0f}%')
