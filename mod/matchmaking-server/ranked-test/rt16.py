# The season end in GetRanked (Lateralus 29 Dec 2026): config.json "starts", "ends", "prizeUsd"; read again within a minute, bad dates keep the last good ones, no end date = null.
# RT_CONFIG = the config.json of the hub under test (a copy); it is rewritten. Takes about 4 minutes.
import sys,os,time,json;sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from rt_client import C
B=os.environ.get('RT_BASE','http://127.0.0.1:8653/hubs/test/hubs');P=os.environ['RT_CONFIG'];ok=True
def check(c,msg):
    global ok;ok&=bool(c);print(('PASS ' if c else 'FAIL ')+msg,flush=True)
def put(t):open(P,'w').write(t);time.sleep(63)
a=C(B,'76561199260000001','Season');g=lambda:a.call('GetRanked')
base=dict(season=1,name='Alpha');r=g();check(r['seasonTime'] is None and r['seasonName']=='Alpha','no end date: null, the rest is answered')
put(json.dumps(dict(base,starts='2026-11-23T00:00:00-08:00',ends='2027-02-19T12:00:00-08:00',prizeUsd=300)));t=g()['seasonTime']
check(t and t['ends']=='2027-02-19T20:00:00Z' and t['starts']=='2026-11-23T08:00:00Z' and t['prizeUsd']==300 and t['now'].endswith('Z'),f'dates taken without a restart: {t}')
put('{"season":1,"ends":"soon"}');check(g()['seasonTime']['ends']=='2027-02-19T20:00:00Z','an unreadable date keeps the last good one')
put(json.dumps(base));check(g()['seasonTime'] is None,'date removed: null again')
print('PASS' if ok else 'FAIL')
