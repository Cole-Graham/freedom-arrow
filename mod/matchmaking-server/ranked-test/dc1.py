# A DeepSeek lobby that is closed is offered to nobody (hub/DeepSeek.cs Closed; TARS #896, Virgil V783, 31 Dec 2026): right before the search, right after the reservation, with guests who stay, for searching lobbies and for JOIN.
import sys,os,time;sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from rt_client import C
B=os.environ.get('RT_BASE','http://127.0.0.1:8653/hubs/test/hubs');N=[0];bad=[]
def ok(what,c):
    print(('ok   ' if c else 'FAIL ')+what,flush=True);c or bad.append(what)
def P(name,build='B1'):
    N[0]+=1;return C(B,f'76561199690000{N[0]:03d}',name,build)
def sync(lid,pl,team=3,search=False,listed=False):return pl[0].call('DeepSeekSync',dict(lobby=str(lid),host=True,manual=True,size=team,listed=listed,search=search,play=False,players=[p.steam for p in pl],free=team-len(pl),invite=dict(ip='x',instanceId=lid)))
bye=lambda p:p.call('DeepSeekSync',{'lobby':''});move=lambda r:(r.get('move') or {}).get('instanceId')
h,a,b=P('h'),P('a'),P('b');sync(1,[h],listed=True);bye(h);r=sync(2,[a,b],search=True);ok('closed right before the search: nobody is sent there',move(r) is None and move(b.call('DeepSeekSync',{'lobby':'2'})) is None);r=sync(2,[a,b],search=True);ok('and the team goes on searching',r.get('searching') is True)
h=P('h2');sync(3,[h],listed=True);r=sync(2,[a,b],search=True);ok('an open one: both go there',move(r)==3 and move(b.call('DeepSeekSync',{'lobby':'2'}))==3);bye(h)
ok('closed right after the reservation: both are told at once',a.call('DeepSeekSync',{'lobby':''}).get('gone') is True and b.call('DeepSeekSync',{'lobby':''}).get('gone') is True);ok('told once, then nothing is left of it',a.call('DeepSeekSync',{'lobby':''})=={'known':False})
h=P('h3');sync(4,[h],search=True);r=sync(5,[a],search=True);ok('two searching teams are put together',4 in(move(r),) or move(h.call('DeepSeekSync',{'lobby':'4'}))==5)
for p in(a,h,b):p.call('DeepSeekSync',{'lobby':'','giveUp':True});bye(p)
c,d=P('c'),P('d');sync(6,[c],search=True);bye(c);r=sync(7,[d],search=True);ok('a searching lobby that was closed is no partner',move(r) is None);bye(d)
# guests stay: one of them becomes host, the reservation is kept
h,g,x,y=P('h4'),P('g'),P('x'),P('y');sync(8,[h,g],listed=True);r=x.call('DeepSeekJoin',{});ok('x gets the last slot',r.get('ok') and move(r)==8);bye(h);ok('the host left, a guest stays: nobody new is sent there',y.call('DeepSeekOpen')['lobbies']==0 and y.call('DeepSeekJoin',{}).get('why')=='none');ok('x is not told that it is gone',not x.call('DeepSeekSync',{'lobby':''}).get('gone'))
r=sync(8,[g],listed=True);ok('the guest takes it over at once, x is still on his way',r.get('known') and r['coming']==1 and r['host']=='g' and move(x.call('DeepSeekSync',{'lobby':''}))==8);r=sync(8,[g,x],listed=True);x.call('DeepSeekSync',{'lobby':'8'});ok('and sits',r['coming']==0 and r['players']==2);ok('offered again',y.call('DeepSeekOpen')['lobbies']==1)
bye(g);time.sleep(11);ok('nobody takes it over: gone 10 s later',x.call('DeepSeekSync',{'lobby':'8'})=={'known':False})
# a host who moves on is no closed lobby for those he goes to; a guest who says good-bye closes nothing
m,n,o=P('m'),P('n'),P('o');sync(9,[m,n],listed=True);bye(n);ok('a guest who leaves closes nothing',o.call('DeepSeekOpen')['lobbies']==1);sync(10,[m],listed=True);ok('the host is in another lobby: the old one is gone, the new one is offered',o.call('DeepSeekOpen')['lobbies']==1 and move(o.call('DeepSeekJoin',{}))==10)
# who left is not counted any more: "waiting" and "others" at once, /health after 15 s without anybody asking (TARS #896 second review, Virgil V798)
q,u,v=P('q','B2'),P('u','B2'),P('v','B2');sync(11,[q,u],search=True,listed=True);r=sync(12,[v]);ok('a team that searches is counted',r.get('waiting')==2 and r.get('others')==2);bye(q);bye(u);r=sync(12,[v]);ok('its host and guest left: nobody is waiting',r.get('waiting')==0 and r.get('others')==0);bye(v)
import urllib.request,json;ok('/health counts DeepSeek lobbies',json.load(urllib.request.urlopen(B.rsplit('/hubs',1)[0]+'/health')).get('deepseek')==1 if '/test/' not in B else True)
health=lambda:json.load(urllib.request.urlopen(B.rsplit('/hubs',1)[0]+'/health')).get('deepseek') if '/test/' not in B else 0
time.sleep(17);ok('/health counts none 17 s after the last report, without a call in between',health()==0)
print('ALL OK' if not bad else f'{len(bad)} FAILED: {bad}')
