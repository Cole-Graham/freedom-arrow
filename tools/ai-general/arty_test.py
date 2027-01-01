"""arty.py: the floors, the hold, more than the floor, early, shells before the attack, faults. Exit 1 when one fails"""
import sys,os,json,copy;sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)));import arty
bad=0
def check(n,ok):
    global bad;print('ok ' if ok else 'BAD',n);bad+=not ok
ON={'arty_floors':1};D='Arty: rocket artillery = 9K51 Grad 160 max 2, 9K58 Smerch 250 max 2 | tube artillery = 2S23 Nona-SVK 65 max 3, 2S19M1 Msta-S 140 max 3, 2S1 Gvozdika 80 max 4; Inf: line infantry = Motostrelki 60 max 8 (7 men); AA: AA infantry = PZRK Verba 50 max 6 (4 men, no anti-tank weapon), Stinger team 50 max 6 (4 men) | AA gun = M163 PIVADS 75 max 4 (guns only: guards a long-range SAM, not for the front), ZSU 70 max 2 | long-range SAM = Patriot PAC-3 205 max 3 | short-range SAM = SLAMRAAM 110 max 4; Air: strike plane = Il-76 strike plane 300 max 2 | fighter = Su-57D 300 max 2, F-35A 300 max 2'
NO_M='Arty: tube artillery = M109A6 Paladin 130 max 2, LAV-M 60 max 3; Inf: line infantry = Marines 70 max 8 (7 men)';NO_H='Arty: rocket artillery = 9K51 Grad 160 max 2, 9K58 Smerch 250 max 2 | tube artillery = 2S9 Nona-S 60 max 3; Inf: x = Motostrelki 60 (7 men)'
def st(t,fund=100,lim=None,alive=None,deck=D,bots=(8,),zk=900,order='take Alpha'):
    lim=lim or {};n=sum(int(v.split()[0]) for k,v in lim.items());return dict(v=2,t=t,phase='battle',our_income_factor=1.5,zones=[dict(zone='Alpha',owner='enemy',known_enemy=zk,points=2),dict(zone='Bravo',owner='ours',known_enemy=0,points=4)],groups=[dict(group=f'{b}A',order=order,going_for='Alpha') for b in bots],
        bots=[dict(bot=b,deck=deck,your_fund=fund,unit_limits=dict(lim),support={'Arty':n if alive is None else alive}) for b in bots])
