"""the fact no_eyes and the lesson RECON FOR EVERY BIG GROUP (Virgil V503, V506): lesson_test.py, exit code 1 when one fails"""
import sys,os,copy; sys.path.insert(0,os.path.dirname(os.path.abspath(__file__))); import bridge
K=[k for k in bridge.skills() if k.name.startswith('RECON FOR EVERY')]; bad=0
def st(t=400,groups=(),bots=((8,0),(9,0)),ours=5000,his=5000,mine=8,theirs=8):
    z=lambda n,o,p:dict(zone=n,points=p,owner=o,place='middle',pos=[5,5],forest=0,buildings=0,looked_seconds_ago=1,our_points_going=0,enemy_inside=False,known_enemy=0)
    return dict(v=2,t=t,phase='battle',events=[],our_spawn=[8,4],enemy_spawn=[3,5],zones=[z('Alpha','ours',mine),z('Bravo','enemy',theirs)],groups=[dict(group=g,units=u,points=500,in_wave=0,pos=[5,5],going_for='Alpha',state='holds') for g,u in groups],bots=[dict(bot=b,support={'Recon':r} if r else {}) for b,r in bots],our_points=ours,enemy_total_estimate=his)
FULL='Recon: recon infantry = FA Scouts 35 max 8 (3 men, anti-tank 400 m, slow rides only), PLA Snipers (1144) 65 max 4 (3 men, no anti-tank weapon) | recon helicopter = OH-58D 55 max 4; Transport: recon vehicle = M7 BFIST 95 max 4, M981 FISTV 60 | transport = Humvee 45 max 6; rides for squads: Humvee'
D={b:FULL for b in(1,8,9,10)}
def says(s,d=None): return bridge.reminders(s,K,D if d is None else d)
def check(n,ok):
    global bad; print('ok ' if ok else 'BAD',n); bad+=not ok
