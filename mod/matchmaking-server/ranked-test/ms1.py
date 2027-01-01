# Numbers per kind of game for the Mod server card (hub/Modes.cs, Lateralus 31 Dec 2026). On a hub that was just started.
import sys,os,time;sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from rt_client import C
B=os.environ.get('RT_BASE','http://127.0.0.1:8653/hubs/test/hubs');N=[0];bad=[]
def ok(what,c):
    print(('ok   ' if c else 'FAIL ')+what);c or bad.append(what)
def P(name,build='B1'):
    N[0]+=1;return C(B,f'76561199700000{N[0]:03d}',name,build)
x=P('x');S=lambda p=x:p.call('ModeStatus');three=lambda k,p=x:tuple(S(p)[k][f] for f in('lobbies','matches','players'))
ok('empty',all(three(k)==(0,0,0) for k in('ranked','pvp','llm','fa')) and S()['searching']=={'r1v1':0,'rteam':0})
def room(p,scenario,a=1,b=1):return p.call('OpenExistingLobby','3v3',0,{'scenario':scenario,'playerCount':1,'slotsA':a,'slotsB':b,'invite':{'ip':'x'}})
a,b,c=P('a'),P('b'),P('c','B2')
room(a,'[FA] [5v5] Airbase 0.2');room(b,'[FA] [3v3] Bay of Winds vs AI 0.2');ok('one PvP and one FA AI lobby open',three('pvp')==(1,0,0) and three('fa')==(1,0,0) and three('llm')==(0,0,0))
ok('not on another build',three('pvp',c)==(0,0,0));ok('not my own lobby',three('pvp',a)==(0,0,0) and three('fa',a)==(1,0,0))
d=P('d');room(d,'[FA] [3v3] Dam vs AI DeepSeek 0.2',2,0);d.call('DeepSeekSync',{'lobby':'9','host':True,'listed':True,'players':[d.steam],'free':2,'invite':{'ip':'x'}});ok('a DeepSeek lobby counts once, as LLM',three('llm')==(1,0,0) and three('fa')==(1,0,0))
room(a,'[FA] [5v5] Airbase 0.2',0,0);ok('a full lobby is not open',three('pvp')==(0,0,0))
e,f,g,h=P('e'),P('f'),P('g'),P('h')
for p,m,i in((e,'fa','L1'),(f,'fa','L1'),(g,'fa','L2'),(h,'ranked','L3')):p.call('ReportMode',m,i)
ok('in the lobby they are not in battle',three('fa')[1:]==(0,0))
for p in(e,f,g,h):p.call('ReportPresence','battle','FA 1.0.1')
ok('three players in two FA AI matches, one in ranked',three('fa')[1:]==(2,3) and three('ranked')==(0,1,1));ok('counted for every build',three('fa',c)[1:]==(2,3))
g.call('ReportPresence','menu','FA 1.0.1');ok('back in the menu',three('fa')[1:]==(1,2))
g.call('ReportMode','nonsense','x'*99);g.call('ReportPresence','battle','FA 1.0.1');ok('unknown kinds are not counted',three('fa')[1:]==(1,2))
print('ALL OK' if not bad else f'{len(bad)} FAILED: {bad}')