L=lambda b,*u:[dict(bot=b,unit=x,ride='',count=1,group='A') for x in u]
def run(s,buy,tune=ON,a=None,spare=(),alone=None,**k):a=a or arty.Arty();ans=dict(buy=copy.deepcopy(buy),fires=[],jobs=[],**k);r=a.step(s,ans,tune,spare,alone);return ans,r,a
u=lambda ans:[q['unit'] for q in ans['buy']];M3={'2S23 Nona-SVK':'2 of 3 used, 1 left'}
check('switch off: nothing',run(st(1000),L(8,'Motostrelki'),{})[1] is None and u(run(st(1000),L(8,'Motostrelki'),{})[0])==['Motostrelki'])
a,r,_=run(st(660,lim=M3),L(8,'Motostrelki','Motostrelki'));check('11:00, two mortars, no piece: the launcher is due, the squads wait',u(a)==['9K58 Smerch'] and '2 held' in r['saves']['8'])
a,r,_=run(st(660,300,lim=M3),L(8,'Motostrelki'));check('the fund is enough: it stands first, the squad behind it',u(a)==['9K58 Smerch','Motostrelki'] and '8' in r['first'])
check('a minute earlier: not yet',u(run(st(600,lim=M3),L(8,'Motostrelki'))[0])==['Motostrelki'])
a,_,_=run(st(700,lim=M3),L(8,'Motostrelki','9K51 Grad'));check('he names a launcher: his, not mine',u(a)==['9K51 Grad'])
a,_,_=run(st(700,lim={**M3,'9K58 Smerch':'1 of 2 used, 1 left'}),L(8,'Motostrelki'));check('the launcher stands: the howitzer with reach, not the cheapest',u(a)==['2S19M1 Msta-S'])
full={**M3,'9K58 Smerch':'1 of 2 used, 1 left','2S19M1 Msta-S':'1 of 3 used, 2 left'};check('floor of 15 min reached: his list as it is',u(run(st(1000,lim=full),L(8,'Motostrelki'))[0])==['Motostrelki'])
check('at 26:00 the second step begins',u(run(st(1560,lim=full),L(8,'Motostrelki'))[0])==['9K58 Smerch'] and u(run(st(1559,lim=full),L(8,'Motostrelki'))[0])==['Motostrelki'])
check('one piece lost: replaced',len(u(run(st(1000,lim=full,alive=2),L(8,'Motostrelki'))[0]))==1)
gone={**full,'9K58 Smerch':'2 of 2 used, NONE LEFT','9K51 Grad':'2 of 2 used, NONE LEFT'};check('no launcher left in the deck: a howitzer makes it up',u(run(st(1000,lim=gone,alive=2),L(8,'Motostrelki'))[0])[0] in('2S19M1 Msta-S','9K58 Smerch','2S23 Nona-SVK') and arty.Arty().floor(1000,arty.NAMES)==1)
x=arty.Arty();s=st(1000,lim={'LAV-M':'2 of 3 used, 1 left'},deck=NO_M);check('deck without MLRS: Paladin',u(run(s,L(8,'Marines'))[0])==['M109A6 Paladin']);s=st(1000,lim={'LAV-M':'2 of 3 used, 1 left','M109A6 Paladin':'1 of 2 used, 1 left'},deck=NO_M);check('and a second one: two pieces at 15 min',u(run(s,L(8,'Marines'))[0])==['M109A6 Paladin'])
s=st(1000,lim={'LAV-M':'2 of 3 used, 1 left','M109A6 Paladin':'2 of 2 used, NONE LEFT'},deck=NO_M);check('two Paladins: enough',u(run(s,L(8,'Marines'))[0])==['Marines'])
s=st(1000,lim={'2S9 Nona-S':'2 of 3 used, 1 left','9K58 Smerch':'1 of 2 used, 1 left'},deck=NO_H);check('deck without howitzers: a second launcher',u(run(s,L(8,'Motostrelki'))[0])==['9K58 Smerch'])
check('mortars from 3:00: two with smoke',u(run(st(200,20),L(8,'Motostrelki'))[0])==['2S23 Nona-SVK'] and u(run(st(300,20,lim={'2S23 Nona-SVK':'1 of 3 used, 2 left'}),L(8,'Motostrelki'))[0])==['2S23 Nona-SVK'] and u(run(st(200,lim=M3),L(8,'Motostrelki'))[0])==['Motostrelki'] and u(run(st(170),L(8,'Motostrelki'))[0])==['Motostrelki'])
a,_,_=run(st(1000,lim=full),L(8,'Motostrelki','9K58 Smerch'));check('more than the floor, his wish: it gets the hold',u(a)==['9K58 Smerch'])
A=arty.Arty();run(st(1000,lim=full),L(8,'Motostrelki'),a=A);more={**full,'9K58 Smerch':'2 of 2 used, NONE LEFT'};run(st(1012,lim=more),L(8,'Motostrelki'),a=A);a,_,_=run(st(1024,lim=more),L(8,'Motostrelki','2S19M1 Msta-S'),a=A);check('the next wish waits until the share is paid back',u(a)==['Motostrelki','2S19M1 Msta-S'])
run(st(1385,lim=more),L(8,'Motostrelki'),a=A);a,_,_=run(st(1400,lim=more),L(8,'Motostrelki','2S19M1 Msta-S'),a=A);check('six minutes later it goes',u(a)==['2S19M1 Msta-S'])
a,r,_=run(st(400,lim=M3,bots=(8,9)),L(8,'9K58 Smerch')+L(9,'9K58 Smerch','Motostrelki'));check('early: one launcher in the team',u(a)==['9K58 Smerch','Motostrelki'] and r['early']==['9 9K58 Smerch'])
a,_,_=run(st(1000,lim=M3),L(8,'Motostrelki','Su-57D','PZRK Verba'),spare={'su-57d','PZRK Verba'});check('a plane, and AA against a helicopter, are not held',u(a)==['Su-57D','PZRK Verba','9K58 Smerch'])
for n in(2,4):
    b=tuple(range(8,8+n));a,r,_=run(st(1000,lim=M3,bots=b),[q for i in b for q in L(i,'Motostrelki')]);check(f'{n} bots: each its own',u(a)==['9K58 Smerch']*n)