six={'Armor':2,'Inf':4}
check('one lesson of that name',len(K)==1)
r=says(st(groups=[('8A',six)])); check('six units, no recon: bot and group are named',len(r)==1 and 'bot 8 ' in r[0] and ' 8A' in r[0] and 'ONE recon squad' in r[0])
check('five units: nothing',not says(st(groups=[('8A',{'Armor':1,'Inf':4})])))
check('recon in the biggest group: nothing',not says(st(groups=[('8A',{**six,'Recon':1})])))
check('one recon in support, group without: still short',len(says(st(groups=[('8A',six)],bots=((8,1),))))==1)
check('two in support (watch posts): nothing, he does not buy without end',not says(st(groups=[('8A',six)],bots=((8,2),))))
check('one in support and one in another group: nothing',not says(st(groups=[('8A',six),('8B',{'Inf':1,'Recon':1})],bots=((8,1),))))
check('a small group without recon is not the question',not says(st(groups=[('8A',{**six,'Recon':1}),('8B',{'Inf':4})])))
r=says(st(groups=[('8A',six),('9A',{'Inf':9})])); check('one reminder for two bots, the bigger group first','bot 9 ' in r[0] and len(r)==1)
r=says(st(groups=[('8A',six),('9A',{'Inf':9})],bots=((8,0),(9,1)))); check('the bot with fewer recon units before the bigger group','bot 8 ' in r[0])
check('bot 1 is not bot 10',not says(st(groups=[('10A',six)],bots=((1,0),(10,2)))))
check('before 180 s: nothing',not says(st(t=179,groups=[('8A',six)])) and len(says(st(t=180,groups=[('8A',six)])))==1)
check('pushed back: line units first',not says(st(groups=[('8A',six)],ours=3000,his=9000,mine=4,theirs=12)))
check('deployment: nothing',not says({**st(groups=[('8A',six)]),'phase':'deployment'}))
check('no groups, no units, empty support',not says(st()) and not says(st(groups=[('8A',{})])))
# what is left to buy (V506)
def lim(s,**l): s['bots'][0]['unit_limits']={k.replace('_',' '):v for k,v in l.items()}; return s
no={'PLA Snipers (1144)':'4 of 4 used, NONE LEFT','FA Scouts':'8 of 8 used, NONE LEFT'}; one=lambda l:says(lim(st(groups=[('8A',six)],bots=((8,0),)),**l)); r=one({})
check('squads left: named as the deck names them, no vehicle','ONE recon squad (FA Scouts or PLA Snipers (1144)) for 8A' in r[0])
r=one({'FA Scouts':'8 of 8 used, NONE LEFT'}); check('one kind used up: only the other one','ONE recon squad (PLA Snipers (1144)) for 8A' in r[0])
r=one({'FA Scouts':'7 of 8 used, 1 left'}); check('one left is left','(FA Scouts or PLA' in r[0])
r=one(no); check('no squad left: a recon vehicle','ONE recon vehicle (M7 BFIST or M981 FISTV) for 8A' in r[0])
check('no squad and no vehicle left: silent',not one({**no,'M7 BFIST':'4 of 4 used, NONE LEFT','M981 FISTV':'2 of 2 used, NONE LEFT'}))
s8=lambda:st(groups=[('8A',six)],bots=((8,0),)); r=says(s8(),{8:'Inf: line infantry = X 20; Transport: recon vehicle = BRDM-2 40 max 6 | transport = Y 20'}); check('deck without recon infantry: a recon vehicle','ONE recon vehicle (BRDM-2) for 8A' in r[0])
TWO='AT: recon vehicle = BRM-3K 70 max 2, PRP-5G 70 max 2 | AT infantry = X 35 max 4; Transport: recon vehicle = BRDM-2M 25 max 6, PRP-5G 70 max 2; Air: strike plane = Y 265'; u='2 of 2 used, NONE LEFT'   # a class under two roles (TARS #872)
two=lambda l:says(lim(s8(),**l),{8:TWO}); r=two({}); check('a class under two roles: both parts, each name once','ONE recon vehicle (BRM-3K or PRP-5G or BRDM-2M) for 8A' in r[0])
r=two({'BRM-3K':u,'PRP-5G':u}); check('the first part used up: the second one is named','ONE recon vehicle (BRDM-2M) for 8A' in r[0]); check('both parts used up: silent',not two({'BRM-3K':u,'PRP-5G':u,'BRDM-2M':u}))
check('deck with neither: silent',not says(s8(),{8:'Heli: recon helicopter = OH-58D 55 max 4; Inf: line infantry = X 20'})); check('deck not known (bridge started in the match): silent',not says(s8(),{}))
r=says(st(groups=[('8A',{'Inf':9}),('9A',six)]),{8:'Inf: line infantry = X 20',9:FULL}); check('a bot that can get none does not keep the other one from being named','bot 9 ' in r[0])
R=bridge.Remind(); R.known=K; q=s8(); q['t']=10; q['bots'][0]['deck']=FULL; R.lessons(q); q=s8(); R.lessons(q); check('the deck of the first question is remembered',any('ONE recon squad (FA Scouts' in x for x in R.now)); check('and does not go to him again','deck' not in q['bots'][0] and 'FA Scouts 35' not in str(q))
class M(bridge.Decks):
    system='x'
    def __init__(s): pass
m=M(); m.known=K; import json; q=s8(); q['bots'][0]['deck']=FULL; q['t']=20; m.messages(json.dumps(q)); m.messages(json.dumps(s8())); check('the same for a model without a session (Decks)',any('ONE recon squad' in x for x in m.now))
a=bridge.skills(); check('behind AA for tanks and line units',K[0].rank>max(k.rank for k in a if k.name.startswith(('TANKS NEED','LINE UNITS'))))
R=bridge.Remind(); R.deck_texts=dict(D); s=st(groups=[('8A',six)]); n=0
for t in range(200,400,10): q=copy.deepcopy(s); q['t']=t; R.lessons(q); n+=any(x.startswith('RECON FOR EVERY') for x in q.get('lessons_that_apply_now',[]))
check('once a minute at most: 4 times in 200 s',n==4); print('BAD',bad); sys.exit(bad>0)
