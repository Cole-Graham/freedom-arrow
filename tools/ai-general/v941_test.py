"""V941: what TARS #908 found in open_go (the mark that lived on, a name that came back too late, a holder that did not count) and who never leaves. Exit 1 when one fails"""
import os,sys;D=os.path.dirname(os.path.abspath(__file__));exec('\n'.join(open(D+'/v938_test.py').read().split('\n')[1:12]))
H2=dict(HOTEL,points=2,pos=[4,3]);B6=dict(BRAVO,points=6);first=[Gr('8A','Bravo',[3.2,3.9]),Gr('9A','Bravo',[3,4.3])];here=[Gr('8A','Hotel',[4,3.3]),first[1]];back=[Gr('8A','Bravo',[3.8,3.3]),Gr('9A','Delta',[4.5,4])]
his=lambda k,a=0:dict(H2,owner='enemy',known_enemy=k,looked_seconds_ago=a,enemy_inside=True)
def seq(f,rows):
    t0=2200 if f is r3 else 1100;a=None;o=[]
    for dt,q,gs in rows:x,T,a=f([q,B6,DELTA,HOME],gs,a,t=t0+dt,**({'left':500-dt} if f is r3 else {}));o.append((x,T))
    return o,a
left=lambda a:[k for k,v in a.items() if isinstance(k,tuple) and k[0]=='mark' and v[4] is None];there=lambda a:a.get(('mark','8A'),[None]*5)[4] is not None;L='leaves Bravo for it'
for f,nm in((r3,'round 3'),(mid,'the middle')):
    o,a=seq(f,[(0,H2,first)]);check(f'{nm}: 8A is sent from Bravo to Hotel',o[0][1]['8A']=='Hotel' and L in o[0][0] and left(a)==[('mark','8A')])
    for what,rows in(('it was there, then 350 known',[(90,dict(H2,looked_seconds_ago=0),here),(105,his(350),here)]),('it was there while 350 became known',[(90,his(350),here)]),('it is missing while the zone becomes ours',[(90,dict(H2,owner='ours'),[first[1]])]),('it is missing for one question',[(90,H2,[first[1]])]),('the zone becomes ours, it stands at Bravo',[(90,dict(H2,owner='ours'),first)])):
        o,a=seq(f,[(0,H2,first),*rows,(175,his(100,45),back)]);new,_=seq(f,[(175,his(100,45),back)]);check(f'#908 1, {nm}: {what}; then it is the only attack on Bravo, 6 points: it stays, as in a match without a past',L not in o[-1][0] and o[-1]==new[0] and o[-1][1]['8A']=='Bravo' and not left(a))
    o,a=seq(f,[(0,H2,first),(90,dict(H2,looked_seconds_ago=0),here)]);check(f'{nm}: when it is there the name is done, and it is not sent on',not left(a) and there(a) and o[-1][1]['8A']=='Hotel')
    o,a=seq(f,[(0,H2,first),(90,his(100),here),(105,his(100),[dict(here[0],in_wave=0),first[1]]),(120,his(100),here)]);check(f'{nm}: the wave gets smaller for a moment: still its zone, still not to be sent on',all(x[1]['8A']=='Hotel' for x in o[1:]) and there(a))
    low=[dict(here[0],in_wave=0),first[1]];o,a=seq(f,[(0,H2,first),(90,his(100),here),(105,his(0,-1),low),(120,his(0,-1),low)]);check(f'{nm}: the same, and nobody has looked at it any more: it keeps the name',all(x[1]['8A']=='Hotel' for x in o[1:]))
    o,a=seq(f,[(0,H2,first),(90,his(100),here),(105,his(350),low)]);check(f'{nm}: the wave gets small and 350 are known: the name ends, with both marks',not left(a) and not there(a))
    o,a=seq(f,[(0,H2,first),(90,his(100),here),(105,his(100),[dict(back[0],in_wave=0),back[1]])]);check(f'{nm}: its order is Bravo again, no wave yet: no mark pulls it back',not left(a) and not there(a))
    o,a=seq(f,[(0,H2,first),(90,his(100),here),(105,his(100),first)]);check(f'{nm}: he sends it back to Bravo: the mark is gone, and it is not sent off again',('mark','8A') not in a and o[-1][1]['8A']=='Bravo')
    # 3 who stands in it
    for order,inn in(('hold',1),('take',0)):
        for look in(-1,10):
            g=dict(Gr('9B','Hotel',[4,3.1],wave=0,order=order),can_move=0);o,a=seq(f,[(0,dict(H2,looked_seconds_ago=look),[*first,g])]);z=b.nobodys(dict(H2,looked_seconds_ago=look),[g])
            check(f'#908 3, {nm}: 9B with the order "{order} Hotel" stands 200 m from it, looked {look}: '+('it is not open, nobody leaves for it' if inn else 'it is the one that takes it, the zone counts as open'),z!=bool(inn) and (not inn or L not in o[0][0]))
    # 4 who leaves
    for look,wave,known,want in((10,900,300,None),(10,900,301,'8A'),(61,900,300,'8A'),(-1,900,0,'8A'),(10,300,0,None),(10,900,0,None),(60,900,300,None)):
        o,a=seq(f,[]) ;x,T,a=f([dict(H2,points=6),dict(BRAVO,known_enemy=known,looked_seconds_ago=look),HOME],[Gr('8A','Bravo',[3.2,3.9],wave=wave)],t=2200 if f is r3 else 1100);check(f'{nm}: alone at 2 points with {wave}, {known} known, looked at {look} s ago; Hotel with 6 is open: '+('it leaves' if want else 'it is winning, it stays'),('8A' if T.get('8A')=='Hotel' else None)==want)
    near,farr=Gr('8A','Bravo',[3.4,3.5],wave=900),Gr('9A','Delta',[4.9,4.3],wave=900)
    for kb,kd,want in((450,900,'9A'),(900,450,'8A'),(450,450,'8A')):
        x,T,a=f([dict(H2,points=6),dict(BRAVO,known_enemy=kb),dict(DELTA,known_enemy=kd),HOME],[near,farr],t=2200 if f is r3 else 1100);check(f'{nm}: 8A nearer with 900 against {kb}, 9A with 900 against {kd}: {want} goes',T[want]=='Hotel' and sorted(T.values())!=['Hotel','Hotel'])
    x,T,a=f([dict(H2,points=6),dict(BRAVO,known_enemy=450),dict(DELTA,known_enemy=900),HOME],[near,Gr('9B','Bravo',[3.3,3.6],wave=900),farr],t=2200 if f is r3 else 1100);check(f'{nm}: a hopeless attack is left before one of two that has a chance',T['9A']=='Hotel' and T['8A']==T['9B']=='Bravo')
