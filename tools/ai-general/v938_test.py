"""V938, open_go: a zone that is nobody's and empty is open, looked at or not; a running attack is kept with one exception; who leaves; the name stays. Exit 1 when one fails"""
import sys,os,copy,json;sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)));import bridge as b
bad=0
def check(n,ok):
    global bad;print('ok ' if ok else 'BAD',n);bad+=not ok
Zn=lambda n,p,o,k,pos,place='enemy side',look=10,inside=False,**e:dict(zone=n,points=p,owner=o,known_enemy=k,pos=pos,place=place,looked_seconds_ago=look,enemy_inside=inside,**e)
Gr=lambda n,z,pos,pts=1000,wave=600,order='take',tanks=3:dict(group=n,going_for=z,order=f'{order} {z}',points=pts,can_move=pts,in_wave=wave,pos=pos,units={'Armor':tanks,'Inf':4},state='fights')
HOTEL=Zn('Hotel',6,'nobody',0,[4,2],look=-1);BRAVO=Zn('Bravo',2,'enemy',900,[3,4],'middle');DELTA=Zn('Delta',2,'enemy',800,[5,4],'middle');HOME=Zn('Home',8,'ours',0,[3,7],'our side')
def S(Z,G,t=2200,left=560):return dict(v=2,t=t,phase='battle',zones=copy.deepcopy(Z),groups=copy.deepcopy(G),score=dict(round=3,ours=50,theirs=60,seconds_left=left),events=[],bots=[dict(bot=8,support={}),dict(bot=9,support={})],our_spawn=[3,9],enemy_spawn=[4,0],fires=[],decide=[])
TWO=[Gr('8A','Bravo',[3,4.3]),Gr('9A','Bravo',[3.2,4.3])]
def r3(Z,G,late=None,go=True,beaten=None,**k):late={} if late is None else late;T={};x=b.weak_zones(S(Z,G,**k),beaten or {},late,{},True,T,go);return x,T,late
def mid(Z,G,aims=None,go=True,beaten=None,t=1200,**k):aims={} if aims is None else aims;T={};x=b.mid_targets(S(Z,G,t=t),beaten or {},aims,{},T,go);return x,T,aims
for name,f in(('round 3',r3),('the middle',mid)):
    x,T,a=f([HOTEL,BRAVO,HOME],TWO,go=False);check(f'{name}, 0: nobody is sent to Hotel, both stay',set(T.values())=={'Bravo'} and ('mark','8A') not in a and ('mark','9A') not in a)
    x,T,a=f([HOTEL,BRAVO,HOME],TWO);w=[g for g,z in T.items() if z=='Hotel'];check(f'{name}: nobody\'s and empty, never looked at: it stands in the list and one of the two goes, the other attack stays',len(w)==1 and sorted(T.values())==['Bravo','Hotel'] and 'Hotel (6 points, nobody holds it, nobody is known there)' in x and 'looked at Hotel' not in x and 'Bravo for it' in x)
    check(f'{name}: who was sent is not among those that go on',f'{w[0]} (Bravo)' not in x)
    for what,z in(('the enemy is in it',Zn('Hotel',6,'nobody',0,[4,2],look=-1,inside=True)),('both fight for it, 400 known',Zn('Hotel',6,'nobody',400,[4,2],inside=True)),('one of ours is on the way to take it',Zn('Hotel',6,'nobody',0,[4,2],look=-1,taker='a squad of 8A')),('ours are in it',Zn('Hotel',6,'nobody',0,[4,2],look=-1,our_points_here=120)),('it is his and nobody has looked',Zn('Hotel',6,'enemy',0,[4,2],look=-1)),('it is his and 300 are known',Zn('Hotel',6,'enemy',300,[4,2]))):
        x,T,a=f([z,BRAVO,HOME],TWO);check(f'{name}: {what}: no group leaves for it',set(T.values())=={'Bravo'})
    x,T,a=f([Zn('Hotel',6,'nobody',120,[4,2],inside=True),BRAVO,HOME],TWO);check(f'{name}: nobody\'s with 120 known: one goes',sorted(T.values())==['Bravo','Hotel'])
    x,T,a=f([Zn('Hotel',6,'enemy',120,[4,2],look=100),BRAVO,HOME],TWO);check(f'{name}: his, looked at 100 s ago, 120 known: '+('one goes' if f is r3 else 'not in the middle'),sorted(T.values())==(['Bravo','Hotel'] if f is r3 else ['Bravo','Bravo']))
    x,T,a=f([Zn('Hotel',6,'enemy',120,[4,2],look=301),BRAVO,HOME],TWO);check(f'{name}: his, 120 known, the look is 301 s old: nobody',set(T.values())=={'Bravo'})
    x,T,a=f([HOTEL,BRAVO,HOME],[*TWO,Gr('9B','Home',[3,6],wave=0,order='hold')]);check(f'{name}: a free group goes first',T.get('9B')=='Hotel' and T['8A']==T['9A']=='Bravo')
    x,T,a=f([HOTEL,BRAVO,DELTA,HOME],[TWO[0],Gr('9A','Delta',[4.9,4.2])]);check(f'{name}: each alone at 2 points: the one that is there first leaves for 6',sorted(T.values()) in(['Bravo','Hotel'],['Delta','Hotel']))
    x,T,a=f([{**HOTEL,'points':2},BRAVO,HOME],[TWO[0]]);check(f'{name}: alone at 2 points, the new one has 2 as well: it stays',T=={'8A':'Bravo'})
    x,T,a=f([HOTEL,BRAVO,HOME],[Gr('8A','Bravo',[3,4.3],pts=280,wave=200),Gr('9A','Bravo',[3.2,4.3],pts=290,wave=200)]);check(f'{name}: under 300 that can move: nobody',set(T.values())=={'Bravo'})
    x,T,a=f([HOTEL,BRAVO,HOME],TWO,beaten={'Hotel':(2200 if f is r3 else 1200)-50});check(f'{name}: beaten there 50 s ago: nobody',set(T.values())=={'Bravo'})
    # the name stays
    x,T,a=f([HOTEL,BRAVO,HOME],TWO);t0=2200 if f is r3 else 1200;w=next(g for g,z in T.items() if z=='Hotel');o=next(g for g in T if g!=w);seen=[]
    for dt in range(15,121,15):x,T,a=f([HOTEL,BRAVO,HOME],TWO,a,t=t0+dt,**({'left':560-dt} if f is r3 else {}));seen.append(next((g for g,z in T.items() if z=='Hotel'),None))
    check(f'{name}: he has not obeyed yet: the same name for two minutes {set(seen)}',set(seen)=={w})
    go_=[{**g,'going_for':'Hotel','order':'take Hotel','in_wave':0} if g['group']==w else g for g in TWO];x,T,a=f([HOTEL,BRAVO,HOME],go_,a,t=t0+130,**({'left':430} if f is r3 else {}));check(f'{name}: it is on its way: the same name, and the other one is not sent after it',T[w]=='Hotel' and T[o]=='Bravo')
    near=[{**g,'pos':[4,2.1]} if g['group']==w else g for g in go_];x,T,a=f([HOTEL,BRAVO,HOME],near,a,t=t0+145,**({'left':415} if f is r3 else {}));check(f'{name}: it stands in the zone and takes it: still its zone',T.get(w)=='Hotel')
    L=Zn('Lima',8,'nobody',0,[2,2],look=-1);there=[{**g,'pos':[4,2.3],'in_wave':700} if g['group']==w else g for g in go_];x,T,a=f([HOTEL,L,BRAVO,HOME],there,a,t=t0+150,**({'left':410} if f is r3 else {}));check(f'{name}: its wave is at Hotel, now Lima with 8 is open: it does not leave again, the other one goes',T[w]=='Hotel' and T[o]=='Lima')
    x,T,a=f([HOTEL,BRAVO,HOME],TWO);x,T,a=f([{**HOTEL,'known_enemy':350,'looked_seconds_ago':1},BRAVO,HOME],TWO,a,t=t0+20);check(f'{name}: 350 are known there after 20 s: back to its attack',set(T.values())=={'Bravo'} and not any(k[0]=='mark' for k in a if isinstance(k,tuple)))
    x,T,a=f([HOTEL,BRAVO,HOME],TWO);x,T,a=f([{**HOTEL,'owner':'enemy','known_enemy':80,'looked_seconds_ago':1},BRAVO,HOME],TWO,a,t=t0+20);check(f'{name}: he takes it meanwhile with 80: no change within a minute',sorted(T.values())==['Bravo','Hotel'])
    x,T,a=f([HOTEL,BRAVO,HOME],TWO);x,T,a=f([{**HOTEL,'owner':'ours'},BRAVO,HOME],TWO,a,t=t0+100);check(f'{name}: it is ours: done',set(T.values())=={'Bravo'} and not any(k[0]=='mark' for k in a if isinstance(k,tuple)))
