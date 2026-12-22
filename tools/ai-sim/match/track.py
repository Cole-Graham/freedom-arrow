#!/home/sam/tars/work/ba-dev/replicas/codex/.venv/bin/python
"""track.py MATCHLOG SHOTS OUTDIR [--track AITRACK] : follow one offline AI match from its data (unit snapshots every 5 s + shots and hits).
Prints how units died (alone, outnumbered, together), who killed them, and a minute-by-minute story; writes map frames (PNG)."""
import sys,json,re,collections,os,math
import numpy as np
from PIL import Image,ImageDraw
R='/home/sam/tars/work/ba-dev/replicas/codex/work/ai-sim-1222'
U={u['Id']:u for u in (lambda j:j if isinstance(j,list) else next(iter(j.values())))(json.load(open(R+'/tables/Units.json')))}
ml,shots,out=sys.argv[1:4]; os.makedirs(out,exist_ok=True)
S=[] # (t,{e:(side,id,x,z,hp)})
for l in open(ml):
    if not l.startswith('S '): continue
    p=l.split(); d={}
    for q in p[2:]:
        a=q.split(':')
        if len(a)<6: continue
        if float(a[5])<=0: continue   # -1 = no health component: a wreck
        d[int(a[0])]=('B' if a[1]=='E' else 'A',int(a[2]),int(a[3]),int(a[4]),float(a[5]))
    S.append((int(p[1]),d))
S=[s for s in S if s[1]]; T0=S[0][0]
hits=[];sh=[]
for l in open(shots):
    try:j=json.loads(l)
    except Exception:continue
    if j['kind']=='shot':sh.append((j['t'],j['data']))
    elif j['kind']=='hit':hits.append((j['t'],j['data']))
def role(i): return (U.get(i) or {}).get('Role',0)
def cost(i): return (U.get(i) or {}).get('Cost',0) or 0
def nm(i): return ((U.get(i) or {}).get('Name') or str(i))[:26]
def grp(i):
    r=role(i)
    return 'tank' if r==11 else 'ifv' if r==10 else 'apc' if r in(12,13) else 'truck' if r==14 else 'aa' if r in(15,16) else 'inf' if 30<=r<40 else 'heli' if 70<=r<80 else 'arty' if 130<=r<=133 else 'plane' if 160<=r<170 else 'other%d'%r
GROUND={'tank','ifv','apc','inf','other20','other21'}
born={};last={};first={}
for t,d in S:
    for e,v in d.items(): first.setdefault(e,(t,v)); last[e]=(t,v)
tend=S[-1][0]; byt=dict(S)
lasthit={}
for t,h in hits:
    tg=h.get('target') or {}
    lasthit.setdefault(tg.get('e'),[]).append((t,h))
dead=[]
for e,(t,v) in last.items():
    if t>=tend-5 or cost(v[1])<=0: continue
    g=grp(v[1]); d=byt[t]
    own=sum(cost(o[1]) for k,o in d.items() if k!=e and o[0]==v[0] and grp(o[1]) in GROUND and math.hypot(o[2]-v[2],o[3]-v[3])<500)
    en=sum(cost(o[1]) for k,o in d.items() if o[0]!=v[0] and grp(o[1]) in GROUND and math.hypot(o[2]-v[2],o[3]-v[3])<900)
    dead.append(dict(e=e,t=t-T0,side=v[0],id=v[1],g=g,own=own+cost(v[1]),en=en,x=v[2],z=v[3],life=t-first[e][0],hit=bool(lasthit.get(e))))
