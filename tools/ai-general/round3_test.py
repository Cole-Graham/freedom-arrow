"""round 3: numbers, order, lessons, income. Exit 1 when one fails"""
import sys,os,json,copy,tempfile;sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)));import bridge as b;from income import Income
bad=0
def check(n,ok):
    global bad;print('ok ' if ok else 'BAD',n);bad+=not ok
src=open('lesson714_test.py').read().split("T,A='TAKE")[0].split('bad=0')[1].split("    global bad")[0];exec(open('lesson714_test.py').read().split("def m(s)")[0].split("bad+=not ok\n")[1])
T={'round3':1,'round3_income_up':1,'round3_income_rise':5,'round3_wave_push':.2,'wave_push':.7,'fallback_at':.8,'round3_fallback_at':.3,'income_factor':1.5,'income_dynamic':1,'income_max':2.0,'income_min':1.1,'income_per_minute':.2,'round3_leave_infantry@9':0}
S=lambda r:dict(v=2,t=2200,score=dict(round=r,our_zone_points=10,their_zone_points=10,ours=5,theirs=5))
n,on=b.by_round(T,S(3));check('round 3: the numbers of round 3, no name with round3',on and n['wave_push']==.2 and n['fallback_at']==.3 and n['leave_infantry@9']==0 and not any('round3' in k for k in n))
n,on=b.by_round(T,S(2));check('round 2: as today, no name with round3',not on and n['wave_push']==.7 and 'income_up' not in n and not any('round3' in k for k in n))
check('another question than the general: nothing of round 3',not any('round3' in k for k in b.by_round(T,{})[0]));check('switch off: as today',b.by_round({**T,'round3':0},S(3))==(n,False))
check('no score, odd score, officer state: off',not any(b.by_round(T,s)[1] for s in(dict(v=2),dict(v=2,score=None),dict(v=2,score=dict(round=True)),dict(v=2,score=dict(round='3')),dict(score=dict(round=3)))))
def inc(tune,zp,sc,t=2200,ratio=1.0,start=None):
    o=Income();o.now,o.at=(start or 1.5),t-15;return o.step(dict(v=2,t=t,score=dict(round=3,our_zone_points=zp[0],their_zone_points=zp[1],ours=sc[0],theirs=sc[1])),tune,ratio)
