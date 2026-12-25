# do the anti-tank teams of our side fire more? Anti-tank missiles (weapon type 80) fired by the unit types of view.py, from shots.jsonl; minutes on the ground of the same teams, and of those the minutes with an enemy on the ground within
# 700. After Virgil's scratch/llm-audit/atfire.py (24 Dec 2026), which counted the minutes of every squad with the role AT and the missiles of any squad. Missiles fired, not hits: a hit row does not say who fired. usage: atfire.py RUN...
import json,sys,math,collections,statistics as st
import teams
W='/home/sam/tars/work/ba-dev/replicas/codex/work/llm-general-1222/runs/'; TEAMS={k for k,q in teams.table().items() if q[3]}
def count(run):
    ground=near=0; T=collections.defaultdict(dict); shots=collections.Counter(); who=collections.Counter()
    for l in open(W+run+'/ai-track.jsonl'):
        try: r=json.loads(l)
        except ValueError: continue   # the last line of a match can be cut off
        if isinstance(r.get('units'),list): T[r['t']].setdefault(r['side'],[]).extend(r['units'])
    for t,s in T.items():
        foe=[x[4:6] for x in s.get('Bravo',[]) if x[6]!='aboard' and x[3] not in('Heli','Plane') and x[4]]
        for x in s.get('Alpha',[]):
            if x[2] in TEAMS and x[8]!=-1: ground+=1; near+=any(math.dist(f,x[4:6])<=700 for f in foe)
    for l in open(W+run+'/shots.jsonl'):
        try: r=json.loads(l)
        except ValueError: continue
        if r['kind']=='shot' and r['data']['weaponType']==80 and r['data']['shooter']['team']=='Alpha' and r['data']['shooter']['id'] in TEAMS: shots[r['data']['shooter']['e']]+=1; who[r['data']['shooter']['name']]+=1
    step=(max(T)-min(T))/max(1,len(T)-1)/60; n=sum(shots.values()); return dict(missiles=n,tow=who['TOW-2A'],teams=len(shots),minutes=ground*step,rate=10*n/max(1,ground*step),rate_near=10*n/max(1,near*step))
if __name__=='__main__':
    for run in sys.argv[1:]: c=count(run); print(f"{run} anti-tank missiles fired by the teams {c['missiles']} (TOW {c['tow']}) by {c['teams']} teams in {c['minutes']:.0f} team-minutes on the ground: {c['rate']:.1f} per 10 min, {c['rate_near']:.1f} per 10 min with an enemy in range")
