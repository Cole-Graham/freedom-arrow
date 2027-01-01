"""v851: one test for each point of TARS #899 (Virgil V851 A and B), with the fixtures of targeted.py, late.py and fresh.py. Runs in the folder and in the check of put_live.sh. Exit 1 when one fails"""
import sys,os,re,copy,json,hashlib,tempfile,threading;D=os.path.dirname(os.path.abspath(__file__));sys.path.insert(0,D);import bridge as b
bad=0
def check(n,ok):
    global bad;print('ok ' if ok else 'BAD',n);bad+=not ok
NUM=json.load(open(D+'/numbers.json'));ALL={k:v for d in NUM.values() for k,v in d.items()};LIVE=json.load(open(D+'/live-rules.json'));T={**LIVE['tune'],**ALL};b.tune=lambda p=None:dict(T)
Z=lambda n,p,o,k,pos,place='middle':dict(zone=n,points=p,owner=o,known_enemy=k,pos=pos,looked_seconds_ago=1,place=place,contested=False,our_points_going=0)
G=lambda n,u,m,pos,go,o='take':dict(group=n,units=u,points=m,can_move=m,pos=pos,going_for=go,order=o+' '+go,state='fights',in_wave=m,enemy_near=0,friends_near=0,aa=0)
zs=[Z('Hotel',6,'enemy',0,[4.4,2.6],'enemy side'),Z('Charlie',2,'enemy',120,[6.1,2.3]),Z('Bravo',2,'enemy',900,[5.7,3]),Z('Alpha',2,'ours',300,[6,4]),Z('Home',4,'ours',0,[8,3],'our side')]
gs=[G('10D',{'Inf':10},600,[6.3,2.5],'Charlie','hold'),G('10A',{'Armor':4,'Inf':4},900,[6.9,3],'Bravo','hold'),G('8A',{'Armor':3,'Inf':8},1500,[6.5,2],'Charlie','hold'),G('9A',{'Armor':2},700,[6,4],'Alpha','hold')]
S=lambda t=1000,r=2:dict(v=2,t=t,phase='battle',zones=copy.deepcopy(zs),groups=copy.deepcopy(gs),score=dict(round=r,ours=5,theirs=9,our_zone_points=6,their_zone_points=10,seconds_left=900),events=[],our_spawn=[9,3],enemy_spawn=[1,3],bots=[dict(bot=i,money=0,support={'AA':9,'Arty':1}) for i in(8,9,10)],fires=[],decide=[])
take=lambda g,z,**k:dict(group=g,task='take',zone=z,**k);W=b.by_round(T,S())[0];timers=lambda a,bot:[a.get('tune',{}).get(f'{k}@{bot}') for k in('tanks_range_for','squads_wait')]
def go(s,ans,named,**k):
    M=b.Remind();M.named=dict(named)
    for x,y in k.items():setattr(M,x,y)
    r=b.go_in(M,s,ans,W);return r,M
