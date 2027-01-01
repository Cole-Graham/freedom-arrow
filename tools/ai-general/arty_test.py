"""arty.py: the floors, the hold, more than the floor, early, shells before the attack, faults. Exit 1 when one fails"""
import sys,os,json,copy;sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)));import arty
bad=0
def check(n,ok):
    global bad;print('ok ' if ok else 'BAD',n);bad+=not ok
ON={'arty_floors':1};D='Arty: rocket artillery = 9K51 Grad 160 max 2, 9K58 Smerch 250 max 2; tube artillery = 2S23 Nona-SVK 65 max 3, 2S19M1 Msta-S 140 max 3, 2S1 Gvozdika 80 max 4; Inf: line infantry = Motostrelki 60 max 8 (7 men)'
NO_M='Arty: tube artillery = M109A6 Paladin 130 max 2, LAV-M 60 max 3; Inf: line infantry = Marines 70 max 8 (7 men)';NO_H='Arty: rocket artillery = 9K51 Grad 160 max 2, 9K58 Smerch 250 max 2; tube artillery = 2S9 Nona-S 60 max 3; Inf: x = Motostrelki 60 (7 men)'
def st(t,fund=100,lim=None,alive=None,deck=D,bots=(8,),zk=900,order='take Alpha'):
    lim=lim or {};n=sum(int(v.split()[0]) for k,v in lim.items());return dict(v=2,t=t,phase='battle',our_income_factor=1.5,zones=[dict(zone='Alpha',owner='enemy',known_enemy=zk,points=2),dict(zone='Bravo',owner='ours',known_enemy=0,points=4)],groups=[dict(group=f'{b}A',order=order,going_for='Alpha') for b in bots],
        bots=[dict(bot=b,deck=deck,your_fund=fund,unit_limits=dict(lim),support={'Arty':n if alive is None else alive}) for b in bots])
