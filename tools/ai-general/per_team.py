# one line per anti-tank squad of our side, for the comparison of matches (Virgil 24 Dec 2026): wait before the first post, every post given with its view and distance to the enemy's side, posts taken again within 30 s of being sent to the group ("the old
# dance"), and the place at 330 s and 680 s with the nearest enemy, in range or not, enemies in range and in sight. usage: per_team.py RUN...
import sys,re,math
import teams
from view import W,load,sees
def main(g):
    s=load(g); T=sorted(s); K=teams.squads(s); L=open(W+f'runs/{g}/Latest.log',errors='replace').read(); first={}; post={}; last={}; ev={}
    for t in T:
        for x in s[t].get('Alpha',[]):
            if x[0] in K:
                last[x[0]]=t
                if x[8]!=-1: first.setdefault(x[0],t); (x[6].startswith('watch') or x[7]=='Watch') and post.setdefault(x[0],t)
    for h,m,z,u,rest in re.findall(r'\[(\d+):(\d+):([\d.]+)\][^\r\n]*?anti-tank squad (\d+) ([^\r\n]*)',L):
        c=int(h)*3600+int(m)*60+float(z); e=ev.setdefault(int(u),[])
        if q:=re.match(r'takes a \d+ m building \d+ from its zone, (\d+) from the enemy side \(range \d+, sees (\d+) %',rest): e.append((c,'post',f'sees {q[2]} %, enemy side {q[1]}'+(' OUT OF RANGE' if int(q[1])>teams.reach(K.get(int(u),0)) else '')))
        elif q:=re.search(r'goes \d+ on to .*?sees (\d+) %',rest): e.append((c,'moves on',f'sees {q[1]} %'))
        elif 'back to its group' in rest: e.append((c,'to its group',''))
        elif 'does not get in' in rest: e.append((c,'no way in',''))
    def at(u,want):
        t=min(T,key=lambda q:abs(q-want)); foe=[x[4:6] for x in s[t].get('Bravo',[]) if x[6]!='aboard' and x[3] not in('Heli','Plane') and x[4]]; r=teams.reach(K[u])
        for x in s[t].get('Alpha',[]):
            if x[0]==u:
                if x[8]==-1 or not foe: return 'in its ride' if x[8]==-1 else 'no enemy'
                d=min(math.dist(x[4:6],f) for f in foe); return {9:'house',2:'woods',3:'outside a house'}.get(x[8],'open')+f', enemy {d:.0f}, '+('in range' if d<=r else 'OUT')+f', sees {sum(sees(*x[4:6],*f) for f in foe if 40<math.dist(x[4:6],f)<=r)}'
        return 'not there yet' if t<first.get(u,1e9) else 'gone'
    back=0; print(f'== {g}')
    for u in sorted(K,key=lambda u:(not teams.team(K[u]),first.get(u,9e9))):
        e=ev.get(u,[]); again=sum(b[1]=='post' and a[1]=='to its group' and b[0]-a[0]<30 for a,b in zip(e,e[1:])); back+=again
        print(f"{u} {teams.name(K[u]).strip()} (range {teams.reach(K[u]):g}{'' if teams.team(K[u]) else ', no team'}): on foot {first.get(u)}-{last[u]}, waited {post[u]-first[u] if u in post else '-'} | "+('; '.join(f'{k} {v}'.strip() for _,k,v in e) or 'no post')+(f' | AGAIN {again}' if again else '')+f' | 330: {at(u,330)} | 680: {at(u,680)}')
    A=[u for u in K if teams.team(K[u])]
    for w in(330,680): a=[at(u,w) for u in A]; f=[q for q in a if 'enemy' in q]; print(f"{g} at {w} s: {len(f)} teams on foot, {sum('in range' in q for q in f)} in range, {sum(not q.endswith('sees 0') for q in f)} see one, {sum(q.startswith('house') for q in f)} in a house")
    print(f"{g} posts under 20 %: {sum(k in('post','moves on') and int(v.split()[1])<20 for u in A for _,k,v in ev.get(u,[]))} of {sum(k in('post','moves on') for u in A for _,k,v in ev.get(u,[]))}; a post again within 30 s of being sent to the group: {back}")
for g in sys.argv[1:]: main(g)
