"""v912: the attack in the middle and round 3 after Virgil V912 and V913, one test for each rule. Exit 1 when one fails"""
import sys,os,copy;sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)));import bridge as b
bad=0
def check(n,ok):
    global bad;print('ok ' if ok else 'BAD',n);bad+=not ok
Z=lambda n,p,o,k,pos,place='middle',seen=20,lane=None:dict(zone=n,points=p,owner=o,known_enemy=k,pos=pos,looked_seconds_ago=seen,place=place,lane=lane or n,contested=False,our_points_going=0)
G=lambda n,c,go,pos,wave=0,o='take',u=None:dict(group=n,units=u or {'Armor':3,'Inf':5},points=c,can_move=c,in_wave=wave,pos=pos,going_for=go,order=f'{o} {go}' if go else 'own decision',state='',enemy_near=0,friends_near=0,aa=0)
def S(G_,t=1000,zs=None):return dict(v=2,t=t,phase='battle',zones=copy.deepcopy(zs or ZS),groups=copy.deepcopy(G_),score=dict(round=2,ours=5,theirs=9,seconds_left=900),events=[],our_spawn=[0,-4],enemy_spawn=[0,4],bots=[],fires=[],decide=[])
ZS=[Z('Home',4,'ours',0,[0,-2],'our side'),Z('Bravo',2,'enemy',800,[0,0]),Z('Kilo',2,'enemy',200,[2,0]),Z('Juliett',2,'ours',0,[-2,0]),Z('Alpha',6,'enemy',0,[-2,2],'enemy side',-1,'Juliett'),Z('Golf',6,'enemy',0,[2,2],'enemy side',30,'Kilo'),Z('Hotel',4,'enemy',0,[0,2],'enemy side',30,'Bravo')]
def m(s,aims=None,beaten=None,names=None):aims={} if aims is None else aims;return b.mid_targets(s,beaten or {},aims,names),aims
# 1
w,a=m(S([G('8A',1700,'Bravo',[0,-.3],1160),G('10A',1432,'Kilo',[2,-.3],1025)]));check('1 running attacks go on, no target for them',w.endswith(' THESE GO ON, no new job: 8A (Bravo), 10A (Kilo).') and 'TARGETS' not in w)
w,_=m(S([G('8A',1700,'Alpha',[-1,1],600)]));check('1 a running attack on a zone nobody has looked at goes on too','8A (Alpha)' in w and 'TARGETS' not in w)
w,a=m(S([G('8A',1700,'Bravo',[0,-.3],300)]));check('1 less than a fifth in the wave is no running attack: it gets its own zone again','Bravo (2 points, 800 known, houses hide more, shells first): 8A takes it' in w)
# 2
s=S([G('9A',900,'Home',[1.5,-1.5],0,'hold')]);w,a=m(s);check('2 a free group gets the zone it reaches first','Kilo (2 points, 200 known, houses hide more, shells first): 9A takes it' in w)
s['groups']+= [G('7A',2500,'Home',[2,-.4],0,'hold')];s['t']=1100;w,_=m(s,a);check('2 another one is nearer now: the target stays','9A takes it' in w.split('Kilo')[1].split(';')[0] and a['9A'][0]=='Kilo')
s['t']=1299;w,_=m(s,a);check('2 up to 300 s without a wave it stays',a['9A'][0]=='Kilo');s['t']=1300;w,_=m(s,a);check('2 after 300 s without a wave it is over, and not the same again',a.get('9A',[''])[0]!='Kilo' and ('no','9A','Kilo') in a)
s=S([G('9A',900,'Kilo',[2,-.3],0)]);_,a=m(s);s['t']=1200;s['groups'][0]['in_wave']=500;m(s,a);s['t']=1480;s['groups'][0]['in_wave']=0;w,_=m(s,a);check('2 the 300 s count from the last wave','9A takes it' in w)
s['t']=1490;w,_=m(s,a,{'Kilo':1489});check('2 beaten there: the target is over','Kilo' not in w)
s=S([G('9A',900,'Kilo',[2,-.3],0)]);_,a=m(s);s['zones'][2].update(owner='ours',known_enemy=0);s['t']=1015;w,_=m(s,a);check('2 the zone is ours: the next one','Kilo' not in w and '9A' in w)
# 3
for seen,want in((-1,False),(None,False),(301,False),(300,True),(0,True)):
    z=copy.deepcopy(ZS);z[4]['looked_seconds_ago']=seen;w,_=m(S([G('9A',900,'Juliett',[-2,.2],0,'hold')],zs=z));check(f'3 Alpha, 0 known, looked at {seen} s ago: a target {want}',('Alpha' in w)==want)
