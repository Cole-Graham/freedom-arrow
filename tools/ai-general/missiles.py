# The game's own count of destroyed and lost points (FaTally.cs, from UnitDeathSystem) takes every missile shot down in flight for a dead unit of 100 points (found 25 Dec 2026, match g111: a minute with five missiles
# shot down and no other loss was 5 dead, 500 points; that match 86 enemy missiles, 8,600 of 21,915 points). at(RUN) gives the missiles shot down by a time of the match, to take them off. usage: missiles.py RUN...
import json,re,sys,collections
from view import W
SHELL=9999
def sec(h): a,b,c=h.split(':'); return int(a)*3600+int(b)*60+float(c)
def read(run):
    """[(second of the match, team, is a missile)] of all that died by a hit; shots.jsonl has the game's clock, the fit to the tally's counts a minute finds the difference"""
    L=open(W+f'runs/{run}/Latest.log',errors='replace').read(); T=[]; D={}; t0=sec(re.search(r'\[(\d\d:\d\d:\d\d\.\d+)\][^\n]*FA_COMMANDER buy t=0 ',L)[1])
    for h,x in re.findall(r'\[(\d\d:\d\d:\d\d\.\d+)\][^\n]*FA_TALLY minute: ([^\n]*)',L):
        c=collections.Counter()
        for s,n in re.findall(r'(Alpha|Bravo) kills \d+ \(\d+\) / losses \d+ \((\d+)\)',x): c[s]+=int(n)
        T.append((sec(h)-t0,c))
    for l in open(W+f'runs/{run}/shots.jsonl'):
        try: r=json.loads(l)
        except ValueError: continue
        d=r['data']
        if r['kind']=='hit' and d.get('targetHpBefore') is not None and d['targetHpBefore']-d['damage']<=0.001: t=d['target']; D.setdefault(t.get('identity') or t['e'],(r['t'],t['team'],t['id']==SHELL))
    def miss(o): return sum(abs(sum(1 for t,s,_ in D.values() if s==q and a<=t+o<b)-(cb[q]-ca[q])) for (a,ca),(b,cb) in zip(T,T[1:]) for q in('Alpha','Bravo'))
    o=min(range(-300,60),key=miss); return [(t+o,s,m) for t,s,m in D.values()],miss(o),sum(T[-1][1].values())
def at(run,T,_={}):
    if run not in _: _[run]=read(run)[0]
    return collections.Counter(s for t,s,m in _[run] if m and t<=T)
if __name__=='__main__':
    for r in sys.argv[1:]: d,e,n=read(r); print(r,'missiles shot down',dict(collections.Counter(s for _,s,m in d if m)),f'(deaths by a hit against the tally: {e} of {n} in another minute or missing)')
