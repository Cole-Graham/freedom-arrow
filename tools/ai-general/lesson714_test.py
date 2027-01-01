"""open_zone, holders, softest and the two lessons of V714: exit code 1 when one fails"""
import sys,os,copy;sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)));import bridge as b
bad=0
def check(n,ok):
    global bad;print('ok ' if ok else 'BAD',n);bad+=not ok
Z=lambda n,o,p,place,pos,k=0:dict(zone=n,points=p,owner=o,place=place,pos=pos,forest=0,buildings=0,looked_seconds_ago=1,our_points_going=0,enemy_inside=False,known_enemy=k,contested=place=='middle')
G=lambda g,z,pos,mv=900,o='hold':dict(group=g,units={'Armor':2,'Inf':3},points=mv,can_move=mv,in_wave=mv,pos=pos,going_for=z,state='fights',order=f'{o} {z}')
def st(zones,groups,t=600,ours=9000,his=9000,ev=()):return dict(v=2,t=t,phase='battle',events=list(ev),our_spawn=[9,4],enemy_spawn=[1,4],zones=zones,groups=groups,bots=[dict(bot=8,support={'AA':9,'Recon':3})],our_points=ours,enemy_total_estimate=his)
base=lambda **k:[Z('Home','ours',8,'our side',[8,4]),Z('Bravo','enemy',2,'middle',[5,4],k.get('b',0)),Z('Alpha','enemy',2,'middle',[5,2],k.get('a',1500)),Z('Charlie','enemy',2,'middle',[5,6],k.get('c',900)),Z('His','enemy',8,'enemy side',[2,4],0)]
def m(s):s=copy.deepcopy(s);b.lanes(s);return b.facts(s)['match'][0]
def says(s,n):s=copy.deepcopy(s);R=b.Remind();R.lessons(s);return next((x for x in R.now if x.startswith(n)),'')
T,A='TAKE WHAT IS OPEN','ATTACK WHEN YOU ARE BEHIND'
two=[G('8A','Alpha',[6,2]),G('9A','Charlie',[6,6],700)];s=st(base(),two);q=m(s);check('open zone is Bravo, the home side of the enemy does not count',q['open_zone'].zone=='Bravo' and q['holders']==2)
check('the one that holds with too little goes',q['open_zone'].taker in('8A','9A') and says(s,T).count('Bravo')==2)
check('a group already on the way: nothing',not m(st(base(),two+[G('10A','Bravo',[6,4],300,'take')]))['open_zone'].zone)
check('150 known: not open',not m(st(base(b=150),two))['open_zone'].zone and m(st(base(b=149),two))['open_zone'].zone=='Bravo')
z=base();z[0]['points']=2;check('ahead: not a word',not says(st([dict(x,owner='ours') if x['zone'] in('Alpha','Charlie','His') else x for x in base()],two),T))
check('before 240 s: nothing',not says(st(base(),two,t=239),T) and says(st(base(),two,t=240),T))
w=base();w.append(Z('Delta','enemy',4,'middle',[5,7.5],0));check('more points before nearer',m(st(w,two))['open_zone'].zone=='Delta')
r=m(st(base(),[G('8A','Alpha',[6,2],900,'take'),G('9A','Charlie',[6,6],1200)]));check('a group that stands goes before one that attacks',r['open_zone'].taker=='9A')
check('no group big enough: nothing',not m(st(base(),[G('8A','Alpha',[6,2],250)]))['open_zone'].zone)
x=base(b=400,a=1500,c=900);s=st(x,[G('8A','Alpha',[6,2.5]),G('9A','Charlie',[6,5.5],700)]);q=m(s);check('softest and the pair',q['softest'].zone=='Bravo' and sorted(q['softest'].pair.split(' and '))==['8A','9A'] and 'Bravo (400 known)' in says(s,A))
check('smaller army: no attack',not says(st(x,[G('8A','Alpha',[6,2.5]),G('9A','Charlie',[6,5.5],700)],ours=8000),A));check('beaten there: not that one',m(st(x,s['groups'],ev=['wave beaten at Bravo']))['softest'].zone!='Bravo')
main=lambda s:[y for y in b.reminders((lambda c:(b.lanes(c),c)[1])(copy.deepcopy(s)),b.skills(whole=True)) if y.startswith('MAIN EFFORT')]
s=st(base(),two);g=m(s)['open_zone'];check('MAIN EFFORT does not tell the taker to hold where it leaves',not any(y.startswith(f'MAIN EFFORT: {g.leaves}:') for y in main(s)) and len(main(s))==1)
s=st(copy.deepcopy(base()[:4]),copy.deepcopy(two));del s['groups'][0]['pos'];R=b.Remind();c=copy.deepcopy(s);R.lessons(c);check('a group without a place: no fault, other reminders live',isinstance(R.now,list))
s=st(base(),two);s['unknown']=True;s['zones'][1]['known_enemy']='unknown';check('nobody has looked: "unknown" in the words',says(s,T).find('unknown known')>0 or 'unknown' in says(s,T))
_k=b.tune;b.tune=lambda p=None:{**_k(),'behind':1};q=m(s);b.tune=_k;check('v857, with "behind" on: that zone is not called open and not the weakest, no group is sent there by name (TARS #895); off: as today',s['zones'][1]['zone'] not in(q['open_zone'].zone,q['softest'].zone) and s['zones'][1]['zone'] in(m(s)['open_zone'].zone,m(s)['softest'].zone))
check('the rulebook of today has both',T in b.system('general2free+memory+one+open') and A in b.system('general2free+memory+one+open'));N='GROUND MONEY ATTACKS'
s=st(base(),two,ours=9000);q=m(s)['outside'];check('outside = all but the groups; AA and guns counted',(q.groups,q.out,q.aa,q.arty)==(1600,7400,9,0))
check('ahead, early or small outside: nothing about money',not says(st(base(),two,t=299),N) and not says(st(base(),two,ours=2400),N) and not says(st([dict(x,owner='ours') if x['zone'] in('Alpha','Charlie','His') else x for x in base()],two),N))
c=copy.deepcopy(s);c['bots'][0]['support']={'AA':2};check('few AA: nothing',not says(c,N));c['bots'][0]['support']={'AA':True,'Arty':None};check('odd counts: no fault',isinstance(m(c)['outside'].aa,int));c=copy.deepcopy(s);c['our_points']=None;check('no army number: nothing',not says(c,N))
AA='TANKS NEED AA AND APS';DK={8:'AA: short-range SAM = PLA PGL-625 170 max 4, PLA Catalogue PGZ-95 110 max 4, PLA PGZ-09 80 max 4, SLAMRAAM 110 max 4 | AA infantry = PLA QW-2 Team 55 max 6 (4 men, no anti-tank weapon); Inf: x = y 1'}
def h(army,lim=None,aa=3,dk=DK):
    s=st(base(),[dict(G('8A','Alpha',[6,2]),aa=aa),dict(G('8B','Charlie',[6,6],700),aa=0)]);s['enemy_army']=army;s['bots'][0]['unit_limits']=lim or {};s=copy.deepcopy(s);b.lanes(s);return b.facts(s,dk)['match'][0]