# 2 too late is too late
way=[dict(first[0],in_wave=0,order='take Hotel',going_for='Hotel'),first[1]]
o,a=seq(r3,[(0,H2,first),(410,H2,way)]);check('#908 2: 90 s left, 150 s to go: the name does not come back from the last list or from its order',o[-1][1].get('8A')!='Hotel' and '8A takes' not in o[-1][0].split('Hotel')[1].split(';')[0])
o,a=seq(r3,[(0,H2,first),(410,H2,way),(425,H2,way),(440,H2,way)]);check('   nor later',all(x[1].get('8A')!='Hotel' for x in o[1:]))
close=[dict(way[0],pos=[4,3.2]),first[1]];o,a=seq(r3,[(0,H2,first),(410,H2,way),(425,H2,close)]);check('   it has come up to 400 m after all, on the same order: the name that ended stays away (V945)',o[-1][1].get('8A')!='Hotel');o,a=seq(r3,[(0,H2,first),(410,H2,way),(425,H2,first),(440,H2,close)]);check('   he had it back at Bravo and orders it there anew: his word, it has the name',o[-1][1].get('8A')=='Hotel')
late={};T={};r=b.weak_zones(S([dict(H2,owner='ours'),HOME],first),{},late:={('mark','8A'):['Bravo','Hotel',2100,False,None]},{},True,T,True);check('everything is ours: no list, and the mark is gone all the same',r=='' and not left(late))
print('BAD',bad);sys.exit(bad>0)