def led(s):M=b.Remind();M.mid=True;M.slow={};M.known=b.skills(whole=True);c=copy.deepcopy(s);M.lessons(c);return c.get('order_from_high_command') or '',M
# 1: every number the lobby asks for is known to the game code of the check
cs=D+'/../../mod/source/runtime-qa/AiTune.cs'
if os.path.exists(cs):t=open(cs,errors='replace').read();check('1 AiTune.cs of the check has every number of BEFORE',all(f'N("{x}"' in t for x in b.BEFORE))
else:print('-- 1 AiTune.cs is not beside this folder: the check in the tree looks at it')
# 2: the rulebook of every level is the live one, with any numbers
TEXT=('When he holds more zone points, or as many and he leads in the score, and your army','When he holds more zone points and your army')      # v857: the one sentence of attack-when-behind.md that is new in the rulebook; put back, every rulebook is the live one
h=lambda l:hashlib.sha256((b.system(l).replace(*TEXT) if b.system(l).count(TEXT[0])<=1 else '').encode()).hexdigest()[:12];was=T
for name,n in(('0',LIVE['tune']),('on',was)):T=dict(n);check(f'2 numbers {name}: all {len(LIVE["rules"])} rulebooks are the live ones but for the one sentence of ATTACK WHEN YOU ARE BEHIND',set(LIVE['rules'])==set(b.SYSTEM) and [l for l in b.SYSTEM if h(l)!=LIVE['rules'][l]]==[])
T=was;k=[k for k in b.skills() if not k.standing];check('2 only WEAKLY SEEN and ONE TANK are kept out of it, and their reminders still come',sorted(x.name for x in k)==['ONE TANK DOES NOT WIN IT','WEAKLY SEEN IS NOT WEAK'] and 'WEAKLY SEEN' not in b.system('general2free+memory+one+open'))
# 3a unknown is not 0
s=S();s['zones'][0]['known_enemy']='unknown';o,M=led(s);check('3a unknown Hotel: no group by name, no name kept','Hotel' not in o and 'Hotel' not in M.named.values());a=dict(jobs=[take('8A','Hotel')]);r,M=go(s,a,{'8A':'Hotel'});check('3a   and a name from before is over, no number',r=={} and M.named=={} and 'tune' not in a)
# 3b middle zones and small ones never
o,M=led(S());check('3b Charlie, middle, 120 known: a group in the text, no name to go in','Charlie' in o and 'Charlie' not in M.named.values());s=S();s['zones'][1].update(known_enemy=0,points=6);o,M=led(s);check('3b   also with 0 known and 6 points','Charlie' not in M.named.values())
s=S();s['zones'][0]['points']=2;o,M=led(s);check('3b Hotel with 2 points: no name',M.named=={});a=dict(jobs=[take('8A','Charlie')]);r,M=go(S(),a,{'8A':'Charlie'});check('3b   a name for it from elsewhere gives nothing',r=={} and 'tune' not in a)
# 3c the order that is carried out
s=S();s['groups'][1].update(order='hold Bravo',going_for='Bravo');a=dict(jobs=[take('10A','Hotel')],override=dict(take('10A','Bravo'),because='Help at Bravo'));r,M=go(s,a,{'10A':'Hotel'});check('3c job Hotel, override Bravo: nothing of the go-in',r=={} and M.named=={} and 'tune' not in a and 'go' not in a['jobs'][0])
a=dict(jobs=[take('10A','Bravo')],override=take('10A','Hotel'));r,M=go(s,a,{'10A':'Hotel'});check('3c job Bravo, override Hotel: it goes in, "now" stands in the override',r=={'10A':'Hotel'} and a['override']['go']=='now' and 'go' not in a['jobs'][0] and timers(a,10)==[0,0])
a=dict(jobs=[],override=[take('10A','Bravo'),take('10A','Hotel'),take('10A','Bravo')]);r,M=go(s,a,{'10A':'Hotel'});check('3c a list of overrides: the last one counts',r=={} and M.named=={});a=dict(jobs=[take('10A','Hotel'),take('10A','Charlie')]);r,M=go(s,a,{'10A':'Hotel'});check('3c two jobs for one group: the last one',r=={})
s['groups'].append(G('10B',{'Armor':3},900,[6,3],'Alpha'));a=dict(jobs=[take('10A','Hotel'),take('10B','Alpha')],override=take('10B','Bravo'));r,M=go(s,a,{'10A':'Hotel'});check('3c the same for its neighbour: override into 900 known, no timers for the bot',r=={'10A':'Hotel, job only'} and timers(a,10)==[None,None] and a['tune']=={'go_now@10':1})
M=b.Remind();M.named={'10A':'Hotel'};a=dict(jobs=[take('10A','Hotel')]);s=S();check('3c without his_word_rules a job for a group that was not asked is not carried out',b.go_in(M,s,a,{})=={} and M.named=={});M.named={'10A':'Hotel'};s['decide']=[dict(group='10A')];check('3c   asked: it is',b.go_in(M,s,a,{})=={'10A':'Hotel'})
# 3d no fresh job
for order,go_,want in(('hold Hotel','Hotel',{}),('fall_back Hotel','Hotel',{}),('take Bravo','Bravo',{}),('take Hotel','Hotel',{'10A':'Hotel'})):
    s=S();s['groups'][1].update(order=order,going_for=go_);a=dict(jobs=[]);r,M=go(s,a,{'10A':'Hotel'});check(f'3d no job, its order is "{order}": {want or "over"}',r==want and M.named==want and timers(a,10)==([0,0] if want else [None,None]))
