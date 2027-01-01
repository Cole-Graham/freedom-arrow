"""V945: the one mark of a group that was sent away from its attack, over EVERY combination of what can be true in one question, then over random chains of four. What must come out is worked out from the two tables below, written by hand from Virgil's order, not from bridge.py. from = Bravo, to = Hotel, a third zone = Delta. Exit 1 when one fails"""
import os,sys,itertools,random,collections;D=os.path.dirname(os.path.abspath(__file__));exec('\n'.join(open(D+'/v938_test.py').read().split('\n')[1:12]))
F,T_,X='Bravo','Hotel','Delta'
# TABLE 1: the order he gave and where the game says it goes -> what it is ordered to take. The order names it; the bare word means where it goes; everything else is no attack
WORD={('take Bravo',F):'from',('take Bravo',T_):'from',('take Bravo',X):'from',('take Hotel',F):'to',('take Hotel',T_):'to',('take Hotel',X):'to',('take Delta',F):'third',('take Delta',T_):'third',('take Delta',X):'third',('take',F):'from',('take',T_):'to',('take',X):'third',
 ('hold Bravo',F):'none',('hold Hotel',T_):'none',('hold Delta',X):'none',('hold Bravo',T_):'none',('hold Hotel',X):'none',('hold Delta',F):'none',('fall_back Bravo',F):'none',('fall_back Bravo',T_):'none',('fall_back Bravo',X):'none',(None,F):'none',(None,T_):'none',(None,X):'none'}
# TABLE 2: word, has it had the order "to" since (this question too), its wave at "to": never, now or under 300 s ago, 300 s ago and more; is its attack at "from" winning now -> the mark (V946)
STAY,END,TIME='stays','ends','stays while there is time'
MARK={('from',0,'never',0):TIME,('from',0,'never',1):END,('from',1,'never',0):END,('from',1,'never',1):END,('from',1,'young',0):END,('from',1,'young',1):END,('from',1,'old',0):END,('from',1,'old',1):END,
 ('to',1,'never',0):TIME,('to',1,'never',1):TIME,('to',1,'young',0):STAY,('to',1,'young',1):STAY,('to',1,'old',0):END,('to',1,'old',1):END}
for w_ in('third','none'):MARK.update({(w_,h,v,x):END for h in(0,1) for v in('never','young','old') for x in(0,1)})
# winning: wave 600 of 1,000 against 100 known, looked at 10 s ago; only a wave of a fifth and more is an attack
FROM={'winning':(100,10),'between':(300,10),'hopeless':(900,10),'blind':(100,100)};WAVES=(0,150,600)
def want(word,goes,wave,frm,owner,known,here,had,last,late,t):
    """last: when its wave was at "to", or None -> (the mark after the question: None or (had the order, last wave), its wave is at "to" now, it attacks "from" now)"""
    there=word=='to' and goes==T_ and wave==600 and owner!='ours';at_from=word=='from' and goes==F and wave==600
    if not here or owner=='ours' or known==400:return None,there and here,at_from and here
    had=had or word=='to';last=t if there else last;m=MARK[word,int(had),'never' if last is None else 'young' if t-last<300 else 'old',int(at_from and frm=='winning')]
    return (had,last) if m==STAY or m==TIME and not late else None,there,at_from
N=collections.Counter();ex=[]
def bad_(what,*c):
    global bad;bad+=1;N[what]+=1
    if N[what]<=3:ex.append((what,)+c)
def memory(c,T,a):
    """asked in the question in which the mark ends: nothing in the memory names the zone for it any more. With the two lines of end_mark out this fails (V946 T1)"""
    if T.get('8A')!=T_ and (a.get(T_,[0])[0]=='8A' or '8A' in a and a['8A'][0]==T_):bad_('the mark has ended and the memory still names Hotel for it',*c,dict(a))      # with both lines of end_mark out this fails (V946 T1)
