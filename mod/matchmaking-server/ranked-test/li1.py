# Invite to lobby (hub/LobbyInvites.cs, Lateralus 31 Dec 2026): delivery to one player, and the refusals.
import sys,os,time;sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from rt_client import C
B=os.environ.get('RT_BASE','http://127.0.0.1:8653/hubs/test/hubs');bad=[]
def ok(what,c):
    print(('ok   ' if c else 'FAIL ')+what);c or bad.append(what)
P=lambda n,name,b='B1':C(B,f'765611996700000{n:02d}',name,b)
a,b,c,d=P(1,'a'),P(2,'b'),P(3,'c'),P(4,'d','B2')
L={'invite':{'ip':'1.2.3.4','port':7,'password':'p'},'kind':2,'scenario':'[FA] [3v3] Bay of Winds vs AI 0.2'}
r=a.call('InviteToLobby',b.steam,L);time.sleep(.3);m=b.got('LobbyInvite');ok('b gets it',r=={'sent':True,'why':''} and len(m)==1 and m[0][0]['name']=='a' and m[0][0]['from']==a.steam and m[0][0]['kind']==2 and m[0][0]['invite']==L['invite'] and m[0][0]['scenario']==L['scenario'])
ok('nobody else gets it',not c.got('LobbyInvite') and not a.got('LobbyInvite'))
ok('the same player again at once: wait',a.call('InviteToLobby',b.steam,L)['why']=='wait')
ok('another build',a.call('InviteToLobby',d.steam,L)['why']=='build')
ok('offline',a.call('InviteToLobby','76561190000000000',L)['why']=='offline')
ok('yourself, no invite, too long',[a.call('InviteToLobby',x,y)['why'] for x,y in ((a.steam,L),(c.steam,{}),(c.steam,{'invite':{'ip':'x'*3000}}))]==['bad']*3)
c.call('ReportPresence','battle','FA 0.9.5');ok('in battle',a.call('InviteToLobby',c.steam,L)['why']=='battle')
c.call('ReportPresence','menu','FA 0.9.5')
for i in range(14):P(20+i,f'x{i}')
n=[a.call('InviteToLobby',f'765611996700000{20+i}',L)['why'] for i in range(14)];ok('15 in a minute',n==['']*14 and a.call('InviteToLobby',c.steam,L)['why']=='wait')
ok('no group was made',not b.got('PartyChanged'))
print('ALL OK' if not bad else f'{len(bad)} FAILED: {bad}')