a,r,_=run(st(1000,lim=full),[]);check('shells before the attack: the zone with wait',a['fires']==[{'zone':'Alpha','wait':True}] and r['shells_first']==['Alpha'])
check('under 400 known, no piece alive, held zone: no word about shells',run(st(1000,lim=full,zk=300),[])[0]['fires']==[] and run(st(1000,lim=M3),[])[0]['fires']==[] and run(st(1000,lim=full,order='hold Alpha'),[])[0]['fires']==[])
a,r,_=run(st(1000,lim=full,order='hold Alpha'),[],override=dict(group='8A',zone='Alpha',task='take'));check('an attack ordered in this very answer counts',a['fires']==[{'zone':'Alpha','wait':True}])
s=st(1000);s['bots'][0]['unit_limits']={'9K58 Smerch':'many'};a,r,A=run(s,L(8,'Motostrelki'));check('a fault: off, his answer untouched',r['off'] and u(a)==['Motostrelki'] and A.step(st(1100),a,ON)=={'off':A.off})
t=arty.Arty().told(st(1000,lim=M3),ON);check('what he reads',t=={'8':{'alive':'0 MLRS, 0 howitzer, 2 mortar','least_now':'1 MLRS, 1 howitzer, 2 mortar','heaviest_first':'MLRS: 9K58 Smerch, 9K51 Grad; howitzer: 2S19M1 Msta-S, 2S1 Gvozdika','due':'9K58 Smerch (250)'}});check('not in the deployment phase',run({**st(1000),'phase':'deployment'},L(8,'Motostrelki'))[1] is None)
# the heaviest first (V743)
K=arty.Arty();h=lambda d,k:K.heavy(d,k);check('howitzers: 203 before 152 before 122',h({'2S19M1 Msta-S':140,'2S7M Malka':220,'2S1 Gvozdika':80},'howitzer')==['2S7M Malka','2S19M1 Msta-S','2S1 Gvozdika']);check('the same weight: the cheapest that reaches',h({'M109A7 Paladin':270,'M109A6 Paladin':130,'FA M1299 Iron Thunder':310},'howitzer')[0]=='M109A6 Paladin' and h({'2S3M1 Akatsia':80,'2S19M1 Msta-S':140},'howitzer')==['2S19M1 Msta-S','2S3M1 Akatsia'])
check('every launcher and howitzer has a weight',all(len(c.get('weight',[]))==2 for c in K.card.values() if c['kind'] in arty.BIG))
a,_,_=run(st(890,0,lim=M3),L(8,'Motostrelki'));check('10 s before 15:00 and nothing saved: the lighter one that is there first',u(a)==['9K51 Grad']);a,_,_=run(st(700,0,lim=M3),L(8,'Motostrelki'));check('200 s before it: the heavy one',u(a)==['9K58 Smerch'])
a,_,_=run(st(1000,0,lim={**full,'9K58 Smerch':'2 of 2 used, NONE LEFT','2S19M1 Msta-S':'0 of 3 used, 3 left'}),L(8,'Motostrelki'));check('the heavy ones gone: the next kind',u(a)==['2S19M1 Msta-S'])
a,_,_=run(st(1800,200,lim={**M3,'9K51 Grad':'1 of 2 used, 1 left','2S19M1 Msta-S':'2 of 3 used, 1 left'}),L(8,'Motostrelki'));check('a light one stood first, the next is the heavy one',u(a)==['9K58 Smerch'])
# V752
a,_,_=run(st(1000,lim=full),[],);f=lambda w,**k:(lambda ans:(arty.Arty().step({**st(1000,lim=full),**k},ans,ON),ans['fires'])[1])(dict(buy=[],fires=w,jobs=[]))
check('he writes "wait": false himself: it stays',f([{'zone':'Alpha','wait':False}])==[{'zone':'Alpha','wait':False}]);check('he names the zone without a word on waiting: the default waits',f([{'zone':'Alpha'}])==[{'zone':'Alpha','wait':True}])
check('no gun in reach: it goes at once',f([],fires=[{'zone':'Alpha','state':'out of range by 0.9 km, the gun is moving up'}])==[])
P='Arty: rocket artillery = PLA Catalogue PHL-191 / AR3 225 max 2 | tube artillery = PLA Catalogue PCL-09 75 max 3, PLA PLZ-05 260 max 3; Inf: x = PLA Rifle 60 (7 men)';a,_,_=run(st(1000,deck=P,lim={}),L(8,'PLA Rifle'),tune={**ON,'mortar_floor':0});check('only the PHL-191 in the deck: howitzers make the number, the heavy one first',u(a)==['PLA PLZ-05'])
a,_,_=run(st(1000,deck=P,lim={'PLA PLZ-05':'2 of 3 used, 1 left'}),L(8,'PLA Rifle'),tune={**ON,'mortar_floor':0});check('two of them: the floor of 15:00 is reached',u(a)==['PLA Rifle'])
a,_,_=run(st(1000,deck=P,lim={'PLA PLZ-05':'2 of 3 used, 1 left'}),L(8,'PLA Catalogue PHL-191 / AR3'),tune={**ON,'mortar_floor':0});check('he asks for the PHL-191: not taken from him',u(a)==['PLA Catalogue PHL-191 / AR3'])
a,r,A=run(st(1000,deck=P,lim={'PLA Catalogue PHL-191 / AR3':'2 of 2 used, NONE LEFT','PLA PLZ-05':'1 of 3 used, 2 left'}),L(8,'PLA Rifle'),tune={**ON,'mortar_floor':0});check('two PHL-191 stand: counted as alive, not for the minimum, a second howitzer is due',not A.off and u(a)==['PLA PLZ-05'])
# V753: a saving never stands still
A=arty.Arty();S3=lambda t,f=100:st(t,f,lim=M3);r0=[run(S3(t),L(8,'Motostrelki'),a=A) for t in range(700,1060,15)];k=[t for t,(a,r,_) in zip(range(700,1060,15),r0) if r and r.get('let_through')];check(f'300 s without the piece: once his list as he wrote it, then it saves again {k}',k==[1000] and u(r0[20][0])==['Motostrelki'] and u(r0[21][0])==['9K58 Smerch'] and '300 s' in r0[20][1]['let_through']['8'])
A=arty.Arty();[run(S3(t),L(8,'Motostrelki'),a=A) for t in range(700,940,15)];run(S3(945,260),L(8,'Motostrelki'),a=A);r=run(S3(1005),L(8,'Motostrelki'),a=A)[1];check('the fund was full in between: the clock starts anew',not r.get('let_through'))
# V918 1: the clock is the bot's, not the piece's; 2: a release with nothing to release stays open
A=arty.Arty();[run(S3(t),L(8,'Motostrelki'),a=A) for t in range(700,960,15)];O1={**M3,'9K58 Smerch':'1 of 2 used, 1 left'};k=[t for t in range(960,1400,15) if (run(st(t,20,lim=O1),L(8,'Motostrelki'),a=A)[1] or {}).get('let_through')];check(f'a piece came and the next one is due: the clock runs on {k}',k==[1005,1305])
A=arty.Arty();Y={**ON,'mortar_always':1};steps=((700,{}),(850,M3),(980,{**M3,'9K58 Smerch':'1 of 2 used, 1 left'}));k=[];longest=0;last=700
for t in range(700,1700,15):
    lim=[l for a_,l in steps if t>=a_][-1];a,rr,_=run(st(t,30,lim=lim),L(8,'Motostrelki'),Y,a=A)
    if 'Motostrelki' in u(a):last=t;k.append(t)
    longest=max(longest,t-last)