def zones(frm,owner,known,look):k,a=FROM[frm];return [dict(HOTEL,points=2,pos=[4,3],owner=owner,known_enemy=known,looked_seconds_ago=look,enemy_inside=bool(known)),dict(BRAVO,points=6,known_enemy=k,looked_seconds_ago=a),DELTA,HOME]
def group(order,goes,wave):return dict(Gr('8A',goes,[3.2,3.9],wave=wave),order=order)
NINE=Gr('9A',F,[3,4.3])
def judge(c,x,T,a,exp,barred):
    """what every answer must be, whatever the history. barred: the mark has ended and he has not ordered it there anew"""
    order,goes,wave,frm,owner,known,look,here=c[:8];been,there,at_from=exp;word=WORD[order,goes];m=a.get(('mark','8A'))
    if (m is not None)!=(been is not None):bad_('the mark '+('should have ended' if m else 'should be there'),*c,m);return
    if m and (m[3],m[4])!=been:bad_('what the mark remembers is wrong',*c,m,been)
    name=T.get('8A')
    if not here:
        if name or '8A' in x:bad_('a missing group is named',*c,x)
        return
    if there and name!=T_:bad_('its wave is at Hotel and it is named for another zone',*c,name)
    if been is not None and name!=T_:bad_('the mark stands and the name is not Hotel',*c,name)
    if been is None and barred and not there and name==T_:bad_('the name came back',*c,x)
    if (f'leaves {F} for it' in x and '8A takes it' in x.split(f'leaves {F}')[0].split(';')[-1].split('TARGETS')[-1])!=(been is not None and at_from):bad_('"leaves Bravo" is wrong',*c,x)
    if word=='third' and goes==X and wave==600 and name!=X:bad_('it attacks Delta and is named for another zone',*c,name)
    if word in('from','to','third') and {'from':F,'to':T_,'third':X}[word]!=goes and f'8A ({goes})' in x:bad_('on its way, and named as attacking the old zone',*c,x)
def one(f,c,a,t,left):
    s=zones(c[3],c[4],c[5],c[6]);G=[group(*c[:3]),NINE] if c[7] else [NINE];return f(s,G,a,t=t,**({'left':left} if f is r3 else {}))
# every combination
n=0
for f,nm in((r3,'round 3'),(mid,'the middle')):
    t=2600 if f is r3 else 1700
    for (order,goes),wave,frm,owner,known,look,here,(had,ago),late in itertools.product(WORD,WAVES,FROM,('nobody','enemy','ours'),(0,200,400),(10,290,-1),(1,0),((False,None),(True,None),(True,15),(True,299),(True,300),(True,395)),(0,1)):
        age=max((70 if f is r3 else 300) if late else 20,ago or 0);last=None if ago is None else t-ago;a={('mark','8A'):[F,T_,t-age,had,last],'8A':[T_,t-age,-9999]}
        if f is r3:a[T_]=('8A',t-min(age,100),1.2)
        c=(order,goes,wave,frm,owner,known,look,here);x,T,a=one(f,c,a,t,60 if late else 500);e=want(WORD[order,goes],goes,wave,frm,owner,known,here,had,last,late,t);judge(c+(f'had {had}',f'ago {ago}',f'late {late}',nm),x,T,a,e,True);e[0] is None and memory(c+(f'had {had}',f'ago {ago}',f'late {late}',nm),T,a);n+=1
print(n,'combinations');check('every combination of one question comes out as the table says',not bad);b0=bad
# chains
R=random.Random(945);chains=q_=0;C=collections.Counter()
for i in range(12000):
    f=r3 if i%2 else mid;t=2200 if f is r3 else 1100;left=500 if R.random()<.7 else 170;a={};T={};x,T,a=one(f,('take Bravo',F,600,'hopeless','nobody',0,-1,1),a,t,left);m=a.get(('mark','8A'))
    if not m or T['8A']!=T_:
        if left==500 or f is mid:bad_('the chain does not begin',i)
        continue
    been,since,barred,other,ended=(False,None),t,False,False,-9999;chains+=1;old=None
    for k in range(4):
        dt=R.choice((3,15,15,40,40,150,290,301));t+=dt;left-=dt
        if f is r3 and left<10:break
        o=R.choice(list(WORD)) if R.random()<.45 else R.choice([('take Hotel',T_),('take Hotel',F),('take Bravo',F)]);c=(*o,R.choice(WAVES),R.choice(list(FROM)),R.choice(('nobody','nobody','enemy','enemy','ours')),R.choice((0,0,200,400)),R.choice((10,290,-1)),int(R.random()>.07))
        word=WORD[o] if c[7] else 'none'
        if barred and t-ended>300:barred=False      # after that it may be chosen again, with all conditions
        if barred:
            if word!='to':other=True
            elif other:barred=False      # he has ordered it there anew
        late=(t-since>=60 and 2000*(.8**2+.9**2)**.5/16>left-30) if f is r3 else t-since>=300;x,T,a=one(f,c,a,t,left);q_+=1
        if been is None:
            there=word=='to' and c[1]==T_ and c[2]==600 and c[4]!='ours'
            if ('mark','8A') in a:      # a new choice
                mk=a['mark','8A'];C['sent away once more, by a new choice']+=1
                if mk[1]==T_ and barred or mk[2]!=t:bad_('a new mark while it is barred',*c,mk)
                been,since,barred=(False,None),t,False
                if mk[:2]!=[F,T_]:break
                continue
            judge(c+(f'step {k}',i),x,T,a,(None,there,False),barred);continue
        e=want(word,c[1],c[2],c[3],c[4],c[5],c[7],*been,late,t);was=been;been=e[0];C['step: '+('goes on' if been is not None else 'ended')]+=1
        if been is None and ('mark','8A') not in a:memory(c+(f'step {k}',i),T,a)
        if been is None:barred,other,ended=c[4]!='ours',word!='to',t
        if been is None and ('mark','8A') in a and a['mark','8A'][2]==t:bad_('sent away again in the question in which the mark ended',*c);break
        judge(c+(f'step {k}',i),x,T,a,e,barred)