z=copy.deepcopy(ZS);z[4].update(known_enemy='unknown',looked_seconds_ago=5);check('3 "unknown" never','Alpha' not in m(S([G('9A',900,'Juliett',[-2,.2],0,'hold')],zs=z))[0])
# 4
w,_=m(S([G('9A',900,'Home',[1.9,1.5],0,'hold')]));check('4 Golf lies behind Kilo, which is his: Kilo, not Golf','Golf' not in w and 'Kilo' in w);z=copy.deepcopy(ZS);z[2]['owner']='ours';w,_=m(S([G('9A',900,'Home',[1.9,1.5],0,'hold')],zs=z));check('4 Kilo is ours: Golf is open','Golf (6 points, nobody there): 9A takes it' in w)
# 6
w,_=m(S([G('8A',390,'Bravo',[1,-.2],0)]));check('6 less than half of what is known: the weaker zone beside it','Kilo' in w and '8A takes it' in w and 'Bravo' not in w)
w,_=m(S([G('8A',390,'Bravo',[-.5,-.2],0),G('9A',500,'Home',[-.6,-.6],0,'hold')]));check('6 no weaker zone in reach: in with the group next to it','8A and 9A take it together' in w or '9A and 8A take it together' in w)
w,_=m(S([G('8A',390,'Bravo',[-.5,-.2],0)]));check('6 neither: it keeps its cover','TOO WEAK where they stand, and nothing weaker in reach: 8A (Bravo)' in w and 'TARGETS' not in w)
w,_=m(S([G('8A',400,'Bravo',[-.5,-.2],0)]));check('6 half is enough','Bravo (2 points, 800 known, houses hide more, shells first): 8A takes it' in w)
z=copy.deepcopy(ZS);z[0]['known_enemy']=200;check('the only group on a threatened zone of ours stays',m(S([G('9A',900,'Home',[0,-1.8],0,'hold')],zs=z))[0]=='')
n={};m(S([G('9A',900,'Golf',[2,1.7],700)]),names=n);check('a name for the empty zone, for the tanks that need not stop',n=={'9A':'Golf'})
s=S([G('9A',900,'Kilo',[2,-.3],0)]);s['zones'][1]['owner']='ours';s['groups'][0].update(pos=None,going_for='Home');a={'x':1};check('a broken state: no list, nothing changed',m(s,a)[0]=='' and a=={'x':1})
# round 3, its own number
K=[G('8A',1700,'Bravo',[0,-.3],1160),G('9A',900,'Juliett',[-2,.2],0,'hold')]
o0=b.weak_zones(S(K,2200),{}, {}, {});o1=b.weak_zones(S(K,2200),{},{},{},keep=True);check('round 3, number 0: as live, Alpha is "0 known" and gets a group','Alpha (6 points, 0 known)' in o0 and 'THESE ATTACK' not in o0)
check('round 3, number 1: the running attack goes on, Alpha is unknown and gets nobody','THESE ATTACK ALREADY and go on, no new job: 8A (Bravo).' in o1 and 'Nobody has looked at Alpha (6 points) lately: no attack on it from this list.' in o1 and o1.count('Alpha')==1 and '8A takes' not in o1)
for v in(0,1):
    M=b.Remind();M.known=[];M.round3=True;M.own={'round3':1,'round3_by_time':1,'round3_keep_attacks':v};s=S(K,2200);s['score']['round']=3;M.lessons(s);check(f'round3_keep_attacks {v} reaches the list',('THESE ATTACK' in s['order_from_high_command'])==bool(v))
check('both numbers stay on the server','keep_attacks' in b.SERVER and 'round3_keep_attacks' not in b.by_round({'round3':1,'round3_keep_attacks':1},S(K))[0])
# V914: the lessons
def now(G_,own,zs=None,t=1000,**k):
    s=S(G_,t,zs);s.update(our_points=3000,bots=[dict(bot=i,support={},money=0,your_fund=100) for i in(7,8,9,10)]);s['zones'][0]['contested']=False;M=b.Remind();M.known=[q for q in b.skills(whole=True) if q.name.startswith(('TAKE WHAT','PROBE','ATTACK WHEN','WEAKLY','STAY','ONE TANK'))];M.own={'behind':0,**own};M.told={}
    for a,v in k.items():setattr(M,a,v)
    f=b.facts(s,{},{},M.own);return f['match'][0],f,b.reminders(s,M.known,{},{},M.own)