check(f'mortar, launcher, howitzer one after the other: other lines at {k}, never longer than {longest} s without',k==[1000,1300,1600] and longest<=300)
for name,lim,y in(('gun',M3,ON),('mortar',{},Y)):
  for what,l,sp in(('an empty list',(),()),('a plane alone',('Su-57D',),('Su-57D',)),('a piece alone',('2S19M1 Msta-S',),())):
    A=arty.Arty();o=[run(st(t,30,lim=lim),L(8,*l),y,a=A,spare=sp)[1] for t in range(700,1201,20)];a,rr,_=run(st(1220,30,lim=lim),L(8,*l,'Motostrelki'),y,a=A,spare=sp);b_,r2,_=run(st(1240,30,lim=lim),L(8,*l,'Motostrelki'),y,a=A,spare=sp)
    check(f'{name}, {what} for 500 s: nothing is released, the first list with a squad goes through, then it saves again',not any((q or {}).get('let_through') for q in o) and u(a)==[*l,'Motostrelki'] and 'let_through' in rr and 'Motostrelki' not in u(b_) and 'let_through' not in r2)
A=arty.Arty();q=[run(st(t,30,lim=M3,bots=(8,9)),L(8,'Motostrelki')+(L(9,'Motostrelki') if t>=1100 else []),a=A)[1].get('let_through',{}) for t in range(700,1261,20)];check('each bot has its own clock',[sorted(x) for x in q if x]==[['8'],['9']])
a,_,_=run(st(2200,lim=full),[],tune={**ON,'arty_wait':0});check('round 3 (arty_wait 0): shells on the zone, nobody waits',a['fires']==[{'zone':'Alpha','wait':False}])
a,r,_=run(st(2200,100,lim={}),L(8,'Motostrelki','2S19M1 Msta-S'),tune={**ON,'arty_make_up':0});check('V758, round 3: nothing is held, his list stays as he wrote it',u(a)==['Motostrelki','2S19M1 Msta-S'] and 'saves' not in (r or {}));_A=arty.Arty();_t=_A.told(st(2200,100,lim={}),{**ON,'arty_make_up':0});check('and the state names no least and nothing due',not _A.off and all('least_now' not in v and 'due' not in v and 'alive' in v for v in _t.values()))
# one mortar always (Osama 31 Dec 2026, 21:11; V785)
AL={'mortar_always':1};DM='Arty: rocket artillery = 9K58 Smerch 250 max 2 | tube artillery = 2S4 Tulpan 55 max 2, 2S23 Nona-SVK 65 max 3, 2S41 Drok 60 max 2; Inf: line infantry = Motostrelki 60 max 8 (7 men)'
a,r,_=run(st(400,20,deck=DM),L(8,'Motostrelki'),AL);check('no mortar lives: the cheapest with smoke first, the rest waits, also with arty_floors 0',u(a)==['2S41 Drok'] and r=={'mortar_always':{'8':'2S41 Drok 60'}} and a['fires']==[])
a,_,_=run(st(400,90,deck=DM),L(8,'Motostrelki'),AL);check('the fund is enough: it stands first, the others stay',u(a)==['2S41 Drok','Motostrelki'])
check('one with smoke lives: his list as it is',u(run(st(400,lim={'2S41 Drok':'1 of 2 used, 1 left'},deck=DM),L(8,'Motostrelki'),AL)[0])==['Motostrelki']);check('a Tulpan has no smoke and does not count',u(run(st(400,20,lim={'2S4 Tulpan':'1 of 2 used, 1 left'},deck=DM),L(8,'Motostrelki'),AL)[0])==['2S41 Drok'])
A=arty.Arty();l1={'2S41 Drok':'1 of 2 used, 1 left'};run(st(400,20,deck=DM),[],AL,A);run(st(415,20,lim=l1,alive=0,deck=DM),[],AL,A);check('just bought, not in the count yet: no second one',run(st(430,20,lim=l1,alive=0,deck=DM),L(8,'Motostrelki'),AL,A)[1] is None);run(st(440,20,lim={'2S41 Drok':'2 of 2 used, NONE LEFT'},alive=1,deck=DM),[],AL,A);check('lost again and that card is used up: the next one',u(run(st(500,20,lim={'2S41 Drok':'2 of 2 used, NONE LEFT'},alive=0,deck=DM),[],AL,A)[0])==['2S23 Nona-SVK'])
A=arty.Arty();run(st(400,lim=l1,deck=DM),[],AL,A);check('lost later: bought again at once',u(run(st(700,20,lim=l1,alive=0,deck=DM),L(8,'Motostrelki'),AL,A)[0])==['2S41 Drok'])
d={**st(0,deck=DM),'phase':'deployment'};check('the opening: it comes first and nothing is held',u(run(d,L(8,'Motostrelki','Motostrelki'),AL)[0])==['2S41 Drok','Motostrelki','Motostrelki']);check('the opening: he has one on his list',u(run(d,L(8,'Motostrelki','2S23 Nona-SVK'),AL)[0])==['Motostrelki','2S23 Nona-SVK']);check('the opening with the floors only: as before',run(d,L(8,'Motostrelki'))[1] is None)
s=st(400,deck=DM,alive=1);s['bots'][0]['unit_limits']={};check('artillery stands and the state does not say which: no guess',run(s,L(8,'Motostrelki'),AL)[1] is None);check('in round 3 too',u(run(st(2200,20,deck=DM),L(8,'Motostrelki'),{**AL,'arty_floors':1,'arty_make_up':0})[0])==['2S41 Drok'])
a,_,_=run(st(660,20,deck=D),L(8,'Motostrelki'),{**ON,**AL});check('with the floors: the mortar before the launcher',u(a)==['2S23 Nona-SVK']);check('the number stays on the server','mortar_always' in arty.NAMES)
# "a mortar" is one that aims quickly (Osama 31 Dec 2026, 22:00; V805)
DP='Arty: tube artillery = PLA Catalogue PLL-09 80 max 3, PLA PLZ-10 95 max 2; Inf: line infantry = Motostrelki 60 max 8 (7 men)';DS='Arty: tube artillery = PLA Catalogue PLL-09 80 max 3; Inf: line infantry = Motostrelki 60 max 8 (7 men)';P1={'PLA Catalogue PLL-09':'1 of 3 used, 2 left'}
check('the quick one, not the cheaper slow one',u(run(st(400,20,deck=DP),L(8,'Motostrelki'),AL)[0])==['PLA PLZ-10']);check('a slow one that lives does not count',u(run(st(400,20,lim=P1,deck=DP),L(8,'Motostrelki'),AL)[0])==['PLA PLZ-10'])
a,r,_=run(st(400,20,deck=DS),L(8,'Motostrelki'),AL);check('a deck without a quick one: said, nothing bought in its place',u(a)==['Motostrelki'] and r=={'no_quick_mortar':[8]});check('with mortar_aim 15 it counts again',u(run(st(400,20,deck=DS),L(8,'Motostrelki'),{**AL,'mortar_aim':15})[0])==['PLA Catalogue PLL-09'])
check('the floor of two counts quick ones only',u(run(st(400,20,lim=P1,deck=DP),L(8,'Motostrelki'),ON)[0])==['PLA PLZ-10'] and u(run(st(400,20,lim={'PLA Catalogue PLL-09':'2 of 3 used, 1 left'},deck=DS),L(8,'Motostrelki'),ON)[0])==['Motostrelki'])
check('he names the slow one himself: his line stays',u(run(st(400,400,deck=DP),L(8,'PLA Catalogue PLL-09'),AL)[0])==['PLA PLZ-10','PLA Catalogue PLL-09']);check('every card has its aim',all(isinstance(c.get('aim'),(int,float)) for c in arty.cards().values()))
# V902 3, V907 2: the one tank before the gun, for the group SQUADS ALONE named in this answer
DT='Armor: heavy tank = T-90M 290 max 3, T-72B3 190 | medium tank = T-80BVM 250 max 2; '+D;X={8:'8A'}
def tk(t,tank=0,lim=M3,fund=100,sup=0):s=st(t,fund,lim=lim,deck=DT);s['bots'][0]['support']['Armor']=sup;s['groups'][0]['units']={'Inf':4,**({'Armor':tank} if tank else {})};return s
A=arty.Arty();A.learn(tk(600));check('the tanks of a deck',{n for n,v in A.names[8].items() if v[2]=='Armor'}=={'T-90M','T-72B3','T-80BVM'})
A=arty.Arty();a,r,_=run(tk(660),L(8,'T-90M'),a=A,alone=X);check('the lesson came, one line, a tank: it goes first, no gun before it',u(a)==['T-90M'] and r.get('tank_first')=={'8':'T-90M'} and 'saves' not in r)
a,r,_=run(tk(900),L(8,'T-90M'),a=A);check('again in the next answers, the lesson comes once a minute only',u(a)==['T-90M'])
a,r,_=run(tk(960),L(8,'T-90M'),a=A,alone=X);check('after 300 s its time is over: the gun is due',u(a)==['9K58 Smerch'])
a,r,_=run(tk(1190),L(8,'T-90M'),a=A,alone=X);check('300 s for the gun from the last time the tank went through',u(a)==['9K58 Smerch']);a,r,_=run(tk(1205),L(8,'T-90M'),a=A,alone=X);check('then the tank is let through once',u(a)==['T-90M'] and 'let_through' in r);a,r,_=run(tk(1220),L(8,'T-90M'),a=A,alone=X);check('and the gun again',u(a)==['9K58 Smerch']);a,r,_=run(tk(1261),L(8,'T-90M'),a=A,alone=X);check('then a tank may go first again',u(a)==['T-90M'])
A=arty.Arty();run(tk(660),L(8,'T-90M'),a=A,alone=X);a,_,_=run(tk(700,1),L(8,'T-72B3'),a=A,alone=X);check('the tank came to that group: the gun is next',u(a)==['9K58 Smerch']);a,_,_=run(tk(800),L(8,'T-72B3'),a=A,alone=X);check('it was lost at once: no second one inside 300 s',u(a)==['9K58 Smerch'])
check('without the lesson a tank alone on the list does not go first',u(run(tk(660),L(8,'T-90M'))[0])==['9K58 Smerch'] and u(run(tk(660),L(8,'T-90M'),alone={9:'9A'})[0])==['9K58 Smerch'])
check('"support" says nothing about it: a tank in the repair shop does not stop it',u(run(tk(660,sup=2),L(8,'T-90M'),alone=X)[0])==['T-90M'])
check('two lines, or a squad: the gun first as before',u(run(tk(660),L(8,'T-90M','Motostrelki'),alone=X)[0])==['9K58 Smerch'] and u(run(tk(660),L(8,'Motostrelki'),alone=X)[0])==['9K58 Smerch'])
a,r,_=run(tk(660,lim={}),L(8,'T-90M'),{**ON,'mortar_always':1},alone=X);check('the mortar of mortar_always stays before both',u(a)[0]=='2S23 Nona-SVK')
# V909 B, the four of TARS #901
P='Il-76 strike plane';N='Stinger team'
for name,lim,y in(('gun',M3,ON),('mortar',{},{**ON,'mortar_always':1}),('mortar alone',{},{'mortar_always':1})):
    A=arty.Arty();go=[];one=[dict(bot=8,unit='Motostrelki',ride='BTR-82A',count=3,group='B')]
    for t in range(700,1601,15):
        a,r,_=run(st(t,30,lim=lim),one,y,a=A)
        if a['buy']==one:go.append(t)
    check(f'the hold for a {name} ends after 300 s, his list as he wrote it {go}',go==[1000,1300,1600])
    for l in((P,N),(N,P)):a,_,_=run(st(700,30,lim=lim),L(8,*l,'Motostrelki'),y,spare=(P,N));check(f'{name}: a plane and an AA unit both stay {l}',set(u(a))>={P,N} and 'Motostrelki' not in u(a) and len(u(a))==3)
