# What the DeepSeek general's side was paid (hub GeneralPaid, mod PaidIncome.cs, Lateralus 31 Dec 2026): only the first reporter writes, a report never changes, every player reads the same.
import sys,os,time;sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from rt_client import C
B=os.environ.get('RT_BASE','http://127.0.0.1:8653/hubs/test/hubs');bad=[]
def ok(what,c):
    print(('ok   ' if c else 'FAIL ')+what);c or bad.append(what)
h,g,x=[C(B,f'7656119969000010{i}',n) for i,n in enumerate('hgx')];F=str(int(time.time()));r=lambda p,t=0,s=0.0,i=0.0,f=F:p.call('GeneralPaid',f,t,s,i)['reports']
ok('nothing reported yet',r(g)==[])
ok('a bad report does not open the match',r(x,30,9.0,1.5)==[] and r(x,30,1.5,0.1)==[] and r(x,-30,1.5,1.5)==[] and r(g)==[])
ok('the host reports',r(h,30,1.5,1.5)==[[30,1.5,1.5]])
ok('a guest reads the same',r(g)==[[30,1.5,1.5]])
ok('a guest cannot write',r(g,60,1.5,2.0)==[[30,1.5,1.5]])
r(h,60,1.5,1.623);r(h,60,1.5,1.9);ok('newest first, a report stays as it is',r(g)==[[60,1.5,1.623],[30,1.5,1.5]])
for t in range(90,301,30):r(h,t,1.5,1.7)
ok('the last six',[a[0] for a in r(g)]==[300,270,240,210,180,150])
ok('another match is apart',r(g,f=F+'1')==[] and r(g,f='')==[])
print('ALL OK' if not bad else f'{len(bad)} FAILED: {bad}')
