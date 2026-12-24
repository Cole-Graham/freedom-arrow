# where the anti-tank teams of our side stand (Virgil 24 Dec 2026: judged by whether the units act as a human would, not by the score). At the given seconds, for each team: in a house or not, distance to the nearest enemy ground unit, the
# team's range, is that enemy in sight (the rule of view.py), how many in range and in sight; and how long each team was on foot with its group before its first post. usage: places.py RUN [SECONDS ...]   default 330 680
import sys,re,math,statistics as st
from view import W,TEAMS,load,sees
RANGE={414:800}   # AiFacts.AtRange as the log prints it; the other unit types take the range from their own log line
def main(run,times):
    L=open(W+f'runs/{run}/Latest.log',errors='replace').read(); picks={}
    for u,z,e,r in re.findall(r'anti-tank squad (\d+) takes a \d+ m building (\d+) from its zone, (\d+) from the enemy side \(range (\d+)',L): picks.setdefault(int(u),(int(z),int(e),int(r)))
    snap=load(run); T=sorted(snap); kind={x[0]:x[2] for s in snap.values() for x in s.get('Alpha',[])}; by={}
    for u,(_,_,r) in picks.items():
        if kind.get(u) in TEAMS: by[kind[u]]=r
    for want in times:
        t=min(T,key=lambda q:abs(q-want)); foe=[(x[4],x[5]) for x in snap[t].get('Bravo',[]) if x[6]!='aboard' and x[3] not in('Heli','Plane') and x[4]]; rows=[]
        for x in snap[t].get('Alpha',[]):
            if x[2] not in TEAMS: continue
            if x[8]==-1: rows.append((9e9,f'  {x[0]}: in its ride')); continue
            p=x[4:6]; r=picks[x[0]][2] if x[0] in picks else by.get(x[2],RANGE.get(x[2],700)); seen=sum(sees(*p,*q) for q in foe if 40<math.dist(q,p)<=r); f=min(foe,key=lambda q:math.dist(q,p),default=None); d=math.dist(f,p) if f else None
            place={9:'in a house',2:'in the woods',3:'at a house, not in it'}.get(x[8],'in the open'); rows.append((d or 9e9,f"  {x[0]}: {place}, nearest enemy {d:.0f}, range {r}, "+('OUT OF RANGE' if d>r else 'in sight' if sees(*p,*f) else 'in range, not in sight')+f', {seen} enemies in range and in sight'+(f' ({x[7]})' if x[7] else '') if f else f'  {x[0]}: {place}, no enemy on the map'))
        print(f'{run} at {t} s, {len(rows)} teams:'); print('\n'.join(q for _,q in sorted(rows)))
    first={}; post={}
    for t in T:
        for x in snap[t].get('Alpha',[]):
            if x[2] in TEAMS and x[8]!=-1: first.setdefault(x[0],t); x[6].startswith('watch') and post.setdefault(x[0],t)
    wait={u:post[u]-first[u] for u in post}; ours={u:p for u,p in picks.items() if u in first}
    print(f'{run} first posts: {len(post)} of {len(first)} teams on foot; with their group before it: median {st.median(wait.values()) if wait else "-"} s, longest {max(wait.values(),default="-")} s; without a post, seconds on foot:',{u:max(t for t in T if any(x[0]==u for x in snap[t].get('Alpha',[])))-first[u] for u in first if u not in post})
    print(f'{run} first posts out of reach of the enemy\'s side: {sum(e>r for _,e,r in ours.values())} of {len(ours)}')
if __name__=='__main__': main(sys.argv[1],[int(a) for a in sys.argv[2:]] or [330,680])