gd=[d for d in dead if d['g'] in GROUND and d['hit']]
print(f"{(tend-T0)} s of battle, units seen {len(first)}, ground fighters lost to fire {len(gd)}, others gone {len(dead)-len(gd)}")
n=len(gd) or 1
print(f"  died alone (under 150 points of friends within 500): {sum(d['own']-cost(d['id'])<150 for d in gd)/n:.0%}")
print(f"  died locally outnumbered (enemy ground value within 900 > 1.3x own within 500): {sum(d['en']>1.3*d['own'] for d in gd)/n:.0%}")
print(f"  median life {sorted(d['life'] for d in gd)[n//2]} s; lost value A {sum(cost(d['id']) for d in gd if d['side']=='A')} B {sum(cost(d['id']) for d in gd if d['side']=='B')}")
c=collections.Counter()
for d in gd: c[d['g']]+=1
print('  by type',dict(c))
kill=collections.Counter()
sbyammo={}
for t,s in sh: sbyammo.setdefault(s['ammo'],s['shooter'])
for d in gd: h=lasthit[d['e']][-1][1]; s=sbyammo.get(h['ammo']); kill[(grp(s['id']) if s else '?')+' '+h['ammo'][:34]]+=1
print('  last hit by',kill.most_common(12))
# movement: share of ground fighters standing still / spread of a side
for m in range(0,(tend-T0)//60+1):
    seg=[(t,d) for t,d in S if m*60<=t-T0<m*60+60]
    if not seg: continue
    t,d=seg[-1]; line=f"  min {m+1}:"
    for side in 'AB':
        g=[v for v in d.values() if v[0]==side and grp(v[1]) in GROUND and cost(v[1])>0]
        val=sum(cost(v[1]) for v in g); near=[sum(cost(o[1]) for o in g if math.hypot(o[2]-v[2],o[3]-v[3])<400) for v in g]
        L=[x for x in gd if x['side']==side and m*60<=x['t']<m*60+60]
        line+=f"  {side} {len(g)} fighters worth {val}, mean value within 400: {int(np.mean(near)) if near else 0}, lost {len(L)} ({sum(cost(x['id']) for x in L)})"
    print(line)
# map frames
xs=[v[2] for _,d in S for v in d.values() if grp(v[1]) in GROUND];zs=[v[3] for _,d in S for v in d.values() if grp(v[1]) in GROUND]
ZT=[]
try: ZT=[j for j in map(json.loads,open(os.path.join(os.path.dirname(ml),'ai-track.jsonl'))) if 'zones' in j]
except Exception: pass
x0,x1,z0,z1=min(xs)-200,max(xs)+200,min(zs)-200,max(zs)+200;W=900;k=W/(max(x1-x0,z1-z0))
P=lambda x,z:((x-x0)*k,(z1-z)*k)
frames=[]
for m in range(0,(tend-T0)//30+1):
    seg=[(t,d) for t,d in S if m*30<=t-T0<m*30+30]
    if not seg: continue
    im=Image.new('RGB',(int((x1-x0)*k),int((z1-z0)*k)),(24,28,24));dr=ImageDraw.Draw(im)
    for z in (min(ZT,key=lambda j:abs(j['t']-(m*30+30)))['zones'] if ZT else []):
        x,y=P(z[1],z[2]);r=220*k;c={'Alpha':(40,80,150),'Bravo':(150,50,40)}.get(z[4],(90,90,90));dr.ellipse([x-r,y-r,x+r,y+r],outline=c,width=3);dr.text((x-12,y-6),z[0][:4]+' '+str(z[3]),fill=(200,200,200))
    for e in seg[-1][1]:
        tr=[P(d[e][2],d[e][3]) for t,d in seg if e in d]; v=seg[-1][1][e]
        if grp(v[1])=='plane' or cost(v[1])<=0: continue
        col=(90,160,255) if v[0]=='A' else (255,100,80)
        if len(tr)>1: dr.line(tr,fill=tuple(c//2 for c in col))
        x,y=tr[-1];g=grp(v[1]);r={'tank':5,'ifv':4,'apc':3,'inf':2,'aa':4,'arty':4}.get(g,3)
        (dr.rectangle if g in('tank','ifv','apc') else dr.ellipse)([x-r,y-r,x+r,y+r],fill=col if g not in('aa','arty','truck') else None,outline=col)
    for x in gd:
        if m*30<=x['t']<m*30+30: a,b=P(x['x'],x['z']);dr.line([a-5,b-5,a+5,b+5],fill=(255,255,0));dr.line([a-5,b+5,a+5,b-5],fill=(255,255,0))
    dr.text((8,8),f"{m*30+30} s",fill=(255,255,255)); frames.append(im)
for i in range(0,len(frames),6):
    f=frames[i:i+6];w,h=f[0].size;sh_=Image.new('RGB',(w*3,h*2))
    for j,g in enumerate(f): sh_.paste(g,((j%3)*w,(j//3)*h))
    sh_.resize((w*3*2//3,h*2*2//3)).save(f"{out}/map{i//6+1}.png")
# --- with the Commander's own track file (ai-track.jsonl next to the match log): why each unit was where it was ---
at_=os.path.join(os.path.dirname(ml),'ai-track.jsonl')
if os.path.exists(at_):
    J=[json.loads(l) for l in open(at_) if l.strip().endswith('}')]
    B=[j for j in J if 'bot' in j]; Zs=[j for j in J if 'zones' in j]
    info={}   # entity hash -> list of (t,bot,uid,role,flag,note)
    for j in B:
        for u in j['units']: info.setdefault(u[1],[]).append((j['t'],j['bot'],u[0],u[3],u[6],u[7],u[4],u[5],j['zone']))
    off=T0-0
    print('\nlosses by what the unit was doing (fighters):')
    c=collections.Counter();cv=collections.Counter();rl=collections.Counter()
    for d in gd:
        i=info.get(d['e']);k='?'
        if i: x=i[-1];k=f"{x[4] or 'not in a wave'}/{x[5] or '-'}";rl[x[3]+' '+k]+=1
        d['doing']=k;c[k]+=1;cv[k]+=cost(d['id'])
    for k,n in c.most_common(12): print(f"  {n:3} worth {cv[k]:5}  {k}   outnumbered {sum(d['doing']==k and d['en']>1.3*d['own'] for d in gd)}")
    print('  top role+state:',rl.most_common(10))
    print('\ntime share per unit state (fighters, all samples):')
    s=collections.Counter()
    for j in B:
        for u in j['units']:
            if u[3] in('Armor','Ifv','Inf','AT','Recon'): s[f"{u[3]} {u[6] or 'waiting'}"]+=1
    tot=collections.Counter()
    for k,v in s.items(): tot[k.split()[0]]+=v
    for r in tot: print('  ',r,', '.join(f"{k.split()[1]} {v/tot[r]:.0%}" for k,v in s.most_common() if k.split()[0]==r))
    # standing around: fighters that moved < 40 in 60 s while not in a wave, hold or repair
    still=collections.Counter();n=0
    for h,l in info.items():
        for a in range(0,len(l)-12,12):
            x,y=l[a],l[a+12]
            if x[3] in('Armor','Ifv','AT') : n+=1; still[(math.hypot(x[6]-y[6],x[7]-y[7])<40 and (y[4] or 'waiting')+'/'+(y[5] or '-')) or 'moving']+=1
    print('  vehicles, minute samples:',{k:f'{v/max(1,n):.0%}' for k,v in still.most_common(8)})
    print('\nzones held over time (A/B points):')
    for j in Zs[::12]: print(f"  {j['t']:4} s  A {sum(z[3] for z in j['zones'] if z[4]=='Alpha')} B {sum(z[3] for z in j['zones'] if z[4]=='Bravo')}  "+' '.join(f"{z[0][:3]}:{(z[4] or '-')[0]}" for z in j['zones']))
    print('\nwhat each group did:')
    last={}
    for j in B:
        k=(j['zone'],re.sub(r'\d+','#',j['state']).split(' against')[0])
        if last.get(j['bot'])!=k: last[j['bot']]=k;print(f"  {j['t']:4} s bot {j['bot']:2} {j['side'][0]} {j['zone']}: {j['state']} [{j['why']}] money {j['money']} units {len(j['units'])} known enemy {j['known']}")