# 3e one name for a zone, after a handover
s=S();s['zones']=[s['zones'][0],s['zones'][-1]];s['groups']=[s['groups'][1],s['groups'][2]]
for g in s['groups']:g.update(going_for='Hotel',order='take Hotel')
M=b.Remind();M.known=b.skills(whole=True);M.mid=True;L=[]
for t in(1000,1120):s['t']=t;st=copy.deepcopy(s);M.lessons(st);L.append(dict(M.named))
check(f'3e one name for a zone, and it stays (V912: no handover) {L}',all(len(x)==1 for x in L) and L[0]==L[1]);a=dict(jobs=[take(*next(iter(L[1].items())))]);r=b.go_in(M,s,a,W);check('3e   only that group goes in',list(r)==list(L[1]))
n={'8A':'Hotel','9A':'Lima'};b.give(n,'9A',zs[0]);check('3e a new name takes the old one away, of the zone and of the group',n=={'9A':'Hotel'});b.give(n,'9A',zs[1]);check('3e   sent to another kind of zone: its name is over',n=={})
# B3 first contact ends the timers for 120 s, "now" stays until 150
M=b.Remind();M.named={'10A':'Hotel'}
def step(t,known):
    s=S(t);s['zones'][0]['known_enemy']=known;s['groups'][1].update(order='take Hotel',going_for='Hotel');c=copy.deepcopy(s);M.own=dict(LIVE['tune']);M.lessons(c);a=dict(jobs=[take('10A','Hotel')]);r=b.go_in(M,s,a,W);return r,timers(a,10),a['jobs'][0].get('go')
check('B3 0 known: both timers',step(1000,0)==({'10A':'Hotel'},[0,0],'now'));check('B3 1 known: "now" stays, the timers end',step(1012,1)==({'10A':'Hotel, job only'},[None,None],'now'));check('B3 149 known: the same',step(1024,149)[1:]==([None,None],'now'));check('B3 0 again after 60 s: still none',step(1084,0)[1]==[None,None]);check('B3   after 119 s too',step(1143,0)[1]==[None,None]);check('B3   120 s after the last one: again',step(1144,0)[1]==[0,0]);check('B3 150 known: over',step(1156,150)==({},[None,None],None) and M.named=={})
s=S(900);s['zones'][0]['known_enemy']=40;M=b.Remind();M.own=dict(LIVE['tune']);M.lessons(copy.deepcopy(s));M.named={'10A':'Hotel'};s=S(950);a=dict(jobs=[take('10A','Hotel')]);check('B3 seen 50 s before the go-in was on: none',b.go_in(M,s,a,W)=={'10A':'Hotel, job only'})
s=S();s['groups'].append(G('10B',{'Armor':3},900,[6,3],'Charlie'));a=dict(jobs=[take('10A','Hotel')]);r,M=go(s,a,{'10A':'Hotel'});check('B3 its neighbour attacks Charlie with 120 known: no timers for the bot',r=={'10A':'Hotel, job only'} and timers(a,10)==[None,None]);s['groups'][-1]['group']='8B';a=dict(jobs=[take('10A','Hotel')]);r,M=go(s,a,{'10A':'Hotel'});check('B3   another bot does not matter',timers(a,10)==[0,0])
# V854 the timers wait for our own eyes: a look at the group's own zone 0 to 90 s ago, as a number
def look(v,M=None):
    s=S();s['groups'][1].update(order='take Hotel',going_for='Hotel');M=M or b.Remind();M.named={'10A':'Hotel'}
    if v is None:del s['zones'][0]['looked_seconds_ago']
    else:s['zones'][0]['looked_seconds_ago']=v
    a=dict(jobs=[take('10A','Hotel')]);r=b.go_in(M,s,a,W);return r,timers(a,10),a['jobs'][0].get('go'),a.get('tune',{}).get('go_now@10'),M.named
