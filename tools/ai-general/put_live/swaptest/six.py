"""six.py NEWDIR : after every kind of end nothing of the run is left in the temp folder, and nothing else there is touched"""
import os,signal,subprocess,sys,time
from pathlib import Path
src=(Path(__file__).resolve().parent/'four.py').read_text().split('# 1. the way back')[0].replace("'four-run'","'five-run'");exec(src)
def case(name,rc,sim='x',act=None,test=None,**k):
    s=fixture('six_'+name.replace(' ','_'));T=X/(s.name+'-tmp');T.mkdir();(T/'not mine').mkdir();(T/'not mine/keep').write_text('x');other=X/(s.name+'-R');other.mkdir();(other/'keep').write_text('x')
    if test:(s/'t.sh').write_text(test)
    if act:os.utime(s/'general.jsonl',None)
    p=subprocess.Popen(cmd(**k),env=env(s,sim,TMPDIR=str(T),R=str(other)),stdout=subprocess.PIPE,stderr=subprocess.STDOUT,text=True)
    if act:
        for i in range(1500):
            if any('a match asked' in q.read_text() for q in T.glob('tmp.*/out')):break
            time.sleep(.01)
        act(p)
    o=p.communicate(timeout=120)[0];left=sorted(q.name for q in T.iterdir());say(name,p.returncode==rc and left==['not mine'] and (T/'not mine/keep').exists() and (other/'keep').exists(),p.returncode,left)
case('live',0);case('the test fails',1,test='exit 1');case('does not come up',2,'does not come up');case('a wrong hash',1,x='000000000000');case('cancelled while it waits',130,act=lambda p:p.send_signal(signal.SIGTERM));case('hang-up while it waits',130,act=lambda p:p.send_signal(signal.SIGHUP));case('changed before the last look',3,'changed between start and look')
for name,rc,test,word in(('cancelled after the work',0,None,'ALL LIVE'),('cancelled after a refusal',130,'exit 1','NOTHING LIVE')):
    s=fixture('six_'+name.replace(' ','_'));z=state(s)
    if test:(s/'t.sh').write_text(test)
    r,o=go(s,name);st=state(s);say(name+': the answer is what lies there',r==rc and word in o and (st==z if rc else st['bridge.py']==H),r,[l for l in o.splitlines() if l.startswith(('ALL LIVE','NOTHING','LOOK'))])
print('SIX',bad,'bad');sys.exit(bad>0)