q=h({'attack helicopter':[2,0,5]},{'PLA AA Troopers 防空班':'3 of 6 used, 3 left'});check('helicopters about, only 900 with the tanks: asks for the one that reaches farthest, by name',q['heli'].short==2 and 'PLA PGL-625 (reaches 2,200 m)' in q['aa_ask'] and not any(n in q['aa_ask'] for n in('QW-2','PGZ','SLAMRAAM')))
check('enough long ones: nothing',not h({'attack helicopter':[2,0,5]},{'PLA PGL-625':'3 of 4 used, 1 left'})['heli'].short)
check('seen 300 s ago counts, 301 not, shot down not',h({'attack helicopter':[0,1,300]})['heli'].on and not h({'attack helicopter':[0,1,301]})['heli'].on and not h({'attack helicopter':[0,3,-1]})['heli'].on and not h({})['heli'].on)
q=h({'attack helicopter':[1,0,5]},{'PLA PGL-625':'4 of 4 used, NONE LEFT'},aa=0);check('the 2,200 m one used up, no cover: names those of 2,000 m',q['heli'].short==2 and 'PLA Catalogue PGZ-95 (reaches 2,000 m)' in q['aa_ask'] and 'PGL-625' not in q['aa_ask'])
check('all of them used up: not named, no old words either way a fault',not h({'attack helicopter':[1,0,5]},{'PLA PGL-625':'4 of 4 used, NONE LEFT','PLA Catalogue PGZ-95':'4 of 4 used, NONE LEFT','PLA QW-2 Team':'6 of 6 used, NONE LEFT'},aa=0)['heli'].short)
check('used up but with the groups: still cover',not h({'attack helicopter':[1,0,5]},{'PLA PGL-625':'4 of 4 used, NONE LEFT'},aa=2)['heli'].short)
us={8:'AA: short-range SAM = M6 Linebacker 130 max 4, SLAMRAAM 110 max 4 | AA infantry = Stinger team 50 max 6 (4 men)'};check('a deck with 1,000 at most takes that, not the 900 and not the standing one','M6 Linebacker (reaches 2,000 m)' in h({'attack helicopter':[1,0,5]},dk=us)['aa_ask'] and 'Stinger' not in h({'attack helicopter':[1,0,5]},dk=us)['aa_ask'])
check('no deck known: nothing, no fault',not h({'attack helicopter':[1,0,5]},dk=None)['heli'].short)
check('money lesson with helicopters allows that AA only','the only AA is one that reaches helicopters' in h({'attack helicopter':[1,0,5]})['support_ask'] and 'lean" AA' not in h({'attack helicopter':[1,0,5]})['support_ask'] and '"lean" AA 0.25' in h({})['support_ask'])
s=st(base(),[dict(G('8A','Alpha',[6,2]),aa=0),dict(G('8B','Charlie',[6,6],700),aa=0)],ours=9000);s['enemy_army']={'attack helicopter':[2,0,5]};s['bots'][0]['deck']=DK[8];R=b.Remind();R.lessons(s);c=copy.deepcopy(s);b.lanes(c);n=[x.split(':')[0] for x in b.reminders(c,b.skills(whole=True),{8:DK[8]}) if not x.startswith(b.BEHIND)];print('   due without the three:',n[:4],'| said:',[x.split(':')[0] for x in R.now])
check('what stood in the first two places and is KEPT is said too',all(any(y.startswith(x) for y in R.now) for x in n[:2] if x.startswith(b.KEPT)) and R.now[0].startswith(b.BEHIND[0]) and len(R.now)<=4)
TD='AA: short-range SAM = PLA PGL-625 170 max 4, PLA Catalogue PGZ-95 110 max 4 | AA infantry = PLA AA Troopers 防空班 55 max 6 (4 men)'
def asks(lim,aa,change=None,end=900,step=15,bots=(8,)):
    out=[];R=b.Remind()
    for t in range(600,end+1,step):
        s=st(base(b=300),[dict(G(f'{k}A','Alpha',[6,2]),aa=aa) for k in bots],t=t);s['enemy_army']={'attack helicopter':[1,0,0]};s['bots']=[dict(bot=k,support={'AA':9,'Recon':3},deck=TD,unit_limits=dict(lim)) for k in bots]
        if change:change(s,t)
        R.lessons(s);out+=[(t,x.split('. Bot ')[1].split(' ')[0],x) for x in R.now if x.startswith(AA)]
    return out
