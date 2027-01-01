# Private lobbies (hub/LobbyInvites.cs PrivateLobbies, Lateralus 31 Dec 2026): what the guests are told, and that only the host sets it.
import sys,os,time;sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from rt_client import C
B=os.environ.get('RT_BASE','http://127.0.0.1:8653/hubs/test/hubs');bad=[]
def ok(what,c):
    print(('ok   ' if c else 'FAIL ')+what);c or bad.append(what)
h,g,x=[C(B,f'7656119969000000{i}',n) for i,n in enumerate('hgx')];L=f'L{int(time.time())}';s=lambda p,**k:p.call('PrivateLobby',dict(lobby=L,**k));no,yes=(dict(hidden=False,closed=False),dict(hidden=True,closed=True))
ok('unknown lobby: open',s(g)==no)
s(h,hidden=True,closed=False);ok('private, friends may join',s(g)==dict(hidden=True,closed=False))
s(h,hidden=True,closed=True);ok('friends off: the guests know',s(g)==yes)
s(x,hidden=False,closed=False);ok('another player cannot open it',s(g)==yes)
s(h,hidden=False,closed=False);ok('public again',s(g)==no)
s(h,hidden=True,closed=True);time.sleep(13);s(g,hidden=True,closed=True);s(h,hidden=False,closed=False);ok('host gone for 12 s: the next host has it',s(x)==yes)
ok('bad calls',h.call('PrivateLobby',{})==no and h.call('PrivateLobby',{'lobby':'x'*50,'hidden':True})==no)
time.sleep(31);ok('nobody reports for 30 s: forgotten',s(x)==no)
print('ALL OK' if not bad else f'{len(bad)} FAILED: {bad}')