A=arty.Arty();w=L(8,'Motostrelki','9K58 Smerch');w[1]['count']=2;run(st(700,60,lim=M3),w,a=A);a,r,_=run(st(1000,60,lim=M3),w,a=A);check('at the release a count of 2 is 2',a['buy']==w and 'let_through' in r)
for name,lim,y in(('9K58 Smerch',M3,ON),('2S23 Nona-SVK',{},{**ON,'mortar_always':1})):
    A=arty.Arty();s=st(750,30,lim=lim,bots=(8,9));of=A.left;A.left=lambda b,of=of,A=A:(_ for _ in ()).throw(RuntimeError('second')) if b['bot']==9 else of(b);w=L(8,name,'Motostrelki');w[0]['count']=2;ans=dict(buy=w,fires=[{'zone':'Bravo','wait':True}],jobs=[]);old=copy.deepcopy(ans);r=A.step(s,ans,y);check(f'a fault at the second bot, {name}: his answer is untouched',ans==old and 'off' in r)
w=L(8,*['Motostrelki']*15);a,r,_=run(st(700,300,lim=M3,bots=(8,9)),w+L(9,'Motostrelki'));check('more than 15 lines: what we added goes, none of his',a['buy']==w+L(9,'Motostrelki') and r['no_room']==[9,8] and 'first' not in r)
# V929, the five of TARS #905: what the game TAKES of the answer (AiGeneral.cs: the first 3 lines of a bot, 16 before the start)
took=lambda ans,b=8,n=3:[q['unit'] for q in ans['buy'] if q['bot']==b][:n];E2=('Il-76 strike plane','Stinger team');E3=(*E2,'F-35A')
for name,lim,y in(('gun',M3,ON),('mortar',{},Y)):
    for fund in(30,400):
        for l in(E2+('Motostrelki',),('Motostrelki',)+E2,E3,('Motostrelki',)+E3,E3+('Motostrelki','Motostrelki')):
            a,r,_=run(st(700,fund,lim=lim),L(8,*l),y,spare=E3);ex=[x for x in l if x in E3];g=took(a);check(f'{name}, fund {fund}, {l}: his exempt lines stay among the three, in his order, then the piece {g}',g[:len(ex)]==ex and (g[2] in('9K58 Smerch','2S23 Nona-SVK') if len(ex)==2 else r['no_slot']==[8] and len(g)==3))
    a,r,_=run(st(700,400,lim=lim),L(8,'Il-76 strike plane','Motostrelki','Motostrelki'),y,spare=E3);check(f'{name}: an ordinary line that falls out of the three is counted',r['pushed_out']==[8] and took(a)[:1]==['Il-76 strike plane'] and len(a['buy'])==4)
    A=arty.Arty();go=[t for t in range(700,1100,15) if (run(st(t,30,lim=lim),L(8,*E2,'Motostrelki','F-35A'),y,a=A,spare=E3)[1] or {}).get('let_through')];check(f'{name}: three exempt lines, no piece, the clock runs on {go}',go==[1000])
    A=arty.Arty();go=[t for t in range(700,1100,15) if (run(st(t,30,lim=lim),L(8,*E3,'Motostrelki'),y,a=A,spare=E3)[1] or {}).get('let_through')];check(f'{name}: his squad stands fourth, the game would not take it: no release',go==[])
    A=arty.Arty();go=[t for t in range(700,1100,15) if (run(st(t,400,lim=lim),L(8,*E2,'Motostrelki'),y,a=A,spare=E3)[1] or {}).get('let_through')];check(f'{name}: the fund is full and he is shut out all the same: released after 300 s {go}',go==[1000])