r3=b.by_round(T,S(3))[0];r2=b.by_round(T,S(2))[0]
check('he ticks: 1.1 goes to 1.5',inc(r2,(15,10),(9,5))[1]['goes_to']==1.1 and inc(r3,(15,10),(9,5))[1]['goes_to']==1.5)
check('level: 1.5 goes to 2.0',inc(r2,(10,10),(5,5))[1]['goes_to']==1.5 and inc(r3,(10,10),(5,5))[1]['goes_to']==2.0)
check('behind: 2.0 stays 2.0 without a top, goes to the top with one',inc(r3,(5,10),(5,9))[1]['goes_to']==2.0 and inc({**r3,'income_top':2.5},(5,10),(5,9))[1]['goes_to']==2.5)
check('the step takes seconds, not minutes',inc(r3,(10,10),(5,5))[0]==2.0 and inc(r2,(5,10),(5,9))[0]<1.6)
keep=b.tune;b.tune=lambda p=None:dict(T)
s=st(base(),[G('8A','Alpha',[6,2]),G('9A','Charlie',[6,6],700)],t=2200);s['score']=S(3)['score'];R=b.Remind();R.round3=True;c=copy.deepcopy(s);R.lessons(c);check('round 3: the order stands in the state',c.get('order_from_high_command','').startswith('BINDING') and 'ALL OUT' in c['order_from_high_command'] and not R.order)
O=c['order_from_high_command'];print(O.split('ZONE POINTS NOW')[1])
check('the best targets by points and what is known, enemy side too',O.split('this order: ')[1].startswith('His (8 points, 0 known)') and 'we 8, he 14' in O and O.index('His (8')<O.index('Bravo (2')<O.index('Charlie (2'));q=copy.deepcopy(s);q['zones'][1]['known_enemy']='unknown';q['zones'][1]['looked_seconds_ago']=900;check('not looked at is said',"Bravo (2 points, unknown, nobody has looked for 15 min)" in b.weak_zones(q) and b.weak_zones({})=='');check('no group: no list',b.weak_zones({**s,'groups':[]})=='')
Zn=lambda n,p,o,k,pos:dict(zone=n,points=p,owner=o,known_enemy=k,pos=pos,looked_seconds_ago=1);Gr=lambda n,m,pos,go,o='take':dict(group=n,can_move=m,pos=pos,going_for=go,order=o+' '+go)
W=dict(t=2200,zones=[Zn('India',8,'enemy',130,[3,2]),Zn('Golf',4,'enemy',0,[6,4]),Zn('Charlie',2,'enemy',2000,[5,5]),Zn('Delta',2,'enemy',60,[6,6]),Zn('Home',8,'ours',200,[1,7])],groups=[Gr('8B',1400,[3,4],'India'),Gr('10B',700,[5.4,5],'Charlie'),Gr('9A',1400,[4.7,6],'Charlie'),Gr('8A',900,[1,7],'Home','hold')])
w=b.weak_zones(W);check('one group for each weak zone: on its way first, then the nearest','India (8 points, 130 known): 8B takes it; Golf (4 points, 0 known): 10B takes it; Delta (2 points, 60 known): 9A takes it; Charlie (2 points, 2000 known): two groups together' in w)
check('the only guard of a zone under attack is not sent away','8A' not in w);w=b.weak_zones(W,{'Golf':2100,'Delta':1700});check('a zone that beat us goes last and needs shells, for five minutes','Golf (4 points, 0 known): beaten there, shells or a strike first' in w and w.index('Delta')<w.index('Golf') and 'Delta (2 points, 60 known): 10B takes it' in w)
dk=copy.deepcopy(W);dk['zones'][0]['known_enemy']=b.Unknown(0);dk['groups']=[Gr('9A',1400,[4.7,6],'Charlie')];w=b.weak_zones(dk);check('the only free group goes to the zone we have seen, not to the unknown one (TARS #895)','Golf (4 points, 0 known): 9A takes it' in w and w.index('Golf')<w.index('India (8 points, unknown): the next group that is free')<w.index('Charlie'))
dk['zones'][0]['known_enemy']='unknown';dk['groups']=[Gr('8B',1400,[3,4],'India')];w=b.weak_zones(dk);check('a group on its way to the unknown zone is not turned round','India (8 points, unknown): 8B takes it' in w and w.count('takes it')==1)
bx=copy.deepcopy(s);bx['events']=['group 8A was beaten at Charlie and fell back'];R=b.Remind();R.round3=True;R.lessons(copy.deepcopy(bx));check('the beaten zone is remembered from the events',R.beaten=={'Charlie':2200} and 'Charlie (2 points, 900 known): beaten there' in (R.lessons(y:=copy.deepcopy({**s,'t':2215})) or y)['order_from_high_command'])
check('no reminder that names a zone or a group of its own',all(x.startswith(b.ROUND3_LESSONS) for x in R.now) and not any(x.startswith(('TAKE WHAT','ATTACK WHEN','PROBE')) for x in b.ROUND3_LESSONS));s2=copy.deepcopy(s);s2['score']['round']=2;R=b.Remind();c=copy.deepcopy(s2);R.lessons(c);check('round 2: no order',not c.get('order_from_high_command') and not R.round3)
d=os.path.join(os.path.dirname(os.path.abspath(b.__file__)),'command');made=not os.path.isdir(d);os.makedirs(d,exist_ok=True);open(d+'/r3-test.txt','w').write('HOLD ALPHA');R=b.Remind();R.round3=True;R.match='r3-test';c=copy.deepcopy(s);R.lessons(c);os.unlink(d+'/r3-test.txt');made and os.rmdir(d);check('a written order of the match goes before it',c['order_from_high_command'].endswith('HOLD ALPHA') and 'ROUND 3' not in c['order_from_high_command'])
b.tune=lambda p=None:{**T,'round3':0};R=b.Remind();c=copy.deepcopy(s);R.lessons(c);check('switch off: no order',not c.get('order_from_high_command'));b.tune=keep
check('it climbs fast and falls slowly: never less than today',inc(r3,(15,10),(9,5),start=2.0)[0]==inc(r2,(15,10),(9,5),start=2.0)[0]==1.95)
import income;check('no number of income.py goes to the game',set(income.NAMES)<=set(b.SERVER))
print('BAD',bad);sys.exit(bad>0)