print(chains,'chains,',q_,'questions after the first',dict(C));check('the same after every step of the chains',bad==b0)
for e in ex:print('   ',str(e)[:700])
# the helper by itself
for (o,g),w in WORD.items():check(f'will: order {o}, goes for {g}',b.will(dict(order=o,going_for=g))=={'from':F,'to':T_,'third':X,'none':None}[w])
s=S([HOTEL,BRAVO],[group('take Delta',T_,600),NINE]);o_=b.by_order(s);check('by_order: on its way to Delta, no wave; the state he reads and the other group are untouched',o_['groups'][0]['going_for']==X and o_['groups'][0]['in_wave']==0 and s['groups'][0]['going_for']==T_ and o_['groups'][1] is s['groups'][1]);s=S([HOTEL,BRAVO],TWO);check('   nothing to change: the same state',b.by_order(s) is s)
g=dict(Gr('9B',T_,[4,2.1],wave=0),order='take Delta');check('nobodys: it stands in Hotel with the order Delta: not open',not b.nobodys(HOTEL,[g]) and b.nobodys(HOTEL,[dict(g,order='take')]))
# round 3, the handover after two minutes without coming nearer: a free group stands close to Hotel; it gets the zone from one that is only on its way, never from one whose wave has been there
for been in(0,1):
    H_=dict(HOTEL,owner='enemy',known_enemy=100,looked_seconds_ago=5,enemy_inside=True);a={('mark','8A'):[F,T_,2200,True,2290 if been else None],T_:('8A',2290,.9)};G=[dict(group('take Hotel',T_,0),pos=[4,2.9]),NINE,dict(Gr('9B','Home',[4.2,2.6],wave=0,order='hold'))];x,T,a=r3([H_,BRAVO,DELTA,HOME],G,a,t=2420,left=280)
    check('handover: 130 s and not nearer, '+('its wave has been there: it keeps Hotel' if been else 'never there: the free group gets Hotel'),(T.get('8A')==T_ and T.get('9B')!=T_) if been else (T.get('9B')==T_ and T.get('8A')!=T_ and ('mark','8A') not in a))
# round 3 without by_time: no memory at all, the list must still come, open_go or not
for go in(False,True):x=b.weak_zones(S([HOTEL,dict(BRAVO,known_enemy=100),HOME],[group('take Bravo',F,0),NINE]),{},None,{},True,{},go);check(f'round 3 without by_time, open_go {go}: the list is there',x.startswith('ZONE POINTS NOW') and 'BEST TARGETS' in x)
# who else asks: the go-in and the reminders
for go in(0,1):
    M=b.Remind();M.named={'8A':T_};s=S([dict(HOTEL,looked_seconds_ago=5),BRAVO],[group('take Hotel',F,600)]);b.go_in(M,s,dict(jobs=[]),dict(empty_go=1,open_go=go));check(f'go-in, open_go {go}: ordered to Hotel, the game still says Bravo: '+('the name for Hotel stays' if go else 'dropped, as in v914'),(M.named=={'8A':T_})==bool(go))
    M=b.Remind();M.known=b.skills(whole=True);M.own=dict(round3=1,round3_by_time=1,round3_keep_attacks=1,lessons_keep=1,tank_odds=1,open_go=go);M.round3=True;s=S([HOTEL,dict(BRAVO,owner='enemy'),DELTA,HOME],[group('take Delta',F,600),NINE]);M.lessons(s);o=s['order_from_high_command'];check(f'the whole question, open_go {go}: ordered to Delta, its wave still at Bravo: '+('not named as attacking Bravo' if go else 'named as attacking Bravo, as in v914'),('8A (Bravo)' in o)!=bool(go) and s['groups'][0]['going_for']==F and s['groups'][0]['in_wave']==600)
print('BAD',bad);sys.exit(bad>0)
