# DLC maps in ranked (Lateralus 1 Jan 2027): only a player with the map's DLC hosts it, a map nobody can host is not drawn, the host sits in the first team. About 2 minutes.
# The hub under test needs RT_MAPS as its FAQUEUE_MAPS: this file writes it (1v1: Dead Center + Kadaga, DLC 2; 2v2: Coal Mountain, DLC 3; 3v3 + 4v4 as they are), then waits for the hub to read it.
import sys,os,time,json;sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from rt_client import C
B=os.environ.get('RT_BASE','http://127.0.0.1:8653/hubs/test/hubs');P=os.environ['RT_MAPS'];bad=[];n=0
row=lambda size,base,*dlc:dict(name=f'[FA] [{size}] {base} 0.1',size=size,base=base,ranked=True,skirmish=False,**({'dlc':list(dlc)} if dlc else {}))
json.dump(dict(version=1,maps=[row('1v1','Dead Center'),row('1v1','Kadaga Military Base',2),row('2v2','Coal Mountain',3),row('3v3','Dam'),row('4v4','Airport')]),open(P,'w'))
def ok(what,c):
    print(('ok   ' if c else 'FAIL ')+what,flush=True);c or bad.append(what)
def new(dlc=None):
    global n;n+=1;c=C(B,f'765611992710{n:05d}',f'Dlc{n}');dlc is None or c.call('SetDlc',dlc);return c
def match(ps,mode,wait=6):
    for p in ps:
        r=p.call('FindMatch',mode)
        if isinstance(r,dict) and r.get('error'):print('  search refused:',r)
    end=time.time()+wait
    while time.time()<end and not all(p.got('MatchFound') for p in ps):time.sleep(.2)
    m=[p.got('MatchFound')[-1][0] for p in ps if p.got('MatchFound')];assert len(m)==len(ps),f'{len(m)} of {len(ps)} found a match';return m
if os.environ.get('RT_WAIT','1')=='1':time.sleep(62)
new();r=new().call('GetRanked')['pools'];ok('the hub has this list',sorted(r['1v1'])==['Dead Center','Kadaga Military Base'] and r['2v2']==['Coal Mountain'])
s=[match([new(),new([])],'r1v1')[0]['scenario'] for _ in range(10)];ok(f'nobody has the DLC or tells: never Kadaga {set(s)}',set(s)=={'Dead Center'})
for name,who in(('the second',1),('the first',0)):
    seen=set();right=True
    for _ in range(12):
        ps=[new([3]),new()];ps[who].call('SetDlc',[2,3]);m=match(ps,'r1v1');k=m[0]['scenario'];seen.add(k);host=m[0]['host'];right&=m[0]['host']==m[1]['host'] and {x['team'] for x in m}=={0,1} and next(x['team'] for p,x in zip(ps,m) if p.steam==host)==0
        if k=='Kadaga Military Base':right&=host==ps[who].steam
    ok(f'{name} has it: both maps come {sorted(seen)}, on Kadaga he is the host, in the first team',right and len(seen)==2)
ps=[new(),new([2]),new([2,3]),new()];m=match(ps,'rteam',40);ok('2v2, one of four has DLC 3: he is the host of Coal Mountain, in the first team',all(x['scenario']=='Coal Mountain' and x['host']==ps[2].steam for x in m) and m[2]['team']==0 and sorted(x['team'] for x in m)==[0,0,1,1])
ps=[new() for _ in range(4)];m=match(ps,'rteam',40);ok('2v2, nobody can host any map of the pool: a match all the same',m[0]['scenario']=='Coal Mountain')
ok('bad calls',new().call('SetDlc',None) is None and new().call('SetDlc',[-1,5000]) is None)
print('ALL OK' if not bad else f'{len(bad)} FAILED: {bad}')
