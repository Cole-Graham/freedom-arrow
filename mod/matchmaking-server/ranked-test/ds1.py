# DeepSeek lobbies (hub/DeepSeek.cs, Osama 24 Dec 2026): parties of 1, 2 and 3, locked slots, merging, cancelling, a player who does not arrive.
import sys,os,time;sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from rt_client import C
B=os.environ.get('RT_BASE','http://127.0.0.1:8653/hubs/test/hubs');N=[0];bad=[]
def P(name,build='B1'):
    N[0]+=1;c=C(B,f'76561199660000{N[0]:03d}',name) if build=='B1' else C(B,f'76561199660000{N[0]:03d}',name,build);c.lob='';return c
class L:   # a game lobby: host first; size = slots that are not locked
    n=0
    def __init__(s,size,*pl): L.n+=1;s.id=str(5000+L.n);s.size=size;s.pl=list(pl);s.search=s.play=False;[setattr(p,'lob',s.id) for p in pl]
    def sync(s):
        out={}
        for p in list(s.pl):
            r={'lobby':s.id}
            if p is s.pl[0]: r.update(host=True,search=s.search,play=s.play,players=[q.steam for q in s.pl],free=s.size-len(s.pl),invite={'ip':'x','instanceId':int(s.id)})
            out[p.name]=p.call('DeepSeekSync',r)
        return out
def ok(what,c):
    print(('ok   ' if c else 'FAIL ')+what);c or bad.append(what)
def move(frm,to,ans):   # every player of frm who was told to move does it
    for p in list(frm.pl):
        if ans[p.name].get('move'): assert ans[p.name]['move']['instanceId']==int(to.id),ans; frm.pl.remove(p);to.pl.append(p);p.lob=to.id
a,b,c=P('a'),P('b'),P('c')
la=L(3,a);r=la.sync();ok('a new lobby does not search',r['a']['known'] and not r['a']['searching'] and r['a']['open']==2 and r['a']['startMs']==-1)
la.search=True;la.sync();lb=L(3,b);lb.search=True;lb.sync();r=lb.sync();ok('1 + 1: the newer lobby moves to the older one',r['b'].get('moveHost')=='a')
r=la.sync();ok('a waits for the player who is on his way',r['a']['coming']==1 and r['a']['startMs']==-1 and r['a']['players']==2)
move(lb,la,lb.sync());r=la.sync();ok('two in the lobby, still searching',r['b']['known'] and r['b']['players']==2 and r['b']['searching'] and r['b']['startMs']==-1 and not r['b'].get('move'))
lc=L(3,c);lc.search=True;lc.sync();move(lc,la,lc.sync());r=la.sync();ok('the third fills the party: 45 s to pick decks',len(la.pl)==3 and 40000<r['c']['startMs']<=45000)
la.pl.remove(c);r=la.sync();ok('one leaves: no start, searching again',r['a']['startMs']==-1 and r['a']['searching'])
la.search=False;r=la.sync();ok('search cancelled',not r['b']['searching'])
d,e,f=P('d'),P('e'),P('f');ld=L(3,d,e,f);ld.play=True;r=ld.sync();ok('party of 3: starts at once',0<r['f']['startMs']<=5000 and not r['f']['matched'])
g=P('g');lg=L(1,g);lg.play=True;r=lg.sync();ok('1 player, two slots locked: starts alone',0<r['g']['startMs']<=5000)
h,i,j=P('h'),P('i'),P('j');lh=L(3,h);lh.search=True;lh.sync();li=L(3,i,j);li.search=True;li.sync();r=lh.sync();ok('1 + 2: the smaller party moves, though it waited longer',r['h'].get('moveHost')=='i');move(lh,li,r);r=li.sync();ok('1 + 2 is complete',40000<r['h']['startMs'])
li.search=False;li.sync();k,l,m,n=P('k'),P('l'),P('m'),P('n');lk=L(3,k,l);lk.search=True;lk.sync();lm=L(3,m,n);lm.search=True;lm.sync();r={**lk.sync(),**lm.sync()};ok('2 + 2 does not fit',not any(x.get('move') for x in r.values()))
lk.search=lm.search=False;lk.sync();lm.sync();o,q=P('o'),P('q');lo=L(2,o);lo.search=True;lo.sync();lq=L(3,q);lq.search=True;r={**lo.sync(),**lq.sync()};ok('one locked slot (team of 2) is not mixed with a team of 3',not any(x.get('move') for x in r.values()))
s=P('s');ls=L(2,s);ls.search=True;ls.sync();r=ls.sync();ok('two teams of 2 with one player each: together',r['s'].get('moveHost')=='o');move(ls,lo,r);r=lo.sync();ok('team of 2 is complete',r['s']['startMs']>40000)
lq.search=False;lq.sync();t=P('t','B2');lt=L(3,t);lt.search=True;lt.sync();u=P('u');lu=L(3,u);lu.search=True;lu.sync();r={**lt.sync(),**lu.sync()};ok('another build is not matched',not any(x.get('move') for x in r.values()))
r=u.call('DeepSeekSync',{'lobby':'nope'});ok('an unknown lobby is unknown',r=={'known':False})
v=P('v');r=v.call('DeepSeekSync',{'lobby':lu.id,'host':True,'search':True,'players':[v.steam],'free':2,'invite':{'ip':'evil'}});r=lu.sync();ok('a stranger cannot take over a lobby',r['u']['host']=='u')
# a host without a slot (Osama 28 Dec 2026: no spectator seats): his PC runs the bots
w,x1,x2,x3=P('w'),P('x1'),P('x2'),P('x3');lw=L(3,x1,x2,x3)
def watched(players,free,**k): return w.call('DeepSeekSync',{'lobby':'w1','host':True,'players':players,'free':free,'invite':{'ip':'x','instanceId':1},**k})
r=watched([x1.steam,x2.steam,x3.steam],0,play=True);ok('three play and the host watches: no start',r['startMs']==-1 and r['players']==3 and not r['searching'])
r=watched([x1.steam,x2.steam],1,search=True);ok('nor does such a lobby search',not r['searching'] and r['startMs']==-1)
r=watched([w.steam,x1.steam,x2.steam],0,play=True);ok('he takes a slot: it starts',0<r['startMs']<=5000)
r=watched(['client7',x1.steam,x2.steam],0,play=True);ok('his Steam id is not known yet: counts as playing',0<r['startMs']<=5000)
print('FAILED: '+', '.join(bad) if bad else 'ALL OK')