# V939: what made the zone worth leaving for is asked once, when the group is sent
def walk(f,first,then,ts,own=TWO):      # the zone as it is when the group is sent, and after; he has not obeyed yet
    t0=2387 if f is r3 else 1466;x,T,a=f([first,BRAVO,HOME],own,t=t0,**({'left':900} if f is r3 else {}));w=next((g for g,z in T.items() if z=='Hotel'),None);o=[w]
    for dt in ts:x,T,a=f([then(dt),BRAVO,HOME],own,a,t=t0+dt,**({'left':900-dt} if f is r3 else {}));o.append(next((g for g,z in T.items() if z=='Hotel'),None))
    return o,x
DEL=lambda age,k=50,o='enemy':Zn('Hotel',4,o,k,[4,2],look=age,inside=True)
o_,x_=walk(r3,DEL(228),lambda dt:DEL(228+dt),(15,19,33,49,61,90,150,240));check(f'335783f0: sent to his zone on a look of 228 s; 61 s later and after, with the look over 300 s old, the name stands {set(o_)}',len(set(o_))==1 and o_[0])
o_,x_=walk(r3,DEL(228,0),lambda dt:DEL(228+dt,0),(61,90,150));check('the same with 0 known: no "nobody has looked, no attack on it"',len(set(o_))==1 and o_[0] and 'no attack on' not in x_)
for age,want in((240,True),(241,False)):check(f'his zone on a look of {age} s: '+('one leaves' if want else 'nobody leaves'),bool(walk(r3,DEL(age),DEL,())[0][0])==want)
FR=[*TWO,Gr('9B','Home',[3,6],wave=0,order='hold')];x,T,a=r3([DEL(290),BRAVO,HOME],FR);check('a free group goes on a look of 290 s as before',T.get('9B')=='Hotel')
for f,nm in((r3,'round 3'),(mid,'the middle')):
    o_,x_=walk(f,DEL(0,120,'nobody'),lambda dt:DEL(0,225,'enemy'),(16,45,61,100,200));check(f'c0305f4b, {nm}: nobody\'s when it was sent, his with 225 known after 16 s: the name stands {set(o_)}',len(set(o_))==1 and o_[0])
    o_,x_=walk(f,DEL(0,120,'nobody'),lambda dt:DEL(0,225 if dt<100 else 300,'enemy'),(16,61,100,115));check(f'{nm}: 300 become known after 100 s: the name ends there',o_[0]==o_[1]==o_[2] and o_[0] and o_[3] is None)
    o_,x_=walk(f,HOTEL,lambda dt:HOTEL if dt<100 else {**HOTEL,'owner':'ours'},(61,100));check(f'{nm}: it is ours after 100 s: the name ends',o_[1]==o_[0] and o_[2] is None)
    t0=2200 if f is r3 else 1200;x,T,a=f([HOTEL,BRAVO,HOME],TWO);w=next(g for g,z in T.items() if z=='Hotel');x,T,a=f([HOTEL,BRAVO,HOME],[*TWO,Gr('9B','Hotel',[4,2.3])],a,t=t0+30,**({'left':530} if f is r3 else {}));check(f'{nm}: another wave of ours is there: the one that was sent goes on with its attack',T[w]=='Bravo' and T['9B']=='Hotel')
    x,T,a=f([HOTEL,BRAVO,HOME],TWO);x,T,a=f([HOTEL,BRAVO,HOME],TWO,a,t=t0+90,beaten={'Hotel':t0+80},**({'left':470} if f is r3 else {}));check(f'{nm}: a defeat there: the name ends',set(T.values())=={'Bravo'})
