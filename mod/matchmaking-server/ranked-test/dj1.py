# Join an existing DeepSeek lobby (hub/DeepSeek.cs Open and Join, Lateralus 31 Dec 2026): who is offered, and that no slot is given twice, also when many ask in the same moment.
import sys,os,time,threading;sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from rt_client import C
B=os.environ.get('RT_BASE','http://127.0.0.1:8653/hubs/test/hubs');N=[0];bad=[]
def ok(what,c):
    print(('ok   ' if c else 'FAIL ')+what);c or bad.append(what)
def P(name,build='B1'):
    N[0]+=1;return C(B,f'76561199680000{N[0]:03d}',name,build)
class L:
    n=0
    def __init__(s,*pl,listed=True,search=False): L.n+=1;s.id=str(7000+L.n);s.pl=list(pl);s.listed=listed;s.search=search;s.play=False;s.sync()
    def sync(s):
        r={'lobby':s.id,'host':True,'listed':s.listed,'search':s.search,'play':s.play,'players':[p.steam for p in s.pl],'free':3-len(s.pl),'invite':{'ip':'x','instanceId':int(s.id)}}
        return s.pl[0].call('DeepSeekSync',r)
join=lambda p,**k:p.call('DeepSeekJoin',k);num=lambda r:r['move']['instanceId'] if r.get('ok') else r['why']
def together(ps,**k):
    out={};go=threading.Barrier(len(ps))
    def one(p):go.wait();out[p.name]=num(join(p,**k))
    ts=[threading.Thread(target=one,args=(p,)) for p in ps];[t.start() for t in ts];[t.join() for t in ts];return list(out.values())
x=P('x');ok('nothing open',x.call('DeepSeekOpen')=={'lobbies':0,'slots':0} and num(join(x))=='none')
a=P('a');la=L(a,listed=False);ok('box off: not offered',x.call('DeepSeekOpen')['lobbies']==0 and num(join(x))=='none')
la.listed=True;la.sync();ok('box on: one lobby, two slots',x.call('DeepSeekOpen')=={'lobbies':1,'slots':2})
ok('not his own lobby',a.call('DeepSeekOpen')['lobbies']==0);ok('not another build',P('z','B2').call('DeepSeekOpen')['lobbies']==0)
r=together([P(f'r{i}') for i in range(12)]);ok(f'12 ask at once for 2 slots: 2 get in',r.count(int(la.id))==2 and r.count('none')==10)
s=la.sync();ok('the host sees two on the way, nothing free',s['coming']==2 and s['open']==0 and x.call('DeepSeekOpen')['lobbies']==0)
b,c,d=P('b'),P('c'),P('d');lb=L(b,c);lc=L(d);ok('the fullest lobby first',num(join(x))==int(lb.id));ok('asking again moves the same reservation, it does not take a second',num(join(x))==int(lb.id) and lb.sync()['coming']==1)
x.call('DeepSeekSync',{'lobby':'','giveUp':True});ok('given up: the slot is free',lb.sync()['coming']==0 and lb.sync()['open']==1)
e=[P(f'e{i}') for i in range(6)];r=together(e);ok('6 at once, 1 + 2 slots: each slot once',r.count(int(lb.id))==1 and r.count(int(lc.id))==2 and r.count('none')==3)
for p in e:p.call('DeepSeekSync',{'lobby':'','giveUp':True})
g=P('g');join(g);ok('on the way: the hub keeps telling him where',g.call('DeepSeekSync',{'lobby':''}).get('moveHost')=='b');lb.pl.append(g);r=lb.sync();ok('he sits: no reservation left, lobby full',r['coming']==0 and r['players']==3)
ok('and he is in it',g.call('DeepSeekSync',{'lobby':lb.id})['known'] and not g.call('DeepSeekSync',{'lobby':lb.id}).get('move'))
# a listed row, as PLAY in the lobby list does
h=P('h');row=d.call('OpenExistingLobby','3v3',0,{'scenario':'x vs AI DeepSeek 0.2','playerCount':1,'slotsA':2,'slotsB':0,'invite':{'ip':'x'}});lc.sync()
r=together([h]+[P(f'h{i}') for i in range(5)],list=row);ok('PLAY on one row by 6 at once: 2 get in, 4 are told it is full',r.count(int(lc.id))==2 and r.count('full')==4)
ok('a row that is gone',num(join(h,list='nope'))=='gone')
# invites: also into a lobby that is not listed, but only for the invited
i,j,k=P('i'),P('j'),P('k');li=L(i,listed=False);ok('no invite: no way in',num(join(j,**{'with':i.steam}))=='gone');i.call('InviteToLobby',j.steam,{'invite':{'ip':'x'},'kind':1});ok('invited: a slot is kept',num(join(j,**{'with':i.steam}))==int(li.id) and num(join(k,**{'with':i.steam}))=='gone')
# together with the matchmaker
m,n=P('m'),P('n');lm=L(m,search=True);r=num(join(P('o'),at=''));ok('a searching lobby can be joined',r in(int(lm.id),int(lc.id)));
q=[P(f'q{i}') for i in range(8)];lq=L(n,search=True);r=together(q);lm.sync();lq.sync();tot=[lm.sync(),lq.sync()];ok('matchmaker and joins together: never more than 3 in a lobby',all(t.get('players',0)<=3 or t.get('move') for t in tot))   # one of the two hosts may have been sent to the other
# a full team that came by join while the host searched: 45 s to pick decks
u,v,w=P('u'),P('v'),P('w');lu=L(u,v,search=True)
for l in (lm,lq,li,lc):l.listed=False;l.search=False;l.sync()
ok('joined a searching lobby',num(join(w))==int(lu.id));lu.pl.append(w);r=lu.sync();ok('45 s to pick decks',40000<r['startMs']<=45000);ok('a lobby that is about to start is not offered',h.call('DeepSeekOpen')['lobbies']==0)
# the joiner goes offline, the host goes away
t1,t2=P('t1'),P('t2');lt=L(t1);join(t2);ok('one on the way',lt.sync()['coming']==1);t2.ws.close();lt.listed=False;lt.sync();y=P('y');ly=L(P('yh'));assert num(join(y))==int(ly.id);print('     waiting 17 s: a player who drops out has 15 s to come back, a host who is silent for 15 s is gone')
for _ in range(17):time.sleep(1);r=lt.sync()
ok('he stayed offline: the slot is free',r['coming']==0 and r['open']==2);ok('the host is gone: the joiner is told',y.call('DeepSeekSync',{'lobby':''}).get('gone') is True)
print('ALL OK' if not bad else f'{len(bad)} FAILED: {bad}')
