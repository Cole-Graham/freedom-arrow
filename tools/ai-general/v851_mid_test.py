"""v844: the attack in the middle of the match (Osama 1 Jan 2027; Virgil V844 B). Exit 1 when one fails"""
import sys,os,json,copy;D=os.path.dirname(os.path.abspath(__file__));sys.path.insert(0,D);import bridge as b
from income import Income
bad=0
def check(n,ok):
    global bad;print('ok ' if ok else 'BAD',n);bad+=not ok
T={**json.load(open(D+'/../../ai-server/tune.json')),**json.load(open(D+'/numbers.json'))['step 1']} if os.path.exists(D+'/../../ai-server/tune.json') else None
if T is None:sys.exit('run it in the folder')
Z=lambda n,p,o,k,pos,place='middle':dict(zone=n,points=p,owner=o,known_enemy=k,pos=pos,looked_seconds_ago=1,place=place,contested=False,our_points_going=0)
G=lambda n,u,m,pos,go,o='take':dict(group=n,units=u,points=m,can_move=m,pos=pos,going_for=go,order=o+' '+go,state='fights',in_wave=m,enemy_near=0,friends_near=0,aa=0)
zs=[Z('Hotel',6,'enemy',0,[4.4,2.6],'enemy side'),Z('Charlie',2,'enemy',120,[6.1,2.3]),Z('Bravo',2,'enemy',900,[5.7,3]),Z('Alpha',2,'ours',300,[6,4]),Z('Home',4,'ours',0,[8,3],'our side')]
gs=[G('10D',{'Inf':10},600,[6.3,2.5],'Charlie','hold'),G('10A',{'Armor':4,'Inf':4},900,[6.9,3],'Bravo','hold'),G('8A',{'Armor':3,'Inf':8},1500,[6.5,2],'Charlie','hold'),G('9A',{'Armor':2},700,[6,4],'Alpha','hold')]
S=lambda t,r=2:dict(v=2,t=t,phase='battle',zones=copy.deepcopy(zs),groups=copy.deepcopy(gs),score=dict(round=r,ours=5,theirs=9,our_zone_points=6,their_zone_points=10,seconds_left=900),events=[],our_spawn=[9,3],enemy_spawn=[1,3],bots=[dict(bot=i,money=0,support={'AA':9,'Arty':1}) for i in(8,9,10)],fires=[],decide=[])
n,on=b.by_round(T,S(1000));check('from 900 s: the numbers of the middle, no name with mid_',not on and n['wave_push']==.2 and n['go_now']==1 and n['all_in']==2500 and not any(k.startswith(('mid_','round3')) for k in n))
check('falling back stays as it is',n['fallback_at']==T['fallback_at'] and n['fallback_against']==T['fallback_against'] and n['leave_infantry']==T['leave_infantry']);n0=b.by_round(T,S(800))[0];check('before it: as today',n0==b.by_round({k:v for k,v in T.items() if not k.startswith('mid_')},S(800))[0] and 'go_now' not in n0)
check('number 0: as today at every second',b.by_round({**T,'mid_allout_from':0},S(1000))==b.by_round({k:v for k,v in T.items() if not k.startswith('mid_')},S(1000)) and not b.midway({**T,'mid_allout_from':0},S(1000)))
r,on=b.by_round(T,S(2200,3));check('round 3 takes over whole',on and not b.midway(T,S(2200,3)) and r==b.by_round({k:v for k,v in T.items() if not k.startswith('mid_')},S(2200,3))[0]);check('no state of the general: nothing',not b.midway(T,{}) and not b.midway(T,dict(v=2,t=1000,phase='deployment')))
o=Income();o.now,o.at=1.5,985;p=Income();p.now,p.at=1.5,985;check('no income step in the middle',o.step(S(1000),b.by_round(T,S(1000))[0],1.0)==p.step(S(1000),n0,1.0))
b.tune=lambda p=None:dict(T)
def told(s,mid=True,**k):
    R=b.Remind();R.mid=mid;R.slow={}
    for a,v in k.items():setattr(R,a,v)
    c=copy.deepcopy(s);R.lessons(c);return c.get('order_from_high_command') or '',R
w,R=told(S(1000));check('the order is there and is not the one of round 3',w.startswith('BINDING') and 'ALL GROUPS ATTACK' in w and 'LAST TEN' not in w and 'Losses do not matter' not in w)
check('the empty zone goes to tanks, the nearest in time','Hotel (6 points, nobody known): 8A takes it' in w or 'Hotel (6 points, nobody known): 10A takes it' in w);check('a middle zone with 120 known is not open: weakly seen, about 500, shells','Charlie (2 points, 120 known, weakly seen, reckon with 500 to 700, shells first)' in w and 'open' not in w.split('TARGETS in')[1])
check('a held zone: twice what is known','Bravo (2 points, 900 known, reckon with 1800, shells first)' in w);check('the only group on a zone of ours with the enemy at it is not sent away','9A' not in w);check('those who stand in front of his zones are named','STANDING IN FRONT OF HIS ZONES: 10D (Charlie), 10A (Bravo), 8A (Charlie)' in w)
s=S(1000);s['events']=['group 8A was beaten at Charlie and fell back'];w,_=told(s);check('a zone that beat us goes last, shells or a strike first','Charlie (2 points, beaten there: shells or a strike first)' in w and w.index('Bravo (2')<w.index('Charlie (2'))
check('no reminder that speaks of holding or names a group of its own',not any(x.startswith(b.MID_LESSONS) for x in R.now));w,_=told(S(1000),mid=False);check('switch off: no order',w=='');s=S(1000);s['zones'][0]['pos']=None;check('a broken state does no harm',b.mid_targets(s)=='')
print('BAD',bad);sys.exit(bad>0)
