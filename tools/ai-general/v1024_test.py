"""entries by build (V1024 C)"""
import json,copy,arty,bridge as b
n=bad=0
def check(t,ok):
    global n,bad;n+=1
    if not ok:bad+=1;print('BAD',t)
raw=json.load(open('arty-cards.json'));old={k:v for k,v in raw.items() if k[0]!='@'};S=lambda x:arty.cards(build=x)
for x in(None,0,609,615,626,631):check(f'{x}: the plain file',S(x)==old and S(x)['DE PzH 2000']['smoke'] is True)
for x in(632,633,700):check(f'{x}: no smoke on the PzH, all else the same',S(x)['DE PzH 2000']=={**old['DE PzH 2000'],'smoke':False} and {k:v for k,v in S(x).items() if k!='DE PzH 2000'}=={k:v for k,v in old.items() if k!='DE PzH 2000'})
T={'a':1,'b':2,'@10':{'a':5,'c':6},'@20':{'a':7,'not':[25]}};check('marks in order',[arty.of_build(T,x) for x in(None,9,10,19,20,25,26,'20',True)]==[{'a':1,'b':2},{'a':1,'b':2},{'a':5,'b':2,'c':6},{'a':5,'b':2,'c':6},{'a':7,'b':2,'c':6},{'a':5,'b':2,'c':6},{'a':7,'b':2,'c':6},{'a':1,'b':2},{'a':1,'b':2}])
r=b.reach_of;check('reach',[r(x).get('DE Skyranger 30') for x in(None,626,631,632)]==[1000,1000,1000,1100] and [r(x).get('UK Tracked Rapier TOTE') for x in(631,632)]==[None,1100] and not any(k[0]=='@' for x in(None,632) for k in r(x)))
A=arty.Arty();st=lambda build:dict(v=2,t=400,build=build,bots=[dict(bot=8,deck='Arty: tube artillery = DE PzH 2000 270 max 2; Inf: line infantry = Jaeger 60 max 8 (7 men)',unit_limits={},support={})])
A.learn(st(626));x=A.card['DE PzH 2000']['smoke'];A.learn(st(632));check('a match takes the card of its build',x is True and A.card['DE PzH 2000']['smoke'] is False and 'DE PzH 2000' in A.deck[8])
# he never sees the table: the state after lessons() has no new field
H='attack helicopter';base=dict(v=2,t=700,phase='battle',events=[],our_spawn=[1,1],enemy_spawn=[9,9],zones=[dict(zone='Alpha',points=2,owner='enemy',place='middle',pos=[4,4],known_enemy=0,looked_seconds_ago=5)],groups=[dict(group='8A',units={'Armor':3},points=900,can_move=900,in_wave=0,pos=[3,3],going_for='Alpha',order='take Alpha',state='fights',aa=0)],bots=[dict(bot=8,deck='AA: short-range SAM = DE Skyranger 30 170 max 2, M6 Linebacker 100 max 3; Armor: medium tank = X 200 max 2',unit_limits={},support={'AA':3})],fires=[],enemy_army={H:[2,0,5]},our_points=900,known_enemy_total=100)
for build,want in((626,None),(632,'DE Skyranger 30 (reaches 2,200 m)')):
    R=b.Remind();R.own={'x':0};s=copy.deepcopy({**base,'build':build});R.lessons(s);txt=' '.join(R.now);check(f'{build}: no table in what he reads',not {'aa_reach','build'}&set(s));check(f'{build}: {txt[:200]}',want is None and 'DE Skyranger 30 (reaches 2,200 m)' not in txt or want is not None and want in txt)
print('BAD',bad,'of',n)