a,r,_=run(st(700,400,lim=M3),L(8,*E3,'Motostrelki'),{**ON,'buys_per_answer':5},spare=E3);check('the number of the match counts, not a fixed three',took(a,n=5)==[*E3,'9K58 Smerch','Motostrelki'])
a,r,_=run({**st(0),'phase':'deployment'},L(8,*E3,'Motostrelki'),AL,spare=E3);check('before the start 16 lines: the mortar behind three exempt ones',took(a,n=16)==[*E3,'2S23 Nona-SVK','Motostrelki'])
# a release is a release
A=arty.Arty();full15=L(8,'Motostrelki')+L(9,*['Motostrelki']*7)+L(10,*['Motostrelki']*7)
for t in(700,999,1000,1015,1300):
    s=st(t,30,lim=M3,bots=(8,9,10));[b.update(unit_limits={},support={},your_fund=999) for b in s['bots'][1:]];a,r,_=run(s,full15,Y,a=A);ok=took(a)==['Motostrelki'] if t in(1000,1300) else 'Motostrelki' not in took(a);check(f'15 lines, t={t}: the released squad is in the answer, our own additions went {r.get("no_room")}',ok and ('let_through' in r)==(t in(1000,1300)) and sum(q['unit']=='Motostrelki' for q in a['buy'])>=14)
