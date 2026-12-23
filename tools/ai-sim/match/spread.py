#!/usr/bin/env python3
"""spread.py RUNDIR ...: how the battle groups of each side are spread over the zones, from ai-track.jsonl (every 5 s, from 3 min of battle)"""
import json,sys,collections,re
for d in sys.argv[1:]:
    by=collections.defaultdict(dict)
    for l in open(d+'/ai-track.jsonl'):
        try:j=json.loads(l)
        except ValueError:continue
        if 'bot' in j and j['t']>=180: by[(j['side'],round(j['t']/5))][j['bot']]=j['zone']
    n=len(by) or 1;f=[v for v in by.values() if len(v)>=3];m=len(f) or 1
    z=collections.Counter(q for v in by.values() for q in v.values());t=sum(z.values()) or 1
    out=''
    try:
        s=open(d+'/story.txt').read();out=' | '+', '.join(m[1] for m in [re.search(r'outnumbered \(.*?\): (\d+%)',s)] if m)+' of losses outnumbered'
    except OSError: pass
    print(f"{d.split('/')[-1]:6} zones covered per team {sum(len(set(v.values())) for v in f)/m:.2f}, 3 or more groups on one zone {sum(max(collections.Counter(v.values()).values())>=3 for v in f)/m:.0%}{out} | {', '.join(f'{k} {v/t:.0%}' for k,v in z.most_common(7))}")