o_,x_=walk(mid,HOTEL,lambda dt:HOTEL,(285,299));check('the middle: 299 s without a wave: still',len(set(o_))==1);x,T,a=mid([HOTEL,BRAVO,HOME],TWO);w=next(g for g,z in T.items() if z=='Hotel');x,T,a=mid([HOTEL,BRAVO,HOME],TWO,a,t=1500);check('   300 s: its turn is over',T[w]=='Bravo')
x,T,a=mid([HOTEL,BRAVO,HOME],TWO);w=next(g for g,z in T.items() if z=='Hotel');wv=[{**g,'going_for':'Hotel','order':'take Hotel','pos':[4,2.4]} if g['group']==w else g for g in TWO];x,T,a=mid([HOTEL,BRAVO,HOME],wv,a,t=1400);no=[{**g,'in_wave':0} if g['group']==w else g for g in wv];x,T,a=mid([HOTEL,BRAVO,HOME],no,a,t=1600);check('   its wave was there at 200 s and comes back: 300 s from then',T[w]=='Hotel')
FAST_=Gr('9B','Home',[4,2.5],wave=0,order='hold');x,T,a=r3([HOTEL,BRAVO,HOME],TWO);w=next(g for g,z in T.items() if z=='Hotel');x,T,a=r3([HOTEL,BRAVO,HOME],[*TWO,FAST_],a,t=2270,left=490);check('round 3: after 70 s a free group stands much nearer: the one that left its attack keeps the zone',T[w]=='Hotel');x,T,a=r3([HOTEL,BRAVO,HOME],[*TWO,FAST_],a,t=2330,left=430);check('   130 s and it has not come a step nearer: the free one gets it, it goes on with its attack',T.get('9B')=='Hotel' and T[w]=='Bravo')
late={};x,T,a=r3([HOTEL,BRAVO,HOME],[Gr('8A','Bravo',[3,4.3]),Gr('9A','Bravo',[3.2,4.3])],left=360);w=next(g for g,z in T.items() if z=='Hotel');x,T,a=r3([HOTEL,BRAVO,HOME],[Gr('8A','Bravo',[3,4.3]),Gr('9A','Bravo',[3.2,4.3])],a,t=2350,left=210);check('round 3: after the minute it is too late to get there: back to its attack',T[w]=='Bravo')
check('a zone without a place on the map: not open, and no fault',b.nobodys({k:v for k,v in HOTEL.items() if k!='pos'},[Gr('8A','Bravo',[4,2])]) is False)
x,T,a=r3([HOTEL,BRAVO,HOME],[Gr('8A','Bravo',[3,4.3],tanks=0),Gr('9A','Bravo',[3.2,4.3],tanks=0)],left=300);check('round 3: on foot, 4.8 km in 270 s: nobody, it would be too late',set(T.values())=={'Bravo'})
x,T,a=mid([HOTEL,BRAVO,HOME],[Gr('8A','Bravo',[3,4.3],tanks=0),Gr('9A','Bravo',[3.2,4.3],tanks=0)]);check('the middle: on foot, farther than squads walk: nobody',set(T.values())=={'Bravo'})
late={};T={};b.weak_zones(S([HOTEL,BRAVO,HOME],TWO),{},late,{},False,T,True);check('round 3 without keep_attacks: open_go changes nothing',('mark','8A') not in late and ('mark','9A') not in late)
Q=[HOTEL,Zn('India',4,'nobody',0,[2,3],look=-1),BRAVO,HOME];x,T,a=r3(Q,TWO);check('two open zones, two groups at one zone: the 6 points first, then the other one leaves 2 for 4',sorted(T.values())==['Hotel','India'])
# the whole question: list, reminders, numbers
def ask(own,G,t=2200,Z=(HOTEL,BRAVO,HOME)):
    R=b.Remind();R.known=b.skills(whole=True);s=S(list(Z),G,t=t);n,last=b.by_round(own,s);R.round3,R.mid,R.own=last,b.midway(own,s),dict(own);R.lessons(s);return s,R
