"""v721: the numbers while he is behind, and the reminder TOO FAR TO ATTACK. Exit 1 when one fails"""
import sys,os,json,copy;sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)));import bridge as b
bad=0
def check(n,ok):
    global bad;print('ok ' if ok else 'BAD',n);bad+=not ok
B=json.load(open(os.path.join(os.path.dirname(os.path.abspath(__file__)),'behind.json')));T={**B,'all_in':1500,'wave_some_points':100,'leave_infantry':4,'round3':1,'round3_all_in':2500,'round3_leave_infantry':1}
Zn=lambda n,p,o,k,pos:dict(zone=n,points=p,owner=o,known_enemy=k,pos=pos,looked_seconds_ago=1);Gr=lambda n,pts,m,w,pos,go,o='take':dict(group=n,points=pts,can_move=m,in_wave=w,pos=pos,going_for=go,order=o+' '+go)
def S(t=1800,us=18,he=22,r=2,ours=98,theirs=96):return dict(v=2,phase='battle',t=t,score=dict(round=r,ours=ours,theirs=theirs),zones=[Zn('Ours',us,'ours',0,[3.1,4.9]),Zn('India',he-4,'enemy',130,[3.5,2.3]),Zn('Alpha',4,'enemy',0,[2.1,4.3])],groups=[Gr('8B',2200,1470,35,[3,4.9],'India'),Gr('10A',900,700,500,[3.9,3.3],'Alpha')])
n,l=b.by_round(T,S());check('98:96 ahead on the score, 18:22 in zone points: he is losing, the set holds',not l and n['all_in']==2500 and n['watch_cap']==2 and n['leave_infantry']==2 and n['wave_some_points']==400 and n['wave_least']==.4)
off={'all_in':1500,'wave_some_points':100,'leave_infantry':4};check('level and ahead: as today',b.by_round(T,S(us=22,he=22))[0]==off and b.by_round(T,S(us=26,he=22))[0]==off);check('before 5:00: as today',b.by_round(T,S(t=299))[0]==off);check('switch off: as today',b.by_round({**T,'behind':0},S())[0]==off)
n,l=b.by_round(T,S(r=3));check('V885: in round 3 no behind_ number counts',l and n['leave_infantry']==1 and n['all_in']==2500 and n['wave_some_points']==100 and 'watch_cap' not in n);check('no name with behind or round3 leaves',not any(k.startswith(('behind','round3')) for s in(S(),S(r=3),S(us=30),{}) for k in b.by_round(T,s)[0]));check('a state that is broken: as today',b.by_round(T,dict(v=2,phase='battle',t=900,zones=None))[0]==off)
check('the lesson asks the same test','and zp_behind and' in open(os.path.join(os.path.dirname(os.path.abspath(b.__file__)),'skills/attack-when-behind.md')).read() and b.losing(S()['zones']) and not b.losing(S(us=22)['zones']))
# the reminder
m={};s=S();check('not at once',b.too_far(s,m) is None and m=={'8B':('India',1800)});s['t']=1915;check('not before two minutes',b.too_far(s,m) is None);s['t']=1921;r=b.too_far(s,m);print('  ',r and r[1]);check('after two minutes, with what he can do',r[0]=='8B' and '8B takes Alpha first' not in r[1] and '10A takes India, it stands 1.1 km from it' in r[1] and '35 of its 2200 points' in r[1] and '2.6 km away' in r[1])
s['groups'][1]['going_for']='Ours';r=b.too_far(s,m);check('a zone near enough that nobody goes for',' 8B takes Alpha first (4 points, 0 known, 1.1 km from it)' in r[1])
q=copy.deepcopy(s);q['groups']=q['groups'][:1];q['zones'][2]['owner']='ours';check('nothing he can do: nothing is said',b.too_far(q,m) is None and '8B' in m)
q=copy.deepcopy(s);q['groups'][0].update(going_for='Alpha',pos=[2.4,4.4]);m2=dict(m);check('another order: the time starts again',b.too_far(q,m2) is None and '8B' not in m2)
for k,v in(('in_wave',600),('points',200),('order','hold India'),('pos',[3.4,3.4])):q=copy.deepcopy(s);q['groups'][0][k]=v;check(f'not with {k} {v}',b.too_far(q,dict(m)) is None)
keep=b.tune;b.tune=lambda p=None:dict(T);R=b.Remind();R.known=[];R.told={};said=[]
for t in range(600,1500,15):
    c=copy.deepcopy(S(t=t));c.update(bots=[dict(bot=8,support={}),dict(bot=10,support={})],events=[],our_points=3000)
    R.told=R.told or {};R.round3=False;said+=[t]*bool(R.far(c))
