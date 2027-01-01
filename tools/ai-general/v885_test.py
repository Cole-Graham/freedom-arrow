"""v885: the three corrections of "behind" (Virgil V885 3, TARS #900) and the artillery at 0. Exit 1 when one fails"""
import sys,os,json,copy;sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)));import bridge as b
bad=0
def check(n,ok):
    global bad;print('ok ' if ok else 'BAD',n);bad+=not ok
B=json.load(open(os.path.join(os.path.dirname(os.path.abspath(__file__)),'behind.json')));T={**B,'all_in':1500,'wave_some_points':100,'leave_infantry':4,'round3':1,'round3_all_in':2500,'round3_leave_infantry':1}
Z=lambda n,p,o,k,pos:dict(zone=n,points=p,owner=o,known_enemy=k,pos=pos,looked_seconds_ago=1);Gr=lambda n,pts,m,w,pos,go:dict(group=n,points=pts,can_move=m,in_wave=w,pos=pos,going_for=go,order='take '+go)
def S(t=1800,us=18,he=22,r=2,ours=90,theirs=96,alpha=0,india=130,ten='Ours'):return dict(v=2,phase='battle',t=t,score=dict(round=r,ours=ours,theirs=theirs),zones=[Z('Ours',us,'ours',0,[3.1,4.9]),Z('India',he-4,'enemy',india,[3.5,2.3]),Z('Alpha',4,'enemy',alpha,[2.1,4.3])],groups=[Gr('8B',2200,1470,35,[3,4.9],'India'),Gr('10A',900,700,500,[3.9,3.3],ten)])
# 1 only while he is behind, and the time begins again
R=b.Remind();R.known=[];R.told={};R.own=dict(T)
check('behind: after two minutes it comes',[bool(R.far(S(t=t))) for t in(1800,1925)]==[False,True])
R.told={};check('ahead: nothing, and what was counted is gone',not R.far(S(t=2000,us=30,he=22)) and R.stands=={})
check('behind again: two minutes from there',[bool(R.far(S(t=t))) for t in(2010,2100,2131)]==[False,False,True])
R=b.Remind();R.known=[];R.told={};R.own=dict(T);check('level zones, ahead in the score: nothing',not any(R.far(S(t=t,us=22,ours=99)) for t in(1800,1950,2100)))
# 2 no zone without a number
W={'8B':('India',1600)};r=b.too_far(S(alpha='unknown',ten='Alpha'),dict(W));check('the target known: the other group is named for it',bool(r) and '10A takes India' in r[1] and 'Alpha' not in r[1])
r=b.too_far(S(alpha='unknown'),dict(W));check('Alpha not looked at: never named',not r or 'Alpha' not in r[1])
r=b.too_far(S(india='unknown'),dict(W));check('India not looked at: no other group is sent there',bool(r) and '10A takes' not in r[1] and '8B takes Alpha first' in r[1])
check('nothing with a number: nothing is said',b.too_far(S(alpha='unknown',india='unknown'),dict(W)) is None)
# 3 the three do not mix
M={**T,'mid_allout_from':900,'mid_all_in':2000};n,_=b.by_round(M,S(t=1000));check('middle on: its own numbers, none of behind_',n['all_in']==2000 and n['wave_some_points']==100 and n['leave_infantry']==4 and 'watch_cap' not in n and 'wave_least' not in n)
check('before the middle: behind_ counts',b.by_round(M,S(t=600))[0]['all_in']==2500 and b.by_round(M,S(t=600))[0]['watch_cap']==2)
n,l=b.by_round(T,S(r=3,t=2200));m,_=b.by_round({k:v for k,v in T.items() if not k.startswith('behind')},S(r=3,t=2200));check('round 3: word for word the numbers without behind',l and n==m)
# the artillery at 0
# the artillery: one rulebook for a match, the live one while it is off (V902 1)
D=os.path.join(os.path.dirname(os.path.abspath(b.__file__)),'skills');import glob
T3=lambda **k:{s.name:s for s in b.skills(whole=True,**k)};off,on=T3(),T3(arty=True);check('off: ROCKETS AGAINST, on: BREAK THE POSITION, the same number of lessons',len(off)==len(on) and any(n.startswith('ROCKETS AGAINST') for n in off) and not any(n.startswith('BREAK') for n in off) and any(n.startswith('BREAK THE POSITION') for n in on) and not any(n.startswith('ROCKETS AGAINST') for n in on))
check('the field "artillery" stands in no rulebook while it is off',not any('"artillery"' in s.text or 'arty' in str(s.say) for s in off.values()));l='general2free+memory+one+open';check('one level, two rulebooks',b.system(l)!=b.system(l+'+arty') and b.system(l+'+arty').count('BREAK THE POSITION.')==1 and 'ROCKETS AGAINST A DUG-IN ENEMY.' in b.system(l))
# 2 the wait of the reminder is the number that counts at that moment (V902 2)
def Q(t,own):
    s=S(t=t,ten='India');s['zones'][1]['known_enemy']=900;s.update(events=[],fires=[],decide=[],our_points=4000,artillery={'8':dict(alive='1 MLRS, 0 howitzer, 2 mortar')});[z.update(contested=False,our_points_going=0) for z in s['zones']];[g.update(units={'Armor':3,'Inf':4},enemy_near=0,friends_near=0,state='') for g in s['groups']];s['bots']=[dict(bot=8,support={},your_fund=10),dict(bot=10,support={},your_fund=10)]
    return [x for x in b.reminders(s,b.skills(whole=True,arty=True),{},{},own) if x.startswith('BREAK')]
w=Q(700,{'arty_floors':1});check(f'before the middle: wait true {w[:1]}',bool(w) and '"wait": true' in w[0]);w=Q(1000,{'arty_floors':1,'mid_allout_from':900,'mid_arty_wait':0});check('in the attack in the middle: wait false',bool(w) and '"wait": false' in w[0] and '"wait": true' not in w[0])
check('round 3: the live list of lessons, BREAK THE POSITION not in it',b.ROUND3_LESSONS==('TANKS NEED AA','ROCKETS AGAINST','BIG GUNS'))
src=open(b.__file__).read();check('at 0 the wording of what he buys when pushed back is the live one','No AA and no artillery on the list, and "lean" AA 0.25 and Arty 0.25' in src and "if s.get('artillery') else" in src)
print('BAD',bad);sys.exit(bad>0)
