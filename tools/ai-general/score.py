# the game's own conquest score at the end of a test match (Osama 24 Dec 2026: note the score at the end). From the game's record (events.jsonl, since g101) or worked out from the zones in ai-track.jsonl: every 30 s from 300 s on the side that
# holds more zone points gets the difference. A contested zone counts for nobody in the game, the records do not say which are: g101 60 for a real 58, g100 at 690 s 120 as on the scoreboard. usage: score.py RUN...
import json,sys,os
W='/home/sam/tars/work/ba-dev/replicas/codex/work/llm-general-1222/runs/'
def real(run):
    if not os.path.exists(W+run+'/events.jsonl'): return None
    l=[json.loads(l)['data']['award'] for l in open(W+run+'/events.jsonl') if '"conquest_tick"' in l]; return (l[-1]['TotalAlpha'],l[-1]['TotalBravo']) if l else None
def worked_out(run):
    Z=[]; a=b=0
    for l in open(W+run+'/ai-track.jsonl'):
        try: r=json.loads(l)
        except ValueError: continue   # the last line of a match can be cut off
        if 'zones' in r: Z.append((r['t'],*(sum(z[3] for z in r['zones'] if z[4]==s) for s in('Alpha','Bravo'))))
    for t in range(300,int(Z[-1][0])+1,30): _,x,y=min(Z,key=lambda q:abs(q[0]-t)); a+=max(0,x-y); b+=max(0,y-x)
    return a,b
if __name__=='__main__':
    for run in sys.argv[1:]: r=real(run); a,b=r or worked_out(run); print(f"{run} game score {a}:{b} ({'recorded' if r else 'worked out from the zones'})")