for v in(-1,91,None,'unknown','60',True,float('nan')):check(f'V854 looked {v}: job only, the name stays',look(v)==({'10A':'Hotel, job only'},[None,None],'now',1,{'10A':'Hotel'}))
for v in(0,90,45.5):check(f'V854 looked {v}: both timers',look(v)==({'10A':'Hotel'},[0,0],'now',1,{'10A':'Hotel'}))
M=b.Remind();check('V854 looked at again: the timers come with the next answer',[look(v,M)[1] for v in(-1,400,12)]==[[None,None],[None,None],[0,0]])
# V857 B (TARS #899, later.py): the two timers are for the whole bot, so the zone another tank group of it attacks must be seen too
def beside(look,units={'Armor':3},name='10B',owner='enemy'):
    s=S();s['groups'].append(G(name,units,900,[6,3],'Bravo'));s['zones'][2].update(known_enemy=0,owner=owner,looked_seconds_ago=look);s['zones'][2].pop('looked_seconds_ago') if look is None else None;a=dict(jobs=[take('10A','Hotel')]);r,M=go(s,a,{'10A':'Hotel'});return r,timers(a,10)
for v_ in(-1,91,400,None,'unknown',True):check(f'V857 its neighbour attacks a zone looked at {v_}: job only',beside(v_)==({'10A':'Hotel, job only'},[None,None]))
for v_ in(0,90):check(f'V857 its neighbour attacks a zone looked at {v_}: both timers',beside(v_)==({'10A':'Hotel'},[0,0]))
check('V857 a neighbour without tanks, of another bot, or at a zone of ours does not matter',all(beside(400,**k)==({'10A':'Hotel'},[0,0]) for k in(dict(units={'Inf':5}),dict(name='8B'),dict(owner='ours'))))
# 4 all or nothing
s=S();s['groups'][1].update(order='take Hotel',going_for='Hotel');del s['zones'][1]['known_enemy'];a=dict(jobs=[take('10A','Hotel')],plan='x');a0=copy.deepcopy(a);M=b.Remind();M.named={'10A':'Hotel'}
try:b.go_in(M,s,a,W);ok=False
except KeyError:ok=a==a0 and M.named=={'10A':'Hotel'}
check('4 a fault in go_in leaves the answer and the names as they were',ok)
for f,name in((b.mid_targets,'mid_targets'),(b.weak_zones,'weak_zones')):
    s=S(1000,3);late,names={'x':('1A',1,2)},{'1A':'Lima'};s['zones'][1]['pos']=None;s['zones'][1]['known_enemy']=100;s['groups'][0]['going_for']=s['groups'][2]['going_for']='Bravo';r=f(s,{},late,names);check(f'4 a fault at the second zone in {name}: nothing said, names and clocks untouched',r=='' and late=={'x':('1A',1,2)} and names=={'1A':'Lima'})
    s=S(1000,3);late,names={},{};r=f(s,{},late,names);check(f'4   without a fault {name} does write them',r!='' and late!={} and ('Hotel' in names.values() or f is b.mid_targets))