OPEN=copy.deepcopy(ZS);OPEN[2].update(known_enemy=0,looked_seconds_ago=-1);RUN=[G('8A',1700,'Bravo',[0,-.3],1160)]
m0,_,r0=now(RUN,{},OPEN);m1,_,r1=now(RUN,{'lessons_keep':1},OPEN)
check('lessons, number 0: as live, the group leaves its running attack for a zone nobody has looked at',any('8A leaves Bravo and takes Kilo NOW' in x for x in r0));check('lessons, number 1: silent',not any(x.startswith('TAKE WHAT') for x in r1))
OPEN[2]['looked_seconds_ago']=10;check('   looked at, but the only group attacks: silent',not any(x.startswith('TAKE WHAT') for x in now(RUN,{'lessons_keep':1},OPEN)[2]))
r=now(RUN+[G('9A',900,'Home',[1,-1.8],0,'hold')],{'lessons_keep':1},OPEN)[2];check('   looked at and a free group: that one is named','9A leaves Home and takes Kilo NOW' in ' '.join(r))
m_=now(RUN,{'lessons_keep':1,'probe_names':1})[0];check('gap: a zone with 0 known that nobody looked at is none',m_['gap'] is None or m_['gap'].zone!='Alpha')
q=copy.deepcopy(ZS);q[4]['looked_seconds_ago']=-1;q[5]['looked_seconds_ago']=-1;q[6]['looked_seconds_ago']=-1;check('   with the number at 0 it is one, as live',now(RUN,{},q)[0]['gap'] and not now(RUN,{'lessons_keep':1},q)[0]['gap'])
g9=dict(G('9A',400,'Home',[0,-.8],200,'take'),going_for='Kilo',order='take Kilo');sq=dict(G('8A',300,'Bravo',[-.2,-.3],0),units={'Inf':6},seconds_on_zone=200)
a_=now([sq,g9],{'tank_odds':1})[1]['group'];c_=now([sq,g9],{'tank_odds':1,'lessons_keep':1})[1]['group'];no=lambda f:next(x['no_win'] for x in f if x['g'].group=='8A') or '';check('ONE TANK: a group that attacks elsewhere is not called to help','9A' not in no(c_))
check('the number stays on the server','lessons_keep' in b.SERVER)
# V916, V917: one zone for a group in one question. The six recorded questions and TARS's zero (cases912.json), each with the lessons that spoke there
import json,re
CASES=json.load(open(os.path.join(os.path.dirname(os.path.abspath(__file__)),'cases912.json')));ON3={'behind':0,'tank_odds':1,'lessons_keep':1,'round3_keep_attacks':1}
def told(x,Z):
    """(group, zone or cover) of a text, as Virgil's two.py reads it, and the lessons that keep a group where it is"""
    o=[];g=r'(\d+[A-Z])'
    for p,t in((g+r' gets "take" (\w+) \(',0),(g+r' leaves .*? and takes (\w+) NOW',0),(r'^PUSH WHEN.*?: '+g+r' has .*? known at (\w+)',0),(r'^HELP A STUCK.*?: '+g+r' gathers for (\w+)',0),(g+r'(?: \(.*?\))? and '+g+r'(?: \(.*?\))? both (?:get )?"take" (\w+)',2),(g+r' keeps its cover()',1),(r'IT: '+g+r' can move.*?its attack goes on: "take" (\w+)',0)):
        for m in re.finditer(p,x):o+=[(m[1],m[3]),(m[2],m[3])] if t==2 else [(m[1],'cover')] if t==1 else [(m[1],m[2])]
    return o
def ask(c,names,own=ON3,mod=b,**k):
    M=mod.Remind();M.known=[q for q in mod.skills(whole=True) if q.name.startswith(names)];M.own=dict(own);M.told={}
    for a,v in k.items():setattr(M,a,v)
    s=copy.deepcopy(c['state']);M.lessons(s);d={}
    for x in M.now:
        for g,z in told(x,None):d.setdefault(g,set()).add(z)
    return list(M.now),d,M
