# Ranked lobbies are for the players of the match (Lateralus 28 Dec 2026): no one else gets the lobby's address from the hub, an ordinary lobby stays open.
import sys,os,time;sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from rt_client import C
B=os.environ.get('RT_BASE','http://127.0.0.1:8653/hubs/test/hubs');LOG=os.environ.get('RT_LOG')
ok=True
def check(c,msg):
    global ok;ok&=bool(c);print(('PASS ' if c else 'FAIL ')+msg)
INV={'ip':'10.0.0.1','port':1,'proxyPort':2,'instanceId':3,'password':'pw','md5':'','lobbyType':2}
A=[C(B,f'76561199250{i:05d}',f'Door{i}') for i in range(2)];X=C(B,'76561199250000009','Outsider')
for p in A:p.call('FindMatch','r1v1')
time.sleep(3);m=A[0].got('MatchFound')[-1][0];lid=m['lobbyId'];h=next(p for p in A if p.steam==m['host']);g=next(p for p in A if p is not h)
r=g.call('GetRanked');check(set(r['match'].get('players',[]))=={p.steam for p in A},f"GetRanked names the players of the match: {r['match'].get('players')}")
h.call('ReportGameLobby',lid,{'scenario':m['scenarioName'],'invite':INV})
check('not_watchable' in str(X.call('WatchLobby',lid,'b1')),'an outsider cannot watch it');check('not_available' in str(X.call('JoinLobby',lid)),'nor join it by its id')
check('not_available' in str(X.call('JoinOpenLobby',lid)),'nor take a slot');check(not X.got('JoinGameServer'),'the outsider got no address')
check(lid not in str(X.call('GetLobbyList','r1v1','b1')),'it is not in the list')
check(isinstance(g.call('JoinLobby',lid),list) and g.got('JoinGameServer'),'the opponent joins and gets the address')
h.call('OpenExistingLobby','1v1',0,{'scenario':m['scenarioName'],'invite':dict(INV,port=5)})
o=X.call('OpenExistingLobby','2v2',0,{'scenario':'[FA] [2v2] Dead Center 0.2','invite':dict(INV,port=9)})
check(isinstance(g.call('WatchLobby',o,'b1'),dict),'an ordinary lobby can still be watched')
if LOG:
    t=open(LOG).read();check(f'invite lobby {lid}' not in t and f'open lobby {lid}' not in t,'nothing about the ranked lobby for the looking-for-game post');check(f'open lobby {o}' in t and f'invite lobby {o}' in t,'an ordinary lobby is still announced')
print('PASS' if ok else 'FAIL')
