# DeepSeek lobbies with a team size and LAUNCH (hub/DeepSeek.cs, Osama 31 Dec 2026, Virgil V726, V736 and V743): 1v1, 2v2, 3v3, 4v4, no start by itself, the search goes on when somebody leaves, and older games beside them.
import sys,os,time;sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from rt_client import C
B=os.environ.get('RT_BASE','http://127.0.0.1:8653/hubs/test/hubs');N=[0];bad=[]
def P(name,build='D9'): N[0]+=1;c=C(B,f'76561199670000{N[0]:03d}',name,build);c.lob='';return c
class L:
    n=0
    def __init__(s,size,*pl,manual=True,listed=False): L.n+=1;s.id=str(7000+L.n);s.size=size;s.pl=list(pl);s.search=s.play=False;s.manual=manual;s.listed=listed
    def sync(s):
        out={}
        for p in list(s.pl):
            r={'lobby':s.id}
            if p is s.pl[0]: r.update(host=True,search=s.search,play=s.play,players=[q.steam for q in s.pl],free=s.size-len(s.pl),listed=s.listed,invite={'ip':'x','instanceId':int(s.id)},**(dict(manual=True,size=s.size) if s.manual else {}))
            out[p.name]=p.call('DeepSeekSync',r)
        return out
def ok(what,c): print(('ok   ' if c else 'FAIL ')+what);c or bad.append(what)
def go(frm,to):
    r=frm.sync()
    for p in list(frm.pl):
        if r[p.name].get('move'): assert r[p.name]['move']['instanceId']==int(to.id);frm.pl.remove(p);to.pl.append(p)
def pair(size,names,build='D9'):
    a=L(size,P(names[0],build));a.search=True;a.sync()
    for n in names[1:]: b=L(size,P(n,build));b.search=True;b.sync();go(b,a);r=a.sync()
    return a,r
for size in(2,3,4):
    a,r=pair(size,[f's{size}{i}' for i in range(size)]);h=f's{size}0'
    ok(f'{size}v{size}: {size} strangers sit together, size and seats are right',len(a.pl)==size and r[h]['size']==size and r[h]['players']==size and r[h]['open']==0)
    time.sleep(1.2);r=a.sync();ok(f'{size}v{size}: full and nobody pressed LAUNCH: no start time',all(x['startMs']==-1 for x in r.values()))
    a.play=True;r=a.sync();ok(f'{size}v{size}: LAUNCH: 5 s for everybody, strangers too',all(0<x['startMs']<=5000 for x in r.values()))
    a.play=False;r=a.sync();ok(f'{size}v{size}: CANCEL takes it back',all(x['startMs']==-1 for x in r.values()))
    gone=a.pl.pop();r=a.sync();ok(f'{size}v{size}: somebody leaves: the search goes on by itself',r[h]['searching'] and r[h]['open']==1 and r[h]['startMs']==-1)
    a.play=True;r=a.sync();ok(f'{size}v{size}: LAUNCH with an open seat starts nothing',r[h]['startMs']==-1);a.play=False
    n=L(size,P(f'n{size}'));n.search=True;n.sync();go(n,a);r=a.sync();ok(f'{size}v{size}: and the next one comes in',len(a.pl)==size and r[h]['open']==0);a.search=False;a.sync()