A=arty.Arty();w=L(8,'Motostrelki','9K58 Smerch');w[1]['count']=2
for t in(200,500):a,r,_=run(st(t,30),w,Y,a=A)
check('early, a release for the mortar: his count of a launcher stays 2',a['buy']==w and 'let_through' in r and 'early' not in r)
# nothing is published before the last step
import builtins
for phase in('deployment','battle'):
    for what in('clock','learn','name','left','over')[:5-(phase=='deployment')]:
        A=arty.Arty();s=st(1000,30,lim={} if phase=='deployment' else M3);s['phase']=phase;ans=dict(buy=L(8,'Motostrelki'),fires=[],jobs=[]);old=copy.deepcopy(ans);setattr(A,what,lambda *k:(_ for _ in ()).throw(RuntimeError(what)));r=A.step(s,ans,Y);check(f'a fault in {what}, {phase}: his answer is untouched',ans==old and (bool((r or {}).get('off'))))
# V930: AA against a helicopter is free only while the bot has fewer than arty_aa_enough that answer one
AAR={'Stinger team':900,'SLAMRAAM':0,'M163 PIVADS':0};AE={**ON,'arty_aa_enough':4};DG=D
def aa_(n,y=AE,heli=True,asked=(),used={},buy=('Stinger team','Motostrelki'),fund=100,A=None,t=700):
    s=st(t,fund,lim={**M3,**used},alive=2,deck=DG);s['groups'][0]['aa']=n;s['enemy_army']={'attack helicopter':[2,0,5]} if heli else {};s['bots'][0]['support']['AA']=n+6;A=A or arty.Arty();ans=dict(buy=L(8,*buy),fires=[],jobs=[]);return A.step(s,ans,y,(),None,AAR,asked),u(ans),A
check('3 alive: free, before the gun',aa_(3)[1]==['Stinger team','9K58 Smerch']);r,l,A=aa_(4);check('4 alive: it waits like a squad, and the record says so',l==['9K58 Smerch'] and r['aa_waits']=={'8':['Stinger team']} and [n for n,v in A.names[8].items() if v[3]=='AA gun']==['M163 PIVADS','ZSU'])
check('4 alive, TANKS NEED AA AND APS names the bot: free',aa_(6,asked={8})[1]==['Stinger team','9K58 Smerch'] and aa_(6,asked={9})[1]==['9K58 Smerch'])
check('99: as before, whatever it has',aa_(12,{**ON,'arty_aa_enough':99})[1]==['Stinger team','9K58 Smerch'] and aa_(12,ON)[1]==['Stinger team','9K58 Smerch']);check('no helicopter about: it waits, and is no AA against one',aa_(0,heli=False)[1]==['9K58 Smerch'] and 'aa_waits' not in aa_(0,heli=False)[0])
check('long-range SAMs and guards do not count, SLAMRAAM comes off the count, a gun of the deck does not',aa_(4,used={'SLAMRAAM':'1 of 4 used, 3 left'})[1]==['Stinger team','9K58 Smerch'] and aa_(4,used={'M163 PIVADS':'2 of 4 used, 2 left','Patriot PAC-3':'2 of 3 used, 1 left'})[1]==['9K58 Smerch'])
check('the fund is enough for the gun: gun first, his AA right behind it',aa_(5,fund=400)[1]==['9K58 Smerch','Stinger team','Motostrelki'])
A=arty.Arty();go=[t for t in range(700,1100,15) if 'let_through' in (aa_(6,A=A,t=t,buy=('Stinger team',))[0] or {})];check(f'an AA line alone waits 300 s at most {go}',go==[1000])
check('a state without the AA of the groups: free',(lambda s,a:(arty.Arty().step(s,a,AE,(),None,AAR),u(a))[1])({**st(700,lim=M3),'enemy_army':{'attack helicopter':[1,0,5]}},dict(buy=L(8,'Stinger team'),fires=[],jobs=[]))==['Stinger team','9K58 Smerch'])
import bridge as B_
T_='TANKS NEED AA AND APS: 2 enemy attack helicopters about. Groups with tanks: 9A, 10B; AA with them that reaches that far: about 0. Bot 9 asks now for 1 of Stinger team, before the next tank';check('the reminder names bot 9, not the groups in it',B_.aa_named([T_,'SQUADS ALONE: 8A has been at Alpha'])=={9} and B_.aa_named(None)==set())
def he(steps):
    A=arty.Arty()
    for t,a in steps:q=dict(t=t,bots=[],enemy_army=a);A.learn(q)
    return A.heli(q)
