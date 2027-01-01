"""v907: tank_odds (Virgil V907 1), the true clock (3). Exit 1 when one fails"""
import sys,os,copy;sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)));import bridge as b
bad=0
def check(n,ok):
    global bad;print('ok ' if ok else 'BAD',n);bad+=not ok
KN=[k for k in b.skills(whole=True) if k.name.startswith(b.SQUADS)];OFF={'behind':0};ON={**OFF,'tank_odds':1}
def S(can=300,known=900,t=700,other=100,mate=None,tank8b=0,**z):
    Z=[dict(zone='Bravo',owner='enemy',known_enemy=known,points=2,place='middle',pos=[0,0],looked_seconds_ago=20),dict(zone='Kilo',owner='enemy',known_enemy=other,points=4,place='middle',pos=[1,0],looked_seconds_ago=20),dict(zone='Oscar',owner='ours',known_enemy=0,points=4,place='our side',pos=[0,-2],looked_seconds_ago=20)];[q.update(contested=False,our_points_going=0) for q in Z]
    g=lambda n,c,to,pos,**k:dict(group=n,points=c,can_move=c,in_wave=0,units={'Inf':5,**k},going_for=to,order=f'take {to}',state='fights',pos=pos,seconds_on_zone=200,enemy_near=0,friends_near=0,aa=0)
    G=[g('8A',can,'Bravo',[0,-.3])]+([g('9A',mate,'Oscar',[.5,-1])] if mate else [])+([g('8B',500,'Kilo',[1,-.3])] if tank8b else [])
    return dict(v=2,t=t,phase='battle',zones=Z,groups=G,events=[],fires=[],decide=[],our_points=3000,our_spawn=[0,-4],enemy_spawn=[0,4],bots=[dict(bot=8,support={},your_fund=100),dict(bot=9,support={},your_fund=100)],score=dict(round=1,ours=10,theirs=10))
def said(s,own,mid=False,round3=False):
    M=b.Remind();M.known=KN;M.own=dict(own);M.mid=mid;M.round3=round3;M.lessons(s);return [x for x in M.now if x.startswith(b.SQUADS)],M
one=lambda s,own=ON,**k:(said(s,own,**k)[0] or [''])[0]
check('0: the lesson as it is today, strong or weak',one(S(),OFF).startswith('SQUADS ALONE') and one(S(can=800),OFF).startswith('SQUADS ALONE'))
check('strong enough with a tank (650 + 250 against 900): one tank and shells',one(S(can=650)).startswith('SQUADS ALONE'))
x=one(S(can=640));check('10 points less: the weaker zone beside it, shells stay',x.startswith('ONE TANK DOES NOT WIN IT: 8A can move 640 points, 900 are known at Bravo') and 'gets "take" Kilo (4 points, 100 known' in x and 'Bravo stays in "fires"' in x and 'no tank on the list for 8A' in x)
x=one(S(other=500,mate=700));check('no weaker zone: in with the group next to it, both at once',"8A and 9A (700 points" in x and 'both get "take" Bravo now' in x)
x=one(S(other=500,mate=500));check('the two are not enough either: shells only',x.startswith('ONE TANK') and 'Bravo stays in "fires". 8A keeps its cover and its fire and does not go in; in the answer in which no more than 550 are known at Bravo it gets "take" Bravo' in x and 'The tank is for' not in x and 'nobody waits' not in x)
x=one(S(other=700,tank8b=1));check('a group of the same bot wins with a tank: it gets it',x.endswith('The tank is for 8B at Kilo, which wins with it'))
x=one(S(can=250,other=200,tank8b=1));check('another group goes for the weaker zone already: not that one','gets "take" Kilo' not in x)
s=S();s['zones'][1]['known_enemy']='unknown';check('a zone nobody has looked at is not called weaker','Kilo' not in one(s))
s=S(mate=900);s['zones'][1]['known_enemy']=900;s['zones'][2]['known_enemy']=200;check('the only group on a threatened zone of ours is not called away','9A' not in one(s))
for d,y in((1.1,True),(1.3,False)):
    q=S();q['zones'][1]['pos']=[d,-.3];check(f'a zone {d} away is named: {y}',('gets "take" Kilo' in one(q))==y)
    q=S(other=500,mate=700);q['groups'][1]['pos']=[d,0];check(f'a mate {d} from the zone goes in with it: {y}',('8A and 9A' in one(q))==y)
check('never the word wait for strength, never gather',all('gather' not in one(q).replace('Nobody gathers first and nobody waits','') for q in (S(),S(other=500,mate=700),S(other=500))))
check('in the attack in the middle and in round 3 both stay out, with the number on',not said(S(t=1000),ON,mid=True)[0] and not said(S(t=2200),ON,round3=True)[0]);check('with the number at 0 the middle is as today',bool(said(S(t=1000),OFF,mid=True)[0]))
check('the number is for the server, the game never sees it','tank_odds' in b.SERVER)
t=b.system('general2');check('the rulebook does not change','ONE TANK DOES NOT WIN IT' not in t)
s=S();s['groups'][0]['seconds_on_zone']=8917;said(s,OFF);check('the clock: no group stands longer than the match runs',s['groups'][0]['seconds_on_zone']==700)
s=S(t=-1);s['phase']='deployment';s['groups'][0]['seconds_on_zone']=7012;b.true_clock(s);check('before the start: 0',s['groups'][0]['seconds_on_zone']==0);s=S();s['groups'][0]['seconds_on_zone']=None;b.true_clock(s);check('none stays none',s['groups'][0]['seconds_on_zone'] is None)
s=S();s['groups'][0]['pos']=None;check('a fault takes nothing away but the second form',isinstance(said(s,ON)[0],list))
print('BAD',bad);sys.exit(bad>0)