check(f'once in four minutes for a group {said}',said==[720,960,1200,1440]);R.round3=True;R.told={};check('silent in round 3',R.far(S(t=2200)) is not None and not R.far(S(t=2200)));b.tune=lambda p=None:{**T,'behind':0};R.round3=False;check('switch off: silent',not R.far(S()));b.tune=keep
import copy as _c;_s=S();_s['zones'][1]['known_enemy']='unknown';_w=b.weak_zones(_s);check('V758: a zone nobody has looked at is called unknown, not 0','India (18 points, unknown)' in _w and '0 known' not in _w.split('India')[1].split(')')[0] and 'Alpha (4 points, 0 known)' in _w)
# V857: a behind_ number never touches his income; the reminder reads the numbers of this question, not the file again
_n,_=b.by_round({**T,'behind_income_up':9,'behind_income_factor@8':9,'income_up':1},S());check('no behind_ number reaches his income',_n['income_up']==1 and 'income_factor@8' not in _n and _n['all_in']==2500)
b.tune=lambda p=None:1/0;R=b.Remind();R.known=[];R.told={};R.own=dict(T);said=[bool(R.far(S(t=t))) for t in(1800,1925)];b.tune=keep;check('the reminder uses the numbers that were read for this question',said==[False,True])
# V761: the three states of "behind"
_h=lambda **k:b.by_round(T,S(**k))[0].get('all_in')==2500
check('V761: fewer zone points and ahead in the score: behind',_h(us=18,he=22,ours=98,theirs=96));check('level on the zones and behind in the score: behind',_h(us=22,he=22,ours=90,theirs=96) and not _h(us=22,he=22,ours=96,theirs=96));check('behind in the score with more zone points: he is catching up, as today',not _h(us=26,he=22,ours=60,theirs=96))
_q=S(us=22,he=22);_q.pop('score');check('a state without a score: zone points alone',b.by_round(T,_q)[0].get('all_in')==1500)
_z=copy.deepcopy(s);_z['zones'][2]['known_enemy']='unknown';_z['groups'][1]['going_for']='Ours';_r=b.too_far(_z,{'8B':('India',1700)});check('V885: TOO FAR sends nobody to a zone that nobody has looked at',_r is None or 'Alpha' not in _r[1])
_own={'behind','round3',*B,*(lambda d:{k for v in d.values() for k in (v if isinstance(v,dict) else [])}|{k for k,v in d.items() if not isinstance(v,dict)})(json.load(open(os.path.join(os.path.dirname(os.path.abspath(__file__)),'numbers.json')))),'round3', 'round3_income_up', 'round3_income_rise', 'round3_go_now', 'round3_his_word_rules', 'round3_wave_push', 'round3_wave_power', 'round3_wave_join', 'round3_wave_late', 'round3_fallback_at', 'round3_fallback_against', 'round3_all_in', 'round3_leave_infantry', 'round3_guard_job', 'round3_guard_refused','round3_income_top','round3_arty_wait','round3_arty_make_up','arty_floors'};_live=json.load(open('/home/sam/tars/work/ba-dev/replicas/codex/work/ai-server/tune.json'));_odd=[k for k in _live if k.startswith(('behind','round3')) and k not in _own];check(f'no number in the live tune.json begins with behind or round3 and is not one of ours {_odd}',not _odd)
print('BAD',bad);sys.exit(bad>0)
