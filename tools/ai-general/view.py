# "Right now I see 2 tow teams in buildings that face the wrong way" (Osama 24 Dec 2026). For each anti-tank team of ours, over its time in a building after 3 min: the share of the ground within its range that it sees towards the nearest
# real enemy on the ground, 45 degrees to each side; the share of the time under 20 %; what the best house within 300 would see. The same rule as View() in CommanderWatch.cs: eye at 80 % of the house's height, ground and houses block, woods
# after 60 m of them. The heights are the game's own baked map (bundle mapsettings_assets_mapsettings<map>, 3 m a point), kept in work/llm-general-1222/view/<map>.raw: heights, then ground types; vanilla data, not for the repository.
# Tested on 19 matches: in the first 5 min, with one vehicle in range, teams fired in 27 % of the samples where it says "seen" and 6 % where not. A house destroyed during the match still stands here. usage: view.py RUN...
import glob,array,json,sys,re,math,collections,functools,statistics as st
W='/home/sam/tars/work/ba-dev/replicas/codex/work/llm-general-1222/'; N,M=4000,2000; A=array.array('f'); A.frombytes(open(W+'view/parnu.raw','rb').read()); K=bytes(min(255,max(0,round(x*30))) for x in A[N*M:])
def px(x,z):
    i=min(M-1,max(0,int(z/3)))*N+min(N-1,max(0,int(x/3))); return 1000*A[i]-100,K[i]
def ground(x,z,roof): return min([roof]+[h for dx in range(-30,31,6) for dz in range(-30,31,6) for h,k in [px(x+dx,z+dz)] if k!=3])
from concurrent.futures import ProcessPoolExecutor
@functools.lru_cache(None)
def rays(x,z):
    """64 directions, every 20 m to 900: is a man or vehicle there in sight; None on water, houses and woods. The game's rule: ground and houses block, woods after 60 m of them; the eye at 80 % of the house's height"""
    roof,k=px(x,z); g=ground(x,z,roof); e=g+(roof-g)*.8; out=[]
    for a in range(64):
        c,s=math.cos(a*math.pi/32),math.sin(a*math.pi/32); L=[]; steep=-1e9; pts=[]
        for i in range(2,91):
            d=i*10; h,kk=px(x+c*d,z+s*d); t=(h+2-e)/d
            if i%2==0:
                if kk in(2,3,5): L.append(None)
                else:
                    ok=t>=steep-1e-6
                    if ok and pts: ok=sum(10 for q,hh in pts if e+t*q<hh+15)<=60
                    L.append(ok)
            if kk==2: pts.append((d,h))
            else: steep=max(steep,(h-e)/d)
        out.append(L)
    return out,roof-g
def share(x,z,fx,fz,rng):
    t=math.atan2(fz-z,fx-x)*32/math.pi; R,_=rays(x,z); s=n=0; m=int(rng//20)
    for j in range(-8,9,2):
        for ok in R[int(round(t+j))%64][:m]:
            if ok is not None: n+=1; s+=ok
    return s/n if n else 0.
def load(run):
    L=open(W+f'runs/{run}/Latest.log',errors='replace').read(); m=re.search(r'match (game-\S+?)[\s\r\n]',L); m=m and m[1]; snap={}
    for l in open(W+f'runs/{run}/ai-track.jsonl'):
        try:r=json.loads(l)
        except: continue
        if isinstance(r.get('units'),list): snap.setdefault(r['t'],{}).setdefault(r['side'],[]).extend(r['units'])
    return snap
def one(a):
    run,teams,houses=a; snap=load(run); T=collections.defaultdict(list); H=[]
    for t,s in sorted(snap.items()):
        if t<180: continue
        foe=[(x[4],x[5]) for x in s.get('Bravo',[]) if x[6]!='aboard' and x[3] not in('Heli','Plane','Fighter','Bomber','Air','Jet') and (x[4] or x[5])]
        car=[(x[4],x[5]) for x in s.get('Bravo',[]) if x[6]!='aboard' and x[3] in('Armor','Ifv','Transport')]
        for x in s.get('Alpha',[]):
            if x[2] not in teams or x[8]!=9 or not foe: continue
            p=(x[4],x[5]); f=min(foe,key=lambda q:math.dist(q,p)); v=share(*p,*f,700.); T[x[0]].append((t,v,rays(*p)[1],math.dist(f,p)))
            if len(T[x[0]])%6==1:
                near=[h for h in houses if math.dist(h,p)<=300]; H.append((v,max([v]+[share(*h,*f,700.) for h in near])))
    q=[y for l in T.values() for y in l]
    if not q: return run,None
    return run,dict(teams=len(T),n=len(q),mean=sum(y[1] for y in q)/len(q),blind=sum(y[1]<.2 for y in q)/len(q),low=sum(y[2]<8 for y in q)/len(q),far=sum(y[3]>700 for y in q)/len(q),best=sum(h[1] for h in H)/len(H),could=sum(h[0]<.2 and h[1]>=.35 for h in H)/max(1,sum(h[0]<.2 for h in H)),under70=sum(h[0]<.7*h[1] for h in H)/len(H))
if __name__=='__main__':
    runs=sys.argv[1:]; ids=collections.Counter(); 
    for l in open(W+'ai-general.jsonl'):
        if '"anti-tank team"' in l:
            d=json.loads(l)
            for q in (d.get('state') or {}).get('squads',[]):
                if q.get('kind')=='anti-tank team': ids[(d['match'],q['squad'])]+=1
    # the unit types of the teams, from the matches that have officers; every house a squad was seen in, all matches of the map on disk
    types=collections.Counter(); names={}; houses=set()
    for run in sorted(set(runs)|{f.split('/')[-2] for f in glob.glob(W+'runs/g*/ai-track.jsonl') if '"map":"Parnu"' in open(f,errors='replace').readline()}):
        L=open(W+f'runs/{run}/Latest.log',errors='replace').read(); m=re.search(r'match (game-\S+?)[\s\r\n]',L)
        for t,s in load(run).items():
            for side in s.values():
                for x in side:
                    if x[8]==9: houses.add((x[4],x[5]))
            for x in s.get('Alpha',[]):
                if m and (m[1],x[0]) in ids: types[x[2]]+=1
    teams=set(types)-{0}
    with ProcessPoolExecutor(4) as ex:
        Z=[]
        for run,r in ex.map(one,[(r,teams,houses) for r in runs]):
            if r: Z.append(r); print(f"{run}: {r['teams']} teams, {r['n']*5//60} team-minutes in buildings; sees on average {100*r['mean']:.0f} %; under 20 %: {100*r['blind']:.0f} % of the time; house under 8 high {100*r['low']:.0f} %; nearest enemy over 700 away {100*r['far']:.0f} %; best house within 300 would see {100*r['best']:.0f} %; under 70 % of that one {100*r['under70']:.0f} %; of the blind time a house with 35 % or more was near {100*r['could']:.0f} %")
    print('MEAN',{k:round(st.mean(r[k] for r in Z),2) for k in Z[0]})
