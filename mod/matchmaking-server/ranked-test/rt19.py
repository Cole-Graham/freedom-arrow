# A DLC report ends with the session that made it (TARS #929, 1 Jan 2027: return.py): a player who told his DLC on one build and comes back on a build that does not tell is no host of a DLC map. And /health names the list that is in memory. About 40 s.
# The hub under test needs a list whose 1v1 pool has Kadaga with "dlc" (maps.json of 1.0.1 or later), a fresh start, and RT_MAPS = the file it reads, if the list in memory shall be compared with it.
import sys,os,time,json,hashlib,urllib.request;sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from collections import Counter
from rt_client import C
B=os.environ.get('RT_BASE','http://127.0.0.1:8653/hubs/test/hubs');P=os.environ.get('RT_MAPS');bad=[];N=32
def ok(what,c):
    print(('ok   ' if c else 'FAIL ')+what,flush=True);c or bad.append(what)
def client(i,ver,group,dlc=None):
    sid=f'7656119927{i:07d}';q=C(B,sid,f'p{i}',group,False);q.ws.settimeout(None)
    assert q.call('HelloKeyed',sid,q.name,group,'0.10.31','FA '+ver,'k')=={'ok':True}
    if dlc is not None:assert q.call('SetDlc',dlc) is None
    return q
def pairs(first,ver,tells,second=None):
    """N pairs, each with a build of its own, so that the two find each other: on how many maps, and who hosts Kadaga"""
    l=[(client(i,ver,f'g{i}',tells),client(i+2000,ver,f'g{i}',second)) for i in range(first,first+N)]
    for p in l:
        for u in p:assert not u.call('FindMatch','r1v1'),'search refused'
    end=time.time()+25
    while time.time()<end and not all(u.got('MatchFound') for p in l for u in p):time.sleep(.1)
    n=Counter()
    for p,q in l:
        a,z=(u.got('MatchFound')[-1][0] for u in(p,q));assert a['lobbyId']==z['lobbyId'] and a['host']==z['host'] and a['team']+z['team']==1;n[a['scenario']]+=1
        if a['scenario'].startswith('Kadaga'):n['host first' if a['host']==p.steam else 'host second']+=1
        p.ws.close();q.ws.close()
    return n
def tell(first):      # N players say "I have DLC 2" on 1.0.1 and are gone
    for i in range(first,first+N):client(i,'1.0.1','new',[2]).ws.close()
K='Kadaga Military Base'
try:root=B.split('/hubs')[0];m=json.load(urllib.request.urlopen(root+'/health',timeout=5)).get('maps')
except Exception as e:m=repr(e)
ok(f'/health names the list in memory: {m}',isinstance(m,dict) and len(m.get('sha256',''))==64 and m['maps']>0 and m['dlc']>0 and (not P or m['sha256']==hashlib.sha256(open(P,'rb').read()).hexdigest()))
tell(1);n=pairs(1,'1.0.0d',None);ok(f'back within 15 s on 1.0.0d, which does not tell: never Kadaga {dict(n)}',sum(v for k,v in n.items() if 'host' not in k)==N and not n[K])
tell(100);n=pairs(100,'1.0.1',[]);ok(f'back on 1.0.1 without the DLC: never Kadaga {dict(n)}',not n[K])
tell(200);time.sleep(17);n=pairs(200,'0.9.15',None);ok(f'back after he was forgotten, on 0.9.15: never Kadaga {dict(n)}',not n[K])
n=pairs(400,'1.0.1',[],[2]);ok(f'who tells now still hosts it, and only he {dict(n)}',n[K]>0 and n['host second']==n[K])
p=client(900,'1.0.1','x',[2]);q=C(B,p.steam,p.name,'x',False);assert q.call('HelloKeyed',p.steam,p.name,'x','0.10.31','FA 1.0.1','k')=={'ok':True};q.call('SetDlc',[2]);z=client(901,'1.0.1','x',[])
seen=set()
for _ in range(1):
    for u in(q,z):u.call('FindMatch','r1v1')
    end=time.time()+15
    while time.time()<end and not (q.got('MatchFound') and z.got('MatchFound')):time.sleep(.1)
ok('the same player on a new line, told again: a match is found',bool(q.got('MatchFound') and z.got('MatchFound')))
print('ALL OK' if not bad else f'{len(bad)} FAILED: {bad}')
