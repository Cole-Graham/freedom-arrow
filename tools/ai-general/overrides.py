# overrides of a match: where to, what the state said there, and why (mass: a group joins another for one attack, the main effort since 28 Dec 2026; share: points uneven or nobody goes there; number: the known enemy at the old or new zone changed by half or more since that group got its job). usage: overrides.py RUN_DIR
import json,sys,re
run=sys.argv[1]; L=open(run+'/Latest.log',errors='replace').read(); m=re.search(r'match (game-[\w-]+)',L)[1]; n=q=0; why={'mass':0,'share':0,'number':0,'other':0}; seen={}
for l in open('/home/sam/tars/work/ba-dev/replicas/codex/work/llm-general-1222/ai-general.jsonl'):
    if m not in l: continue
    d=json.loads(l); s=d.get('state'); o=(d.get('answer') or {}).get('override')
    ans=d.get('answer') or {}
    if s:
        for j in ans.get('jobs') or []:
            if isinstance(j,dict): now={x['zone']:0 if x['known_enemy']=='unknown' else x['known_enemy'] for x in s['zones']}; seen_next=(j.get('group'),now); seen[seen_next[0]]=now
    if not s or not o or not o.get('group'): continue
    z=next((z for z in s['zones'] if z['zone']==o.get('zone')),None); g=next((g for g in s['groups'] if g['group']==o['group']),{})
    if z:
        text=str(o.get('because') or '').lower(); old=(g.get('going_for') or ''); en={x['zone']:0 if x['known_enemy']=='unknown' else x['known_enemy'] for x in s['zones']}; was=seen.get(o['group'],{})
        kind='mass' if re.search(r'main effort|together|second group|joins?\b|1\.5 times|wins it',text) else 'share' if re.search(r'share|\b0 going|nobody going|overfull|surplus|uncovered|empty|leaves',text) else 'number' if any(abs(en.get(k,0)-was.get(k,0))>=max(150,0.5*max(en.get(k,0),was.get(k,0))) for k in (old,o['zone']) if was) else 'other'; why[kind]+=1
        n+=1; quiet=z['owner']=='ours' and not z['enemy_inside'] and en[z['zone']]<100; q+=quiet; print(s['t'],o['group'],'was',g.get('order'),'->',o['task'],o['zone'],z['owner'],'known',z['known_enemy'],'contested',z.get('contested'),'QUIET' if quiet else '',kind,'|',o.get('because'))
print(why); print(n,'overrides,',q,'to a quiet zone of ours')