H='attack helicopter'
for what,steps,want in(('one alive',[(900,{H:[2,1,40]})],True),('the last one down 97 s ago, the state has no age any more',[(1352,{H:[2,0,0]}),(1449,{H:[0,1,-1]})],True),('the class is gone from the state',[(1352,{H:[1,0,1]}),(1449,{})],True),('300 s after the last look',[(1000,{H:[1,0,0]}),(1300,{H:[0,1,-1]})],True),('301 s',[(1000,{H:[1,0,0]}),(1301,{H:[0,1,-1]})],False),('down, and nobody here saw it: after a restart',[(900,{H:[0,3,-1]})],False),('never one',[(900,{})],False),('no picture',[(900,None)],False),('alive, last seen long ago',[(1000,{H:[1,0,500]})],True)):check(f'a helicopter about: {what}',he(steps)==want)
# V932: one reader, the game's (AiBuy.cs 399-400)
R=arty.Arty();R.learn(dict(t=0,bots=[dict(bot=8,deck='AA: short-range SAM = DLC3 Tigr Gibka 95 max 4, Strela 60 | AA infantry = PZRK Verba 50 max 6 (4 men, no anti-tank weapon); Armor: medium tank = T-72B3 190 max 2, T-72B3M 220, T-72A 120 max 3; Inf: line infantry = Mech 40 max 8 (7 men, anti-tank 400 m, slow rides only); AirAssault: squad = Mech 35 max 8 (7 men); rides for squads (price/seats): BTR-82A 40/11 cannon; bought first by itself: Patriot; max = so many',unit_limits={'T-72A':'3 of 3 used, NONE LEFT','Mech':'2 of 8 used, 6 left'})]))
for text,want in(('Tigr Gibka','DLC3 Tigr Gibka'),(' tigr gibka ','DLC3 Tigr Gibka'),('T-72B3','T-72B3'),('T-72','T-72B3'),('T-72A',None),('BTR-82A',None),('Verba 50',None),('',None),('Mech','Mech')):check(f'he writes "{text}": the game takes {want}',R.reads(dict(bot=8,unit=text))==want)
check('a bot without a deck: nothing',R.reads(dict(bot=9,unit='Mech')) is None and R.names[8]['Mech']==(35,8,'Inf','line infantry') and R.names[8]['T-72A'][2]=='Armor')
DS_=D.replace('PZRK Verba','DLC3 Tigr Gibka');s=st(700,30,lim=M3,deck=DS_);s['enemy_army']={H:[2,1,1]};a=dict(buy=L(8,'Tigr Gibka','Motostrelki'),fires=[],jobs=[]);arty.Arty().step(s,a,ON,(),None,{'DLC3 Tigr Gibka':1000});check('his short name for an AA unit: free, and his text stays',u(a)==['Tigr Gibka','9K58 Smerch'])
# V934: a line the game refuses is no ordinary line: it does not start the clock again and there is nothing in it to release
for text,want in(('T-72A',False),('PZRK Verba 50',False),('KamAZ',False),('BTR-82A',True),('btr-82',True),('T-72',True),('Mech',True),('Tigr Gibka',True),('',False)):check(f'"{text}": the game '+('takes it' if want else 'refuses it'),R.taken(dict(bot=8,unit=text))==want)
DR=D+'; rides for squads (price/seats): BTR-82A 40/11 cannon fast, MT-LB 20/11; bought first by itself: Patriot';GO={**M3,'9K51 Grad':'2 of 2 used, NONE LEFT'};kept=lambda l,ts,lim=GO:(lambda A:[t for t in ts if u(run(st(t,30,lim=lim,alive=2,deck=DR),L(8,*l),a=A)[0])==list(l)])(arty.Arty())
T3=range(700,1301,15);check('a launcher that is used up, alone on the list for 600 s: never released',kept(('9K51 Grad',),T3)==[]);check('a name with its price behind it, a supply vehicle: never released',kept(('Motostrelki 60','KamAZ VDV'),T3)==[]);check('the ride of a squad: an ordinary line, released after 300 s',kept(('BTR-82A',),T3)==[1000,1300])
A=arty.Arty();seq=[(t,('9K51 Grad','Motostrelki') if t%2 else ('9K51 Grad',)) for t in range(700,1101,15)];got=[t for t,l in seq if 'Motostrelki' in u(run(st(t,30,lim=GO,alive=2,deck=DR),L(8,*l),a=A)[0])];check(f'the used-up launcher in between does not start the clock again: the squad goes at {got}',got==[1015])
a,r_,_=run(st(700,30,lim=GO,alive=2,deck=DR),L(8,'Motostrelki'),a=arty.Arty());a,r_,_=run(st(700,400,lim=GO,alive=2,deck=DR),L(8,'9K51 Grad','Motostrelki'));check('his text stays in the list as he wrote it',u(a)[1:]==['9K51 Grad','Motostrelki'])
# before first_guns the game sells a bot one mortar and no other artillery
A=arty.Arty();a,r,_=run(st(250,30,lim={'2S23 Nona-SVK':'1 of 3 used, 2 left'},alive=0),L(8,'Motostrelki'),{**ON,'mortar_always':1},a=A);check('4:10, the one mortar is bought: nothing waits for a second one the game refuses',u(a)==['Motostrelki'] and not r and arty.Arty().told(st(250,30,lim={'2S23 Nona-SVK':'1 of 3 used, 2 left'},alive=0),ON)['8'].get('due') is None)
check('5:00: now it is due',u(run(st(300,30,lim={'2S23 Nona-SVK':'1 of 3 used, 2 left'},alive=0),L(8,'Motostrelki'),{**ON,'mortar_always':1})[0])==['2S23 Nona-SVK']);check('the server says first_guns 200: at 3:20',u(run(st(200,30,lim={'2S23 Nona-SVK':'1 of 3 used, 2 left'},alive=0),L(8,'Motostrelki'),{**ON,'mortar_always':1,'first_guns':200})[0])==['2S23 Nona-SVK'])
print('BAD',bad);sys.exit(bad>0)
