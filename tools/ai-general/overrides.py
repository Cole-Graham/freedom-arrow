# overrides of a match: where to, what the state said there. usage: ovr.py HHMM-prefix of the match id (from Latest.log)
import json,sys,re
run=sys.argv[1]; L=open(run+'/Latest.log',errors='replace').read(); m=re.search(r'match (game-\S+?)[\s\r\n]',L)[1]; n=q=0
for l in open('/home/sam/tars/work/ba-dev/replicas/codex/work/llm-general-1222/ai-general.jsonl'):
    if m not in l: continue
    d=json.loads(l); s=d.get('state'); o=(d.get('answer') or {}).get('override')
    if not s or not o or not o.get('group'): continue
    z=next((z for z in s['zones'] if z['zone']==o.get('zone')),None); g=next((g for g in s['groups'] if g['group']==o['group']),{})
    if z: n+=1; quiet=z['owner']=='ours' and not z['enemy_inside'] and z['known_enemy']<100; q+=quiet; print(s['t'],o['group'],'was',g.get('order'),'->',o['task'],o['zone'],z['owner'],'known',z['known_enemy'],'contested',z.get('contested'),'QUIET' if quiet else '','|',o.get('because'))
print(n,'overrides,',q,'to a quiet zone of ours')