at=lambda l:[x[0] for x in l]
check('TARS 1: PGZ-95 (2,000 m) with the group: never asked',asks({'PLA Catalogue PGZ-95':'1 of 4 used, 3 left'},1)==[])
q=asks({'PLA PGL-625':'1 of 4 used, 3 left','PLA AA Troopers 防空班':'2 of 6 used, 4 left'},1);print('   asked at',at(q));check('TARS 2: PGL-625 with the group, two 1,800 m squads bought: once, then after 240 s on the same facts',len(q)==2 and q[1][0]-q[0][0]==240)
check('TARS 2b: only PGL-625 bought and with the group: never asked',asks({'PLA PGL-625':'1 of 4 used, 3 left'},1)==[])
q=asks({'PLA PGL-625':'4 of 4 used, NONE LEFT'},0);check('TARS 3: PGL-625 used up, no cover: names the PGZ-95',q and all('PGZ-95 (reaches 2,000 m)' in x[2] and 'PGL' not in x[2] for x in q))
def buys(s,t):
    if t>=690:s['bots'][0]['unit_limits']={'PLA AA Troopers 防空班':'1 of 6 used, 5 left'}
def group(s,t):
    if t>=690:s['groups'].append(dict(G('8B','Charlie',[6,6]),aa=0))
def dies(s,t):
    if t>=690:s['groups'][0]['aa']=0
n=at(asks({},0));check('nothing bought, same facts: every 240 s',len(n)==2 and n[1]-n[0]==240);check('he bought AA: asked again at once',at(asks({},0,buys,750))[1:]==[690]);check('one more group with tanks: asked again at once',at(asks({},0,group,750))[1:]==[690])
n=at(asks({'PLA AA Troopers 防空班':'2 of 6 used, 4 left'},1,dies,750));check('the AA with the group died: asked again at once',n[1:]==[690])
q=asks({},0,None,720,15,(8,9));check('two bots without AA: the second is asked while the first waits, each once',sorted(x[1] for x in q)==['8','9'] and q[1][0]-q[0][0]>=60)
import income;check('every number of income.py stays on the server',set(income.NAMES)<=set(b.SERVER))
old=b.reminders;b.reminders=lambda *a:['TAKE WHAT IS OPEN WHEN YOU ARE BEHIND: a','GROUND MONEY ATTACKS WHEN YOU ARE BEHIND: b','STAY IN YOUR LANE: c','TANKS NEED AA AND APS: d','KEEP WHAT YOU TOOK: e'];c=copy.deepcopy(s);R=b.Remind();R.lessons(c);b.reminders=old;check('two new ones, then the kept one that had a place; the third in line waits',[x[:5] for x in R.now]==['TAKE ','GROUN','TANKS'])
print('BAD',bad);sys.exit(bad>0)