for c,names in zip(CASES,(('ONE TANK','SQUADS'),('ONE TANK','SQUADS'),('PUSH WHEN','TAKE WHAT'),('HELP A','TAKE WHAT'),('HELP A','TAKE WHAT'),('HELP A','TAKE WHAT'))):
    now_,d,M=ask(c,names);check(f"{c['match']} {c['state']['t']} s, {c['who']}: one thing in one question {({g:sorted(z) for g,z in d.items()})}",bool(now_) and all(len(z)==1 for z in d.values()))
c=CASES[6];now_,d,_=ask(c,('ONE TANK','SQUADS'));g=next(q for q in c['state']['groups'] if q['group']=='8A');check('TARS 2: 0 that can move is 0, no tank for it',g['can_move']==0 and not any('SQUADS ALONE' in x and ': 8A' in x for x in now_))
q8=dict(G('8A',300,'Bravo',[-.2,-.3],0),units={'Inf':6},seconds_on_zone=200)
def one(G_,zs=None,t=1000,**k):return ask(dict(state={**S(G_,t,zs),'our_points':3000,'bots':[dict(bot=i,support={},money=0,your_fund=9) for i in(7,8,9,10)]}),('ONE TANK','SQUADS'),**k)
H=lambda **k:[q8,{**G('9A',900,'Juliett',[-.8,0],0,'hold'),**k}];far_=copy.deepcopy(ZS);far_[2]['pos']=[3,0]
check('a helper that can move helps',one(H(),far_)[1].get('9A')=={'Bravo'});check('one with 0 that can move does not',one(H(can_move=0),far_)[1].get('8A')=={'cover'});check('nor one without units',one(H(units={}),far_)[1].get('8A')=={'cover'})
r_={**q8,'in_wave':100};x=' '.join(one([r_],far_)[0]);check('3 a running attack goes on: no tank, shells, no cover','its attack goes on: "take" Bravo, Bravo stays in "fires"' in x and 'no tank on the list for 8A' in x and 'cover' not in x and 'does not go in' not in x)
near_=copy.deepcopy(ZS);near_[2].update(pos=[.9,-.3],known_enemy=200);_,d,M=one([q8],near_);near_[2]['pos']=[1.1,-.3];check('4 Kilo is named',d.get('8A')=={'Kilo'} and M.kept=={'8A':'Kilo'})
far2=copy.deepcopy(near_);far2[2]['pos']=[1.2,-.3];d2=one([q8],far2,kept={'8A':'Kilo'})[1];d3=one([q8],far2)[1];check('4 beyond 1.2 it stays when it was named, and is not named anew',d2.get('8A')=={'Kilo'} and d3.get('8A')=={'cover'})
far2[2]['known_enemy']=400;check('4 it is stronger than the group now: over',one([q8],far2,kept={'8A':'Kilo'})[1].get('8A')=={'cover'});check('4 somebody else has it: over',one([q8,G('9A',900,'Kilo',[2,.3],0)],near_,kept={'8A':'Kilo'})[1].get('8A')!={'Kilo'})
check('5 no distance in these words',' km' not in ' '.join(one([q8],near_)[0]+one(H(),far_)[0]))
two_=[{**q8,'group':'8A','can_move':500,'points':500,'pos':[.9,0]},{**q8,'group':'8B','can_move':500,'points':500,'pos':[1.1,0],'going_for':'Kilo','order':'take Kilo'}];zz=copy.deepcopy(ZS);zz[1]['known_enemy']=zz[2]['known_enemy']=900;a1=one(two_,zz)[1];check(f'1 TARS: two equal groups are not both sent to both {({g:sorted(z) for g,z in a1.items()})}',a1 and all(len(z)==1 for z in a1.values()) and a1==one(two_,zz)[1])
ww=[{**G('8A',900,'Bravo',[0,-.3],500),'state':'wave of 5 worth 500'},{**G('9A',800,'Bravo',[0,-.9],0),'state':'gathers 100 of 800'}]
def whole(own):return any(x.startswith('WAIT FOR') for x in ask(dict(state={**S(ww),'our_points':3000,'bots':[dict(bot=8,support={}),dict(bot=9,support={})]}),('WAIT FOR',),own)[0])
check('6 WAIT FOR THE WHOLE WAVE: said with the numbers at 0, silent with lessons_keep',whole({'behind':0}) and not whole({'behind':0,'lessons_keep':1}))
st_=[{**G('9A',900,'Kilo',[2,-.3],0),'state':'gathers 100 of 900','seconds_on_zone':400}];un=copy.deepcopy(ZS);un[2].update(known_enemy=0,looked_seconds_ago=-1);hs=lambda own,z_:any(x.startswith('HELP A') for x in ask(dict(state={**S(st_,1000,z_),'our_points':3000,'bots':[dict(bot=9,support={})]}),('HELP A',),own)[0])
check('V917 HELP A STUCK GROUP: nobody is called to a zone nobody has looked at',hs({'behind':0},un) and not hs({'behind':0,'lessons_keep':1},un));un[2]['looked_seconds_ago']=100;check('   looked at: it speaks',hs({'behind':0,'lessons_keep':1},un))
# V916 7: round 3 leaves nobody over
def r3(G_,zs=None,late=None,t=2200):s=S(G_,t,zs);s['score'].update(round=3,seconds_left=500);return b.weak_zones(s,{},{} if late is None else late,{},keep=True)
R3=copy.deepcopy(ZS);[q.update(looked_seconds_ago=-1) for q in R3[4:]]      # no open zone somebody has looked at: those come first
x=r3([G('8A',500,'Bravo',[0,-.3],0),G('10A',2000,'Kilo',[2,-.3],1500)],R3);check('7 half of what is known: its own zone','MORE TARGETS: ' in x and 'Bravo (2 points, 800 known): 8A takes it, shells first' in x and '10A takes' not in x)
x=r3([G('8A',380,'Bravo',[0,-.3],0),G('9A',450,'Bravo',[-.3,-.5],0,'hold'),G('10A',2000,'Kilo',[2,-.3],1500)],R3);check('7 less than half: with the group next to it','Bravo (2 points, 800 known): 9A and 8A take it together' in x or 'Bravo (2 points, 800 known): 8A and 9A take it together' in x)
un=copy.deepcopy(R3);un[1]['known_enemy']=3000;un[3].update(owner='enemy',known_enemy=350);x=r3([G('8A',380,'Bravo',[0,-.3],0),G('10A',2000,'Kilo',[2,-.3],1500)],un);check('7 alone and too weak: the nearest weaker zone somebody has looked at','Juliett (2 points, 350 known): 8A takes it' in x and 'Nobody has looked at Alpha (6 points), Golf (6 points), Hotel (4 points) lately: no attack on them' in x and x.count('Alpha')==1)
L_={};r3([G('8A',500,'Bravo',[0,-.3],0),G('10A',2000,'Kilo',[2,-.3],1500)],R3,L_);check('7 the name is kept for the next question',L_.get('8A',[''])[0]=='Bravo')
M=b.Remind();M.known=[q for q in b.skills(whole=True) if q.name.startswith(('ONE TANK','TANKS NEED'))];M.own={**ON3,'round3':1,'round3_by_time':1};M.round3=True;s=S([G('8A',500,'Bravo',[0,-.3],0)],2200);s['score'].update(round=3,seconds_left=500);M.lessons(s);a_=M.attack_list(s,dict(M.slow),dict(M.named));check('the list looked up before the reminders is the one he reads',s['order_from_high_command'].endswith(a_) and a_!='')
M=b.Remind();M.known=b.skills(whole=True);M.own={};s1=S(RUN);s1.update(bots=[dict(bot=8,support={})],our_points=3000);s2=copy.deepcopy(s1);M.beaten={};M.lessons(s1);y=b.reminders({**s2,'beaten_at':{}},M.known,{},{},{});check('all numbers 0: the reminders are the old ones',M.now==y[:2] or M.now[:2]==y[:2])
# V922, the five of TARS #903
dark=lambda *n:[{**q,'looked_seconds_ago':-1,'known_enemy':0} if q['zone'] in n else q for q in copy.deepcopy(ZS)]
x=r3([G('8A',1700,'Home',[0,-2],0),G('9A',900,'Home',[1,-2],0)],dark('Alpha','Golf'));best=x.split('BEST TARGETS in this order: ')[1].split('. ')[0]
check('V922 1: the four places go to zones somebody has looked at',[w.split(' (')[0] for w in best.split('; ')]==['Hotel','Kilo','Bravo'] and 'unknown' not in x and 'Nobody has looked at Alpha (6 points), Golf (6 points) lately: no attack on them from this list.' in x)
x=r3([G('8A',500,'Home',[0,-2],0),G('9A',900,'Alpha',[-2,1.8],500)],[q for q in dark('Alpha','Golf','Hotel') if q['zone'] not in('Bravo','Kilo')])
check('V922 1: no target at all: points, the attack that goes on, and nobody is sent',x.startswith('ZONE POINTS NOW') and 'BEST TARGETS' not in x and 'MORE TARGETS' not in x and 'takes' not in x and 'next group' not in x and 'THESE ATTACK ALREADY and go on, no new job: 9A (Alpha).' in x and 'no attack on them' in x and x.count('Alpha')==1)
off_=b.weak_zones({**S([G('8A',1700,'Home',[0,-2],0)],t=2250,zs=dark('Alpha')),'score':dict(round=3,ours=5,theirs=9,seconds_left=450)},{},{},{});check('V922 1: with the number at 0 as before','Alpha (6 points, unknown)' in off_ or 'Alpha (6 points, 0 known)' in off_)
# 2
gs=[G('10A',500,'Home',[0,-1],0),G('8A',500,'Home',[0,-1],0),G('9A',500,'Home',[0,-1],0),G('9B',500,'Bravo',[0,-.3],0)];check('V922 2: round 3 and the middle, the same whatever the order of the groups',r3(gs)==r3(gs[::-1])==r3(gs[2:]+gs[:2]) and m(S(gs))[0]==m(S(gs[::-1]))[0]==m(S(gs[2:]+gs[:2]))[0])
# 4
Q=[Z('Home',4,'ours',0,[0,-2],'our side'),Z('Bravo',2,'enemy',1500,[0,0]),Z('Kilo',2,'enemy',700,[1,0])];a_=G('8A',500,'Bravo',[0,-.3],0);b_=G('8B',300,'Kilo',[1,-.3],0);t_={}
x=b.mid_targets(S([a_,b_],t=950,zs=Q),{},{},{},t_);check('V922 4: the helper goes in and is not told to keep its cover','8B and 8A take it together' in x or '8A and 8B take it together' in x);check('V922 4: its name stands nowhere else',x.count('8A')==1 and 'TOO WEAK' not in x and t_=={'8A':'Kilo','8B':'Kilo'})
# 5
class BadInt(int):
    def __format__(self,f):raise ValueError('a fault in the text')