a,b=L(2,P('a')),L(4,P('b'));c=L(3,P('c'));[setattr(x,'search',True) for x in(a,b,c)];[x.sync() for x in(a,b,c)];r={**a.sync(),**b.sync(),**c.sync()};ok('2v2, 3v3 and 4v4 never meet',not any(x.get('move') for x in r.values()))
ok('others counts only those who search the same size',r['a']['others']==0);[setattr(x,'search',False) for x in(a,b,c)];[x.sync() for x in(a,b,c)]
d=L(4,P('d'),P('e'));f=L(4,P('f'),P('g'));d.search=f.search=True;d.sync();f.sync();go(f,d);r=d.sync();ok('4v4: 2 + 2',len(d.pl)==4 and r['d']['open']==0);d.search=False;d.sync()
q=L(4,P('q1'),P('q2'),P('q3'),P('q4'));r=q.sync();ok('a party of four without a search: full, no start, not searching',r['q1']['open']==0 and r['q1']['startMs']==-1 and not r['q1']['searching']);q.pl.pop();r=q.sync();ok('one of them leaves: still no search, the host presses',not r['q1']['searching'] and r['q1']['open']==1)
h=L(3,P('h'));h.sync();h.size=2;r=h.sync();ok('the host picks 2v2: two seats',r['h']['size']==2 and r['h']['open']==1);h.size=4;r=h.sync();ok('then 4v4: four',r['h']['size']==4 and r['h']['open']==3)
for v in(5,0,-3,'4',2.5,None): h.size=v if isinstance(v,int) else 3;r=h.pl[0].call('DeepSeekSync',dict(lobby=h.id,host=True,players=[h.pl[0].steam],free=9,manual=True,size=v,invite={'ip':'x'}));ok(f'size {v!r} is no size: 3v3',r.get('size')==3 and r.get('open')==2)
# an older game: no size, no manual
o=L(3,P('o1','OLD'),manual=False);o.search=True;o.sync();w=L(3,P('o2','OLD'),manual=False);w.search=True;w.sync();go(w,o);o.sync();x=L(3,P('o3','OLD'),manual=False);x.search=True;x.sync();go(x,o);r=o.sync();ok('an older game: full team of strangers, 45 s as before',len(o.pl)==3 and 40000<r['o1']['startMs']<=45000)
y=L(3,P('y1'));y.search=True;y.sync();z=L(3,P('z1','OLD'),manual=False);z.search=True;z.sync();r={**y.sync(),**z.sync()};ok('old and new never meet',not any(v.get('move') for v in r.values()));y.search=z.search=False;y.sync();z.sync()
j=L(4,P('j1'),listed=True);j.sync();k=P('k1');r=k.call('DeepSeekJoin',{'at':''});ok('JOIN EXISTING LOBBY finds a 4v4 lobby',r.get('ok') and r['moveHost']=='j1');r=j.sync();ok('and the seat is kept',r['j1']['coming']==1 and r['j1']['open']==2)
r=P('k2','OLD').call('DeepSeekJoin',{'at':''});ok('an older game never lands in a lobby of another size',not r.get('ok'));r=P('k3','OLD').call('DeepSeekJoin',{'at':'','with':j.pl[0].steam});ok('not by an invite either',not r.get('ok'))
j.pl[0].call('DeepSeekSync',dict(lobby=j.id,host=True,players=[],free=0,manual=True,size=4));j.pl=[];time.sleep(.1)
# "N players are waiting in other DeepSeek lobbies. FIND MATCH brings you together." (Virgil V772)
i1=L(4,P('w1'),P('w2'),listed=True);i1.sync();i2=L(4,P('w3'));i2.sync();m=L(4,P('m1'));r=m.sync();ok('waiting counts the listed lobby and not the one that is off the list',r['m1']['waiting']==2);t=L(2,P('m2'));r=t.sync();ok('not for another size',r['m2']['waiting']==0)
r=P('m3','OLD');v=L(3,r,manual=False);r=v.sync();ok('an older game gets no such field','waiting' not in r['m3'])
big=L(4,P('b1'),P('b2'),P('b3'));big.search=True;big.sync();r={**big.sync(),**i1.sync()};ok('three do not fit into two seats: nobody moves',not any(x.get('move') for x in r.values()));big.search=False;big.sync()
m.search=True;m.sync();r={**i1.sync(),**i2.sync()};ok('the players of the listed lobby stay where they are',not any(x.get('move') for x in r.values()));go(m,i1);r=i1.sync();ok('FIND MATCH goes into the listed lobby although it does not search',len(i1.pl)==3 and r['w1']['players']==3 and r['w1']['open']==1)
t.search=True;t.sync();r=t.sync();ok('no lobby of its size: it goes on searching',r['m2']['searching'] and not r['m2'].get('move'));t.search=False;t.sync();i1.listed=False;i1.sync()
u=L(1,P('u1'),listed=True);u.search=True;r=u.sync();ok('1v1: one seat, none open, although he searches and lists it',r['u1']['size']==1 and r['u1']['open']==0 and r['u1']['players']==1)
g=L(1,P('g1'));g.search=True;g.sync();r={**u.sync(),**g.sync()};ok('1v1: two that search never meet',not any(x.get('move') for x in r.values()));r=P('k4').call('DeepSeekJoin',{'at':'','with':u.pl[0].steam});ok('1v1: nobody gets in, by list or invite',not (r.get('ok') and r.get('moveHost')in('u1','g1')))
u.play=True;r=u.sync();ok('PLAY 1v1: 5 s',0<r['u1']['startMs']<=5000);u.play=False;u.sync();u.size=3;r=u.sync();ok('the host takes a bigger size: an ordinary lobby with two seats',r['u1']['size']==3 and r['u1']['open']==2 and r['u1']['startMs']==-1)
print('FAILED: '+', '.join(bad) if bad else f'ALL OK')
