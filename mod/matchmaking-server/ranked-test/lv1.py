# The versions of the people in one lobby (hub LobbyVersions, mod LobbyVersion.cs, Lateralus 1 Jan 2027).
import sys,os,time;sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from rt_client import C
B=os.environ.get('RT_BASE','http://127.0.0.1:8653/hubs/test/hubs');bad=[]
def ok(what,c):
    print(('ok   ' if c else 'FAIL ')+what);c or bad.append(what)
S=[f'7656119969000020{i}' for i in range(4)];a=C(B,S[0],'a','aq1-a',deck=False);b=C(B,S[1],'b','aq1-b',deck=False)
r=a.call('LobbyVersions',S[:3]);ok('both who are online, with version and build',r=={S[0]:{'version':'0.9.5','build':'aq1-a'},S[1]:{'version':'0.9.5','build':'aq1-b'}})
ok('somebody who is not online is not in the answer',S[2] not in r)
b.call('HelloKeyed',S[1],'b','aq1-c','0.10.31','','k');ok('a client without Freedom Arrow has no version',a.call('LobbyVersions',[S[1]])=={S[1]:{'version':'','build':'aq1-c'}})
ok('nobody asked',a.call('LobbyVersions',[])=={} and a.call('LobbyVersions',None)=={})
b.ws.close();time.sleep(17);ok("gone 15 s after he left (the hub keeps a dropped player that long)",a.call('LobbyVersions',[S[1]])=={})
print('ALL OK' if not bad else f'{len(bad)} FAILED: {bad}')