ON={'round3':1,'round3_by_time':1,'round3_keep_attacks':1,'lessons_keep':1,'tank_odds':1,'mid_allout_from':900,'mid_by_time':1};s,R=ask(ON,TWO);s1,R1=ask({**ON,'open_go':1},TWO);o=lambda s:s.get('order_from_high_command','')
check('the number reaches the list of round 3','Nobody has looked at Hotel' in o(s) and 'takes it, it leaves Bravo for it' in o(s1));check('the number is not sent to the game','open_go' in b.SERVER)
def ask2(own,t,rnd,Z=(HOTEL,BRAVO,HOME)):
    R=b.Remind();R.known=b.skills(whole=True);s=S(list(Z),TWO,t=t);s['score'].update(round=rnd);n,last=b.by_round(own,s);R.round3,R.mid,R.own=last,b.midway(own,s),dict(own);s0=copy.deepcopy(s);R.lessons(s);return s,R,s0
for key,t,rnd,here in(('round3_open_go',2200,3,True),('round3_open_go',1200,2,False),('mid_open_go',1200,2,True),('mid_open_go',2200,3,False),('open_go',1200,2,True)):s,R,_=ask2({**ON,key:1},t,rnd);check(f'{key} 1, round {rnd}: '+('a group leaves' if here else 'nobody leaves'),('leaves Bravo for it' in o(s))==here and (R.mid or R.round3))
for go in(0,1):
    _,_,s0=ask2(ON,600,1);f=b.facts(s0,None,None,{**ON,'open_go':go})['match'][0];check(f'before the lists begin, open_go {go}: PROBE THE GAPS '+('names Hotel' if go else 'is silent about a zone nobody has looked at'),bool(f['gap'] and f['gap'].zone=='Hotel')==bool(go))
A=b.nobodys
check('nobodys: "unknown" counts as nobody known, and the group that has the order to take it does not stand in the way',A({**HOTEL,'known_enemy':'unknown'},[]) and A(HOTEL,[Gr('8A','Hotel',[4,2.1])]) and not A(HOTEL,[Gr('8A','Bravo',[4,2.1])]))
print('BAD',bad);sys.exit(bad>0)
