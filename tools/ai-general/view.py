# "Right now I see 2 tow teams in buildings that face the wrong way" (Osama 24 Dec 2026, match g96). For each anti-tank team of ours, over its time in a building after 2 min: does it see a real enemy on the ground within its range (from the game's tables, teams.py; until 24 Dec 14:43 it was 700 for all and four unit types only)?
# The rule of SeesFrom() and View() in CommanderWatch.cs: the eye at 80 % of the house's height, ground and houses block, woods after 60 m of them (docs/engine/low-altitude-and-air-sight.md, 3b to 3d). Heights: the game's own baked map
# (bundle mapsettings_assets_mapsettings<map>, 3 m a point), kept in work/llm-general-1222/view/<map>.raw as heights, then ground types; vanilla data, not for the repository. A house destroyed during the match still stands here.
# Tested on 20 matches (22,000 looks): a team that sees none by this rule fired in the next 8 s in 5.9 % of the looks, one that sees some in 9 to 11 %. The last line of a match: the time in the best house of Posts(), or one worth 90 % of it
# usage: view.py RUN...
import array,glob,json,sys,math,functools,re,collections,statistics as st
import teams
from concurrent.futures import ProcessPoolExecutor
# FA_MATCHES: another folder of matches in the same layout (runs/<name>/..., ai-general.jsonl), as live.py writes them for the matches on players' PCs; the height map stays where it is
HOME='/home/sam/tars/work/ba-dev/replicas/codex/work/llm-general-1222/'; W=__import__('os').environ.get('FA_MATCHES',HOME).rstrip('/')+'/'; N,M=4000,2000; A=array.array('f'); A.frombytes(open(HOME+'view/parnu.raw','rb').read()); K=bytes(min(255,max(0,round(x*30))) for x in A[N*M:])
TEAMS={k for k,q in teams.table().items() if q[3]}   # the types that get a post, from the game's tables (teams.py)
def px(x,z):
    i=min(M-1,max(0,int(z/3)))*N+min(N-1,max(0,int(x/3))); return 1000*A[i]-100,K[i]
def ground(x,z,roof): return min([roof]+[h for dx in range(-30,31,6) for dz in range(-30,31,6) for h,k in [px(x+dx,z+dz)] if k!=3])
@functools.lru_cache(None)
def eye(x,z): roof=px(x,z)[0]; g=ground(x,z,roof); return g+(roof-g)*.8
@functools.lru_cache(None)
def sees(x,z,ex,ez):
    d=math.dist((x,z),(ex,ez)); e=eye(x,z); h,k=px(ex,ez); t=eye(ex,ez) if k==3 else h+2; w=0; q=20
    while q<d-(28 if k==3 else 10):
        h,kk=px(x+(ex-x)*q/d,z+(ez-z)*q/d); l=e+(t-e)*q/d
        if kk==2:
            w+=5*(l<h+15)
            if w>60: return False
        elif h>l: return False
        q+=5
    return True
@functools.lru_cache(None)
def fan(x,z):
    """16 directions of View(): (ground in sight, all) within 700, 45 degrees to each side"""
    e=eye(x,z); ray=[]
    for a in range(32):
        c,q=math.cos(a*math.pi/16),math.sin(a*math.pi/16); steep=-1e9; woods=[]; n=ok=0
        for i in range(2,71):
            d=i*10; h,k=px(x+c*d,z+q*d); t=(h+2-e)/d
            if i%2==0 and k not in(2,3,5): n+=1; ok+=t>=steep and sum(e+t*w<top for w,top in woods)<=6
            if k==2: woods.append((d,h+15))
            else: steep=max(steep,(h-e)/d)
        ray.append((ok,n))
    out=[]
    for d in range(16): l=[ray[(2*d+k)%32] for k in range(-4,5)]; out.append(sum(q[0] for q in l)/max(1,sum(q[1] for q in l)))
    return out
