# The end of a season (Lateralus 29 Dec 2026): no new ranked searches from "ends" on, running searches are stopped, a match found before it stays; a later end opens the search again.
# RT_CONFIG = the config.json of the hub under test (a copy); it is rewritten. Takes about 4 minutes. Needs a hub that started without an end date.
import sys,os,time,json,datetime as D;sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from rt_client import C
B=os.environ.get('RT_BASE','http://127.0.0.1:8653/hubs/test/hubs');P=os.environ['RT_CONFIG'];ok=True
def check(c,msg):
    global ok;ok&=bool(c);print(('PASS ' if c else 'FAIL ')+msg,flush=True)
def put(sec):
    e=D.datetime.now(D.timezone.utc)+D.timedelta(seconds=sec);open(P,'w').write(json.dumps(dict(season=1,name='Alpha',ends=e.isoformat())));return time.time()+sec
p=[C(B,f'7656119926100000{i}',f'End{i}') for i in range(4)]
end=put(90);time.sleep(62);check(p[0].call('GetRanked')['seasonTime'],'the hub knows the end')
for x in p[:2]:check('error' not in (x.call('FindMatch','r1v1') or {}),x.name+' searches before the end')
time.sleep(3);check(p[0].got('MatchFound') and p[1].got('MatchFound'),'their match is found')
check('error' not in (p[2].call('FindMatch','r1v1') or {}),'a third player searches');check(p[2].call('GetRanked')['inQueue'],'and is in the queue')
time.sleep(max(0,end-time.time())+3);r=p[2].call('GetRanked');check(not r['inQueue'],'at the end the search is stopped')
for m in('r1v1','rteam'):check('has ended' in str(p[3].call('FindMatch',m)),m+': a new search is refused with the reason')
check(p[0].call('GetRanked')['match'],'the match found before the end is still there')
put(86400);time.sleep(62);check('error' not in (p[3].call('FindMatch','r1v1') or {}),'a later end: the search is open again')
print('PASS' if ok else 'FAIL')