L=lambda b,*u:[dict(bot=b,unit=x,ride='',count=1,group='A') for x in u]
def run(s,buy,tune=ON,a=None,spare=(),**k):a=a or arty.Arty();ans=dict(buy=copy.deepcopy(buy),fires=[],jobs=[],**k);r=a.step(s,ans,tune,spare);return ans,r,a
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
check('mortars from 3:00: two with smoke',u(run(st(200,20),L(8,'Motostrelki'))[0])==['2S23 Nona-SVK'] and u(run(st(200,20,lim={'2S23 Nona-SVK':'1 of 3 used, 2 left'}),L(8,'Motostrelki'))[0])==['2S23 Nona-SVK'] and u(run(st(200,lim=M3),L(8,'Motostrelki'))[0])==['Motostrelki'] and u(run(st(170),L(8,'Motostrelki'))[0])==['Motostrelki'])
a,_,_=run(st(1000,lim=full),L(8,'Motostrelki','9K58 Smerch'));check('more than the floor, his wish: it gets the hold',u(a)==['9K58 Smerch'])
A=arty.Arty();run(st(1000,lim=full),L(8,'Motostrelki'),a=A);more={**full,'9K58 Smerch':'2 of 2 used, NONE LEFT'};run(st(1012,lim=more),L(8,'Motostrelki'),a=A);a,_,_=run(st(1024,lim=more),L(8,'Motostrelki','2S19M1 Msta-S'),a=A);check('the next wish waits until the share is paid back',u(a)==['Motostrelki','2S19M1 Msta-S'])
a,_,_=run(st(1400,lim=more),L(8,'Motostrelki','2S19M1 Msta-S'),a=A);check('six minutes later it goes',u(a)==['2S19M1 Msta-S'])
a,r,_=run(st(400,lim=M3,bots=(8,9)),L(8,'9K58 Smerch')+L(9,'9K58 Smerch','Motostrelki'));check('early: one launcher in the team',u(a)==['9K58 Smerch','Motostrelki'] and r['early']==['9 9K58 Smerch'])
a,_,_=run(st(1000,lim=M3),L(8,'Motostrelki','Su-57D','PZRK Verba'),spare={'su-57d','PZRK Verba'});check('a plane, and AA against a helicopter, are not held',u(a)==['Su-57D','9K58 Smerch'] or u(a)==['PZRK Verba','9K58 Smerch'] or len(u(a))==2)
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
P='Arty: rocket artillery = PLA Catalogue PHL-191 / AR3 225 max 2; tube artillery = PLA Catalogue PCL-09 75 max 3, PLA PLZ-05 260 max 3; Inf: x = PLA Rifle 60 (7 men)';a,_,_=run(st(1000,deck=P,lim={}),L(8,'PLA Rifle'),tune={**ON,'mortar_floor':0});check('only the PHL-191 in the deck: howitzers make the number, the heavy one first',u(a)==['PLA PLZ-05'])
a,_,_=run(st(1000,deck=P,lim={'PLA PLZ-05':'2 of 3 used, 1 left'}),L(8,'PLA Rifle'),tune={**ON,'mortar_floor':0});check('two of them: the floor of 15:00 is reached',u(a)==['PLA Rifle'])
a,_,_=run(st(1000,deck=P,lim={'PLA PLZ-05':'2 of 3 used, 1 left'}),L(8,'PLA Catalogue PHL-191 / AR3'),tune={**ON,'mortar_floor':0});check('he asks for the PHL-191: not taken from him',u(a)==['PLA Catalogue PHL-191 / AR3'])
a,r,A=run(st(1000,deck=P,lim={'PLA Catalogue PHL-191 / AR3':'2 of 2 used, NONE LEFT','PLA PLZ-05':'1 of 3 used, 2 left'}),L(8,'PLA Rifle'),tune={**ON,'mortar_floor':0});check('two PHL-191 stand: counted as alive, not for the minimum, a second howitzer is due',not A.off and u(a)==['PLA PLZ-05'])
# V753: a saving never stands still
A=arty.Arty();S3=lambda t,f=100:st(t,f,lim=M3);r0=[run(S3(t),L(8,'Motostrelki'),a=A) for t in range(700,1060,15)];k=[t for t,(a,r,_) in zip(range(700,1060,15),r0) if r and r.get('let_through')];check(f'300 s without the piece: once his list as he wrote it, then it saves again {k}',k==[1000] and u(r0[20][0])==['Motostrelki'] and u(r0[21][0])==['9K58 Smerch'] and '300 s' in r0[20][1]['let_through']['8'])
A=arty.Arty();[run(S3(t),L(8,'Motostrelki'),a=A) for t in range(700,940,15)];run(S3(945,260),L(8,'Motostrelki'),a=A);r=run(S3(1005),L(8,'Motostrelki'),a=A)[1];check('the fund was full in between: the clock starts anew',not r.get('let_through'))
A=arty.Arty();[run(S3(t),L(8,'Motostrelki'),a=A) for t in range(700,960,15)];O1={**M3,'9K58 Smerch':'1 of 2 used, 1 left'};q=[run(st(t,20,lim=O1),L(8,'Motostrelki'),a=A)[1] for t in range(960,1200,15)];check('a piece came: the next one has its own 300 s',not any((r or {}).get('let_through') for r in q))
a,_,_=run(st(2200,lim=full),[],tune={**ON,'arty_wait':0});check('round 3 (arty_wait 0): shells on the zone, nobody waits',a['fires']==[{'zone':'Alpha','wait':False}])
a,r,_=run(st(2200,100,lim={}),L(8,'Motostrelki','2S19M1 Msta-S'),tune={**ON,'arty_make_up':0});check('V758, round 3: nothing is held, his list stays as he wrote it',u(a)==['Motostrelki','2S19M1 Msta-S'] and 'saves' not in (r or {}));_A=arty.Arty();_t=_A.told(st(2200,100,lim={}),{**ON,'arty_make_up':0});check('and the state names no least and nothing due',not _A.off and all('least_now' not in v and 'due' not in v and 'alive' in v for v in _t.values()))
# one mortar always (Osama 31 Dec 2026, 21:11; V785)
AL={'mortar_always':1};DM='Arty: rocket artillery = 9K58 Smerch 250 max 2; tube artillery = 2S4 Tulpan 55 max 2, 2S23 Nona-SVK 65 max 3, 2S41 Drok 60 max 2; Inf: line infantry = Motostrelki 60 max 8 (7 men)'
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
# V902 3: the one tank before the gun
DT='Armor: heavy tank = T-90M 290 max 3, T-72B3 190 | medium tank = T-80BVM (with ERA, smoke) 250 max 2; '+D
def tk(t,sup=0,lim=M3,fund=100):s=st(t,fund,lim=lim,deck=DT);s['bots'][0]['support']['Armor']=sup;return s
A=arty.Arty();A.learn(tk(600));check(f'the tanks of a deck {sorted(A.tanks[8])}',A.tanks[8]=={'t-90m','t-72b3','t-80bvm (with era, smoke)'} or A.tanks[8]=={'t-90m','t-72b3','t-80bvm'})
A=arty.Arty();a,r,_=run(tk(660),L(8,'T-90M'),a=A);check('no tank alive, one line, a tank: it goes first, no gun before it',u(a)==['T-90M'] and r.get('tank_first')=={'8':'T-90M'} and 'saves' not in r)
a,r,_=run(tk(900),L(8,'T-90M'),a=A);check('again in the next answers until it is there',u(a)==['T-90M'])
a,r,_=run(tk(960),L(8,'T-90M'),a=A);check('after 300 s its time is over: the gun is due',u(a)==['9K58 Smerch'])
a,r,_=run(tk(1250),L(8,'T-90M'),a=A);check('300 s for the gun',u(a)==['9K58 Smerch']);a,r,_=run(tk(1261),L(8,'T-90M'),a=A);check('then a tank may go first again',u(a)==['T-90M'])
A=arty.Arty();run(tk(660),L(8,'T-90M'),a=A);a,_,_=run(tk(700,1),L(8,'T-72B3'),a=A);check('the tank came: the gun is next',u(a)==['9K58 Smerch']);a,_,_=run(tk(800),L(8,'T-72B3'),a=A);check('it was lost at once: no second one inside 300 s',u(a)==['9K58 Smerch'])
check('two lines, or a squad, or a tank alive: the gun first as before',u(run(tk(660),L(8,'T-90M','Motostrelki'))[0])==['9K58 Smerch'] and u(run(tk(660),L(8,'Motostrelki'))[0])==['9K58 Smerch'] and u(run(tk(660,1),L(8,'T-90M'))[0])==['9K58 Smerch'])
a,r,_=run(tk(660,lim={}),L(8,'T-90M'),{**ON,'mortar_always':1});check('the mortar of mortar_always stays before both',u(a)[0]=='2S23 Nona-SVK')
print('BAD',bad);sys.exit(bad>0)