def load(run):
    snap={}
    for l in open(W+f'runs/{run}/ai-track.jsonl'):
        try:r=json.loads(l)
        except ValueError: continue   # the last line of a match can be cut off
        if isinstance(r.get('units'),list): snap.setdefault(r['t'],{}).setdefault(r['side'],[]).extend(r['units'])
    return snap
def one(run):
    head=json.loads(open(W+f'runs/{run}/ai-track.jsonl').readline()); assert head['map']=='Parnu',f"{run}: no heights for {head['map']}"
    l=[]; m=[]; snap=load(run); kind=teams.squads(snap)
    for t,s in snap.items():
        if t<120: continue
        foe=[(x[4],x[5]) for x in s.get('Bravo',[]) if x[6]!='aboard' and x[3] not in('Heli','Plane') and x[4]]
        for x in s.get('Alpha',[]):
            if x[8]==9 and x[0] in kind:
                near=[f for f in foe if 40<math.dist(f,x[4:6])<=teams.reach(kind[x[0]])]; (l if teams.team(kind[x[0]]) else m).append((x[0],len(near),sum(sees(*x[4:6],*f) for f in near)))
    def sums(l): near=[r for r in l if r[1]]; n=max(1,len(l)); return len({r[0] for r in l}),len(l)//12,sum(r[2]>0 for r in l)/n,1-len(near)/n,sum(r[2]==0 for r in near)/max(1,len(near))
    return run,*sums(l),sums(m)
def houses(run): return {(x[4],x[5]) for s in load(run).values() for side in s.values() for x in side if x[8]==9}
def best(a):
    """how near is each team to the best house within 300, every 10 s? With the real enemies as known ones, the same for every match. Only houses some squad has used in a match on disk"""
    run,H=a; zone={}; n=top=ninety=good=0
    for l in open(W+f'runs/{run}/ai-track.jsonl'):
        if '"zones"' in l: zone.update({z[0]:z[1:3] for z in json.loads(l)['zones']})
        if len(zone)>3: break
    group={}
    for l in open(W+f'runs/{run}/ai-track.jsonl'):
        if '"groups"' in l:
            try: r=json.loads(l)
            except ValueError: continue
            for g in r['groups']:
                for u in g[6]: group[r['t'],u]=g[1]
    for i,(t,s) in enumerate(sorted(load(run).items())):
        if t<120 or i%2: continue
        foe=[(x[4],x[5]) for x in s.get('Bravo',[]) if x[6]!='aboard' and x[3] not in('Heli','Plane') and x[4]]; T=[x for x in s.get('Alpha',[]) if x[8]!=-1 and x[2] in TEAMS]
        for x in T:
            goal=zone.get(group.get((t,x[0]))); p=(x[4],x[5]); n+=1
            if x[8]!=9 or not goal or not foe: continue
            face=min(foe,key=lambda f:math.dist(f,p)); others=[y[4:6] for y in T if y[0]!=x[0] and y[8]==9]
            def worth(h):
                f=[q for q in foe if math.dist(q,h)<=700]
                if not f and math.dist(h,goal)>800: return 0.
                k=0
                for q in f:
                    k+=sees(*h,*q)
                    if k==4: break
                return .5*fan(*h)[round(math.atan2(face[1]-h[1],face[0]-h[0])*8/math.pi)%16]+k/8-math.dist(h,p)/1500
            l=[worth(h) for h in H if math.dist(h,p)<=300 and not any(math.dist(h,q)<40 for q in others) and not any(math.dist(h,q)<150 for q in foe)]; m=worth(p); b=max([m]+l); good+=1; ninety+=m>0 and m>=.9*b; top+=m/b if b>0 else 0
    return run,100*ninety/max(1,n),100*top/max(1,good),100*good/max(1,n)