for name,f in(('round 3',lambda s,t_:b.weak_zones(s,{},{},{},True,t_)),('middle',lambda s,t_:b.mid_targets(s,{},{},{},t_))):
    s_=S([G('8A',1700,'Kilo',[2,-.3],0)],t=2250);s_['zones'][2]['points']=BadInt(2);s_['score'].update(round=3,seconds_left=450);t_={};check(f'V922 5: a fault in the text, {name}: nobody is reserved',f(s_,t_)=='' and t_=={})
# 3: what cannot be worked out is not "strong enough"
T9=dict(tank_odds=1,lessons_keep=1,round3_keep_attacks=1,behind=0);KN9=[k for k in b.skills(whole=True) if k.name.startswith(b.SQUADS)]
def two(seen=20,wave=0,gone=(),can=500):
    zs=[dict(Z('Bravo',2,'enemy',900,[0,0])),dict(Z('Kilo',4,'enemy',0 if seen<0 else 100,[3,0],seen=seen)),dict(Z('Home',4,'ours',0,[0,-2],'our side'))];g=lambda n,c,to,pos,w=0:{**G(n,c,to,pos,w,u={'Inf':5}),'seconds_on_zone':300,'state':'fights'}
    s_=S([g('8A',can,'Bravo',[0,-.3]),g('8B',500,'Kilo',[3,-.3],wave)],t=500,zs=zs);[q.pop('pos') for q in s_['groups'] if q['group'] in gone];M=b.Remind();M.known=KN9;M.own=dict(T9);M.lessons(s_);return M.now
x=two();check('V922 3: the other group of that bot, its zone looked at: the tank is for it',len(x)==1 and x[0].startswith('ONE TANK') and 'The tank is for 8B at Kilo' in x[0])
x=two(seen=-1);check('V922 3: nobody has looked at its zone: no tank for it',len(x)==1 and x[0].startswith('ONE TANK') and 'The tank is for' not in x[0]);x=two(seen=-1,wave=300);check('V922 3: but when it attacks there, yes','The tank is for 8B at Kilo' in x[0])
check('V922 3: a group without a place: neither SQUADS ALONE nor ONE TANK',two(gone=('8A',))==[] and two(gone=('8B',))==[])
print('BAD',bad);sys.exit(bad>0)