# 5 tune.json is read once for an answer, through the server
from http.client import HTTPConnection
n=[0];real=dict(T)
def counted(p=None):n[0]+=1;return dict(real) if n[0]%2 else {}
src=open(D+'/bridge.py').read();post=src[src.index('def do_POST'):src.index("print(f'general {a.general}")];check('5 one read of tune.json in do_POST, none in what it calls with it',post.count('tune()')==1 and 'M.own = now_' in post)
b.tune=counted;M=b.Remind();M.own=dict(real);M.mid=True;M.known=b.skills(whole=True);M.lessons(S());check('5 the reminders and the order do not read it again',n[0]==0);b.tune=lambda p=None:dict(T)
# 6 no income in the middle
X={**T,**{f'mid_{k}':9 for k in b.PURSE},'mid_income_factor@9':9};check('6 no mid_ number reaches his income',b.by_round(X,S())==b.by_round(T,S()) and b.by_round({**T,'mid_all_in@9':7},S())[0]['all_in@9']==7);from income import NAMES;check('6   PURSE has every number of income.py',set(NAMES)<=set(b.PURSE))
# 8 round 3 and the middle start clean, once
def list3(mid,was=()):
    M=b.Remind();M.known=b.skills(whole=True);M.own=dict(T);o=[]
    for s,part in [*was,(S(2100,3),'3')]:M.mid=part=='m';M.round3=part=='3';c=copy.deepcopy(s);M.lessons(c);o.append(c.get('order_from_high_command',''))
    return o[-1],M
old=S(1900);old['zones'][0]['pos']=[6.4,3.1];a_,M1=list3(0);b_,M2=list3(0,[(old,'m'),(S(2030),'m'),(S(2090),'m')]);check('8 the first list of round 3 is word for word the same with a middle before it',a_==b_ and 'BEST TARGETS' in a_ and M1.named==M2.named and M1.slow==M2.slow)
M=b.Remind();M.own=dict(T);M.known=b.skills(whole=True);M.named={'1A':'Lima'};M.slow={'Lima':('1A',1,2)};M.contact={'Lima':5};M.mid=True;M.lessons(S(1000));x=(dict(M.slow),'1A' in M.named);M.lessons(S(1012));check('8 the same when the middle begins; the second question keeps what the first one wrote; contacts stay',x[1] is False and 'Lima' not in x[0] and x[0]!={} and M.slow!={} and M.contact['Lima']==5)
# the steps
c=dict(LIVE['tune']);seen=[]
for k,d in NUM.items():c.update(d);seen.append((k,b.by_round(c,S())[0].get('empty_go',0),b.by_round(c,S(800))[0].get('empty_go',0),b.by_round(c,S(2200,3))[0].get('empty_go',0)))
check(f'steps: no go-in before step 3, never before 900 s {[x[1:] for x in seen]}',[x[1:] for x in seen]==[(0,0,0)]*2+[(1,0,1)]*6);WANT=[('step 1',dict(round3_by_time=1,mid_allout_from=900,mid_go_now=1,mid_his_word_rules=1)),('step 2',dict(empty_behind=1,probe_names=1)),('step 3',dict(round3_empty_go=1,mid_empty_go=1)),('step 4',dict(weak_middle=1)),('step 5',dict(round3_strike_behind=120)),('round 3 first',dict(round3_keep_attacks=1)),('lessons',dict(lessons_keep=1)),('open zones',dict(open_go=1))]
whole=lambda N:len(N)==len(WANT) and all(k.startswith(w) and d==v for (k,d),(w,v) in zip(N.items(),WANT));check('   every block of numbers.json is there, in its order, with its values (TARS #908)',whole(NUM));check('   one block less, one value other: not whole',not any(whole({k:v for k,v in NUM.items() if k!=q}) for q in NUM) and not whole({**NUM,list(NUM)[-1]:{'open_go':2}}))
check('   no plain empty_go in numbers.json','empty_go' not in ALL and 'round3_sead_alone' not in ALL)
print('BAD',bad);sys.exit(bad>0)