def split(run):
    """the same by where the team is: in the place of its last goal, in another house, outside, no goal from the officer yet; and 90 s or more in its place with nobody in range (Virgil's review of g98 and g99). Only with officers"""
    L=open(W+f'runs/{run}/Latest.log',errors='replace').read(); match=re.search(r'match (game-[\w-]+?)[\s\r\n]',L)[1]; zone={}; place={}; goals=collections.defaultdict(list); T=collections.defaultdict(lambda:[0,0,0]); since={}; idle=collections.Counter()
    for l in open(W+f'runs/{run}/ai-track.jsonl'):
        if '"zones"' in l: zone.update({z[0]:z[1:3] for z in json.loads(l)['zones']})
        if len(zone)>3: break
    for l in open(W+'ai-general.jsonl'):
        if match in l and (d:=json.loads(l))['level']=='officer2' and d.get('state') and (c:=zone.get(d['state']['zone']['name'])):
            for q in d['state']['places']: place[d['state']['group'],q['name']]=(c[0]+q['pos'][0],c[1]+q['pos'][1])
    for g,t,rest in re.findall(r'officer (\d+[A-D]) t=(\d+) \([^|]*\| ([^\r\n]*)',L):
        for u,p in re.findall(r'squad (\d+) (?:stays: )?(?:push|hold|anchor|fall_back) ([BT]\d+)',rest):
            if (g,p) in place: goals[int(u)].append((int(t),place[g,p]))
    if not goals: return ''
    for t,s in sorted(load(run).items()):
        if t<120: continue
        foe=[(x[4],x[5]) for x in s.get('Bravo',[]) if x[6]!='aboard' and x[3] not in('Heli','Plane') and x[4]]
        for x in s.get('Alpha',[]):
            if x[2] not in TEAMS or x[8]==-1: continue
            now=[g for g in goals[x[0]] if g[0]<=t]; k='no goal yet' if not now else 'outside' if x[8]!=9 else 'in its place' if math.dist(x[4:6],now[-1][1])<45 else 'another house'
            near=[f for f in foe if 40<math.dist(f,x[4:6])<=teams.reach(x[2])]; q=T[k]; q[0]+=1; q[1]+=x[8]==9 and any(sees(*x[4:6],*f) for f in near); q[2]+=not near
            if k=='in its place' and not near: idle[x[0]]=max(idle[x[0]],t-since.setdefault(x[0],t))
            else: since.pop(x[0],None)
    n=sum(q[0] for q in T.values()); return '   '+'; '.join(f'{k} {100*T[k][0]/n:.0f} % of the time (sees one {100*T[k][1]/T[k][0]:.0f} %, nobody in range {100*T[k][2]/T[k][0]:.0f} %)' for k in('in its place','another house','no goal yet','outside') if T[k][0])+f'; teams 90 s or more in their place with nobody in range: {sum(v>=90 for v in idle.values())}'
if __name__=='__main__':
    with ProcessPoolExecutor(4) as ex: Z=list(ex.map(one,sys.argv[1:]))
    with ProcessPoolExecutor(4) as ex:
        on=[f.split('/')[-2] for f in glob.glob(W+'runs/g*/ai-track.jsonl') if '"map":"Parnu"' in open(f,errors='replace').readline()]; H=set().union(*ex.map(houses,on)); B={r[0]:r[1:] for r in ex.map(best,[(r,H) for r in sys.argv[1:]])}
    for run,count,mins,see,far,none,rest in Z: print(f'{run} anti-tank teams in buildings ({count} teams, {mins} min): see an enemy in range {100*see:.0f} % of the time; nobody in range {100*far:.0f} %; somebody in range, they see none {100*none:.0f} %'); rest[0] and print(f'   the other squads of kind AT, no posts ({rest[0]} squads, {rest[1]} min in buildings): see an enemy in range {100*rest[2]:.0f} %, nobody in range {100*rest[3]:.0f} %'); (q:=split(run)) and print(q); print('   in the best house in reach or one worth 90 %% of it %.0f %% of the time on foot; its house is worth %.0f %% of the best one on average; in a house %.0f %%'%B[run])
    print(f'mean: {100*st.mean(z[3] for z in Z):.0f} %, lowest {100*min(z[3] for z in Z):.0f}, highest {100*max(z[3] for z in Z):.0f}; nobody in range {100*st.mean(z[4] for z in Z):.0f} %; see none {100*st.mean(z[5] for z in Z):.0f} %')
