"""price_off: the price behind a name goes, nothing else (Virgil V934). With a file name: every recorded line of that log"""
import sys,os,copy,json,re,collections;sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)));import bridge as b
bad=0
def check(n,ok):
    global bad;print('ok ' if ok else 'BAD',n);bad+=not ok
D={8:'AA: AA infantry = PLA QW-2 Team 55 max 6 (3 men), PLA FN-6 Team 50 max 4 | long-range SAM = PLA HQ-22 200 max 3; Armor: heavy tank = Leopard 2 190 max 8, Leopard 2A7 300 max 2, ZTZ 99 245 max 4; rides for squads (price/seats): Stryker ICV 40/9 cannon fast',9:'AA: AA infantry = Stinger team 50 max 6'}
def one(u,bot=8,**k):a=dict(buy=[dict(bot=bot,unit=u,ride='Stryker ICV 40',count=2,**k)]);o=copy.deepcopy(a);w=b.price_off(a,D);return a['buy'][0]['unit'],w,{**a['buy'][0],'unit':u}==o['buy'][0]
for u,want in(('PLA QW-2 Team 55','PLA QW-2 Team'),('PLA FN-6 Team 50','PLA FN-6 Team'),('PLA HQ-22 200','PLA HQ-22'),('Leopard 2 190','Leopard 2'),('ZTZ 99 245','ZTZ 99')):check(f'{u} -> {want}, the rest of the line untouched',one(u)==(want,[u],True))
for u in('PLA QW-2 Team','Leopard 2','ZTZ 99','PLA HQ-22','PLA QW-2 Team 50','pla qw-2 team 55','Stryker ICV 40','55','','Leopard 2A7 30','Stinger team 50'):check(f'{u!r} stays',one(u)==(u,[],True))
# A PLANE "ALONE" WITH ITS PRICE (TARS #914): through the real request handler, no model, the whole answer is the one of the line without the price. The opening brings the decks and the SEAD planes, 20 s apart up to 609 s
import threading,time,tempfile
from http.server import ThreadingHTTPServer
from http.client import HTTPConnection
def handler(rows,tune):
    """[(match, state, answer of the model)] -> the answers that go to the game, the records"""
    up=[];tmp=tempfile.mkdtemp();argv=sys.argv;keep=b.tune,b.make,b.ThreadingHTTPServer,b.time;now=[None];out=[]
    class Clock:      # 20 s between two questions, else the server says "too soon"
        def time(self):return 1.8e9+20*len(out)
        def __getattr__(self,k):return getattr(time,k)
    class Fake(b.Remind):
        def ask(self,text):self.lessons(json.loads(text));return json.dumps(now[0]),{}
        def close(self):pass
    def server(a,h):s=ThreadingHTTPServer(a,h);up.append(s);return s
    b.time=Clock();b.make=lambda *a:Fake();b.tune=lambda *a:dict(tune);b.ThreadingHTTPServer=server;b.sead.Groups.hold.__defaults__=(lambda:1.,lambda s:None);sys.argv=['bridge.py','--port','0','--public','--log',tmp+'/general.jsonl'];threading.Thread(target=b.main,daemon=True).start()
    for _ in range(500):
        if up:break
        time.sleep(.02)
    for m,st,ans in rows:
        now[0]=ans;h=HTTPConnection(*up[0].server_address,timeout=20);h.request('POST','/general/game-'+m*32,json.dumps(st).encode());w=h.getresponse();out.append((w.status,json.loads(w.read())));h.close()
    time.sleep(.3);rec=[json.loads(l) for l in open(tmp+'/general.jsonl')];up[0].shutdown();sys.argv=argv;b.tune,b.make,b.ThreadingHTTPServer,b.time=keep;return out,rec
PLANES={'MiG-35':285,'F-35A':305}
def state(t,build,first=False):
    dk='Air: strike plane = MiG-35 285 max 3 (SEAD plane, 285: ask for it by name), F-35A 305 max 2 (SEAD plane, 305: ask for it by name), Su-34 250 max 2; Armor: heavy tank = T-90M 300 max 4'
    return dict(v=2,build=build,free=True,t=t,phase='battle',events=[],plan='',our_spawn=[0,0],enemy_spawn=[6,6],zones=[dict(zone='Bravo',points=2,owner='enemy',place='middle',pos=[3,3],known_enemy=0)],groups=[dict(group='8A',units={'Armor':3},points=900,can_move=900,in_wave=0,pos=[2,2],enemy_near=0,friends_near=0,going_for='Bravo',state='moves',order='take Bravo')],
        bots=[dict(bot=8,money=900,plane_fund=620,refund_coming=0,air={'SEAD':0,'strike':0,'fighter':0,'going_home':0},**({'deck':dk,'sead_planes':[dict(name=n,price=p_,missiles=4) for n,p_ in PLANES.items()]} if first else {}))],fires=[],decide=[],enemies_elsewhere=[])
for build in(615,626):
    for n,p_ in PLANES.items():
        R=[]
        for m,u in(('a',f'{n} {p_}'),('b',n)):R+=[(m,state(t,build,t==3),dict(plan='x',jobs=[],buy=[])) for t in(3,300,589)]+[(m,state(609,build),dict(plan='x',jobs=[],buy=[dict(bot=8,unit=u,count=1,alone=True)]))]
        o,rec=handler(R,{'sead_two_at':600,'sead_three_at':1500});x,y=o[3],o[7];l=[(q['unit'],q['count'],bool(q.get('flight'))) for q in x[1].get('buy') or [] if q['unit']==n];check(f'build {build}: "{n} {p_}" alone: one plane, and the whole answer is the one without the price {l}',x==y and x[0]==200 and l==[(n,1,False)] and rec[3].get('price_off')==[f'{n} {p_}'] and 'price_off' not in rec[7])
check('the same name in another deck: by the deck of its own bot',one('Stinger team 50',9)[0]=='Stinger team')
for a in({},dict(buy=None),dict(buy={'Armor':1}),dict(buy=[None,3,{},dict(bot=7,unit='X 5'),dict(bot=8,unit=None)])):c=copy.deepcopy(a);check(f'odd answer {str(a)[:40]}: nothing happens',b.price_off(a,D)==[] and a==c)
check('no decks known: nothing happens',b.price_off(dict(buy=[dict(bot=8,unit='PLA QW-2 Team 55')]),None)==[])
if len(sys.argv)>1:
    T={};n=0;C=collections.Counter()
    for l in open(sys.argv[1],'rb'):
        if b'"buy"' not in l:continue
        try:x=json.loads(l)
        except ValueError:continue
        s=x.get('state') or {}
        if s.get('v')!=2 or '00000000' in x['match']:continue
        d=T.setdefault(x['match'],{});d.update({q['bot']:q['deck'] for q in s.get('bots') or [] if isinstance(q.get('deck'),str)});a=x.get('answer')
        if isinstance(a,dict) and isinstance(a.get('buy'),list):n+=len(a['buy']);C.update(b.price_off(a,d))
    print(n,'recorded lines,',sum(C.values()),'mended:',dict(C))
print('BAD',bad);sys.exit(bad>0)
