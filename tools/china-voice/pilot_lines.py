# The Chinese pilot on the ground after bailing out, and the airdrop lines of the transports (Osama 31 Dec 2026: "we need a couple lines for the Chinese pilot right now it uses russian"; lines by Virgil, V715). Voice Kang, firm, nothing whispered.
# Every clip is checked word for word (gen_checked.py). Selection, Move and Panicked first; stops with 150 characters left. From work/china-voices: .venv/bin/python pilot/gen.py [--count]
import sys,re,json,collections
C='--count' in sys.argv;sys.path[:0]=['roc'];import full as F
from concurrent.futures import ThreadPoolExecutor
G=F.G;G.OUT='pilot/out';G.CACHE='pilot/cache';G.TAKES=3;ST='pilot/stt.json';import os;os.makedirs(G.CACHE,exist_ok=True);G.stt_done=json.load(open(ST)) if os.path.exists(ST) else {}
T={'Selection':'firm,firm,firm,alert,firm,determined','Move':'firm,alert,firm,firm,urgent','Attack':'firm,determined,urgent','Board':'urgent,firm,firm','Garrison':'firm,firm','Hurt':'strained,strained','Panicked':'urgent,urgent,shouting,strained','AmmoOut':'tense,urgent,urgent','EnemyDestroyed':'firm,firm,firm','AirDrop':'firm,firm,commanding'}
HOT={'Hurt','Panicked','AmmoOut','Attack'};L=collections.OrderedDict();t=None
for l in open('/home/sam/linuxai/scratch/ba-pilot-1231/LINES-CN-DOWNED-PILOT-DRAFT1.txt',encoding='utf-8'):
    if m:=re.match(r'(Pilot|Plane/Regular)/(\w+)\s*$',l):t=m[1]+'/'+m[2];L[t]=[]
    elif (m:=re.match(r'\s+(\d\d)\s+(\S+)\s+\(',l)) and t:L[t].append(m[2])
F.J.clear()
for t in sorted(L,key=lambda q:(['Pilot/Selection','Pilot/Move','Pilot/Panicked']+[q]).index(q)):
    n=t.split('/')[-1]
    for i,z in enumerate(L[t]):
        tag=f"[{T[n].split(',')[i]}]";safe='[urgent]' if n in HOT else '[firm]';F.J.append(dict(path=f'{t}/{i+1:02d}.mp3',voice='Kang',text=f'{tag} {z}',plain=f'{safe} {z}',zh=z,tag=tag,safe=safe,loud=n in HOT))
F.BYEAR=lambda s:s
def level(src,dst):F.loc.lu=-16.0;F.level(src,dst)      # the China sets are all at -16
G.level=level
print('clips',len(F.J),'| spoken characters',sum(len(j['zh']) for j in F.J),'with tags',sum(len(j['text']) for j in F.J),'| left this month before',F.left(),flush=True)
if C:raise SystemExit
with ThreadPoolExecutor(2) as ex:R=list(ex.map(F.one,F.J))
json.dump(R,open('pilot/results.json','w'),ensure_ascii=False,indent=0);json.dump(G.stt_done,open(ST,'w'),ensure_ascii=False,indent=0)
F.seen[0]=0;print(collections.Counter(r['status'] for r in R),'| left after',F.left())
for r in R:
    if r['status'] in('FAIL','ERROR','WAITS') or len(r.get('tries') or [])>1:print(r['status'],r['path'],r['zh'],r.get('why',''),r.get('tries'))
