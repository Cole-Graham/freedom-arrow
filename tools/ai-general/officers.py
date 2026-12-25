# the officers of a match, from the bridge's log: calls per group, seconds, tokens. usage: off.py RUN_DIR
import json,sys,re,collections,statistics as st
L=open(sys.argv[1]+'/Latest.log',errors='replace').read(); m=re.search(r'match (game-[\w-]+?)[\s\r\n]',L)[1]; r=[json.loads(l) for l in open('/home/sam/tars/work/ba-dev/replicas/codex/work/llm-general-1222/ai-general.jsonl') if m in l]
for lv in ('general','officer2'):
    x=[d for d in r if d['level']==lv]; a=[d for d in x if d.get('answer')]
    if a: print(lv,len(x),'calls,',len(x)-len(a),'failed; seconds median %.1f, longest %.1f; tokens in %d (cached %d), out %d, per answer %d'%(st.median(d['seconds'] for d in a),max(d['seconds'] for d in a),sum(d.get('in',0) for d in a),sum(d.get('cached',0) for d in a),sum(d.get('out',0) for d in a),sum(d.get('out',0) for d in a)/len(a)))
    for e,n in collections.Counter(d.get('error') for d in x if d.get('error')).most_common(3): print('   ',n,e)
print('calls per group',dict(collections.Counter(d['state']['group'] for d in r if d['level']=='officer2' and d.get('state'))))
