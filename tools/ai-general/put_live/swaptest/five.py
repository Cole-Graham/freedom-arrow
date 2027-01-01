"""five.py NEWDIR : the three places of TARS #892 of 18:32 and their neighbours: two runs at once, a run that is killed, a way back that is no longer the newest. Nobody here goes around the lock and no disk is full"""
import json,os,shutil,signal,subprocess,sys,time
from pathlib import Path
sys.argv[1:]=sys.argv[1:];src=(Path(__file__).resolve().parent/'four.py').read_text().split('# 1. the way back')[0].replace("'four-run'","'five-run'");src=src.replace("exit 0');return s","exit 0');(s/'starts').write_text('{}\\n');return s");assert '{}' in src;exec(src)
def wait(s,src,change,**k):
    """a call that waits for a match; change() happens meanwhile; then it is quiet"""
    os.utime(s/'general.jsonl',None);T=X/(s.name+'-tmp');T.mkdir();p=subprocess.Popen(cmd(src=src,**k),env=env(s,src=src,TMPDIR=str(T)),stdout=subprocess.PIPE,stderr=subprocess.STDOUT,text=True)
    for i in range(1500):
        if any('a match asked' in q.read_text() for q in T.glob('tmp.*/out')):break
        time.sleep(.01)
    os.utime(s/'general.jsonl',(1,1));change();o=p.communicate(timeout=120)[0];return p.returncode,o
line=lambda o,*w:[l[:170] for l in o.splitlines() if l.startswith(w or ('ALL LIVE','NOTHING','LOOK','TAKEN','changed since'))]
# 1. two runs at once
s=fixture('two_runs');shutil.copy2(V/'income.py',s/'income.py');q=X/'older';shutil.copytree(A,q,dirs_exist_ok=True,ignore=shutil.ignore_patterns('bridge-*','before*'));B=[]
def other():B.append(go(s,src=q,files=['income.py'],nums=None,x=OLD))
def cmdx(src,files,nums,x):return ['bash',str(Q/'../put_live.sh'),str(src),h(src/'bridge.py'),x,','.join(files),json.dumps(nums) if nums else '']
cmd=lambda src=V,files=L,nums=J,x=OLD:cmdx(src,files,nums,x)
r,o=wait(s,V,other,files=L[1:]);st=state(s);say('another run puts income.py in while this one waits: this one puts nothing in',B[0][0]==0 and r==1 and 'changed since the check' in o and 'ALL LIVE' not in o and st['bridge.py']==OLD and st['income.py']==h(A/'income.py') and st['aa-reach.json']=='none',r,line(o))
r,o=go(s,files=L[1:]);say('... the same call again makes a new check and goes',r==0,r,line(o))
for name,ch in(('a skill is added',lambda s:(s/'skills/new-one.md').write_text('x')),('a skill is removed',lambda s:(s/'skills/look-first.md').unlink()),('sead.py is changed',lambda s:(s/'sead.py').open('a').write('#\n'))):
    s=fixture(name.replace(' ','_'));r,o=wait(s,V,lambda:ch(s));say(name+' while it waits: nothing goes in',r==1 and state(s)['bridge.py']==OLD and h(s/'income.py')==h(A/'income.py') and 'changed since' in o,r,line(o,'changed since'))
s=fixture('a_number_changes');r,o=wait(s,V,lambda:(s/'tune.json').write_text(json.dumps(json.loads((s/'tune.json').read_text())|{'sam_turn':777})));d=json.loads((s/'tune.json').read_text());say('only a number in tune.json changes while it waits: it goes, the number stays',r==0 and d['sam_turn']==777 and d['tick_even']==2,r,line(o))
# 2. a run that is killed
starts=lambda s:[json.loads(l) for l in (s/'starts').read_text().splitlines()] if (s/'starts').exists() else []
for case in('killed after --with','killed before the restart'):
    for what,fs in(('all',L),('income.py only',['income.py'])):
        s=fixture((case+' '+what).replace(' ','_').replace('--',''));z=state(s)
        if what!='all':r0,_=go(s,files=L[1:]);z=state(s);assert r0==0
        time.sleep(.05);k=n(s);r,o=go(s,case,files=fs);time.sleep(.05);r2,o2=go(s,files=fs);new=all(h(s/f)==h(V/f) for f in F);last=starts(s)[-1] if starts(s) else {};ok=r in(137,3,1,130) and r2==0 and new and n(s)==k+1 and last.get('income.py')==h(V/'income.py')
        m=n(s)-k;b,t=back(s,o2);say(f'{case}, {what}: the same call again starts the process anew',ok,r,r2,'starts',m,line(o2,'ALL LIVE','an earlier'));say('... and its way back leads to where the killed run began',b==0 and {**state(s),'bridge.py':0}=={**z,'bridge.py':0} and (state(s)['bridge.py']==z['bridge.py'] or case=='killed after --with'),b,state(s)['bridge.py'],t.strip()[-100:])
for what,fs in(('all',L),('files only',L)):
    good=[];steps=0
    for k in range(1,12):
        s=fixture(f'inside_{what.replace(" ","_")}_{k}')
        if what!='all':shutil.copy2(V/'bridge.py',s/'bridge.py');time.sleep(.01);(s/'starts').write_text('{}\n')
        z=state(s);x=h(s/'bridge.py');r,o=go(s,'killed inside --with',files=fs,x=x,env={'KILL_AT':str(k)});half=state(s);m=n(s);r2,o2=go(s,files=fs,x=x);new=all(h(s/f)==h(V/f) for f in F) and json.loads((s/'tune.json').read_text())['tick_even']==2;b,t=back(s,o2);good.append(r==137 and r2==0 and new and n(s)==m+2 and b==0 and state(s)==z);steps+=half!=z
        if not good[-1]:say(f'killed at journal line {k}, {what}',False,r,r2,new,n(s)-m,b,state(s)==z,line(o2),t[-200:])
        if 'cut off' not in o2 and k>2 and half==z:break
    say(f'killed at each journal line, {what}: the same call goes, and its way back leads to the start',all(good) and steps>4,f'{sum(good)} of {len(good)}, {steps} of them with files half in')
# 3. a way back that is not the newest
def later(name,f,**k):
    s=fixture(name);z=state(s);r,o=go(s);q=X/(name+'-src');shutil.copytree(V,q);(q/f).open('a').write('\n# next version\n');r2,o2=go(s,src=q,files=[f],nums=None,x=H);a=state(s)|{f:h(s/f)};b,t=back(s,o);same=state(s)|{f:h(s/f)}==a;say(f'{f} is newer: the older way back is refused, nothing touched',(r,r2)==(0,0) and b==1 and same,b,same,t.strip()[-110:])
    b2,t2=back(s,o2);b1,t1=back(s,o);say('... newest first, then the older one: back at the start',(b2,b1)==(0,0) and state(s)==z,b2,b1)
later('newer_skill','skills/main-effort.md');later('newer_sead','sead.py')
s=fixture('newer_number');r,o=go(s);a=json.loads((s/'tune.json').read_text());(s/'tune.json').write_text(json.dumps(a|{'tick_even':6}));z=state(s);b,t=back(s,o);say('one of its numbers was changed since: refused, nothing touched',b==1 and state(s)==z,b,t.strip()[-90:])
print('FIVE',bad,'bad');sys.exit(bad>0)
