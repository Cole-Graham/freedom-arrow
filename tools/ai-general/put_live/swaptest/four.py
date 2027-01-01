"""four.py NEWDIR : the four places of TARS #892 and what hangs on them: the way back after every kind of run, the last look inside the lock, a folder that changes while somebody waits, a check that has exactly the files that will be live"""
import hashlib,json,os,re,shutil,subprocess,sys,time
from pathlib import Path
Q=Path(__file__).resolve().parent;V=Path(sys.argv[1]).resolve();A=Path(os.environ['BEFORE_COPY']);h=lambda p:hashlib.sha256(Path(p).read_bytes()).hexdigest()[:12] if Path(p).is_file() else 'none'
L=['income.py','aa-reach.json']+['skills/'+x+'.md' for x in('take-what-is-open','attack-when-behind','main-effort','tanks-with-aa-and-aps')];F=['bridge.py']+L;J={"tick_even":2,"aa_behind_vehicle":125,"aa_behind_foot":60};bad=0;X=Q/'four-run';shutil.rmtree(X,ignore_errors=True);X.mkdir();H=h(V/'bridge.py');OLD=h(A/'bridge.py')
def say(n,ok,*t):
    global bad;bad+=not ok;print('ok ' if ok else 'BAD',n,'|',*t,flush=True)
def fixture(n):
    s=X/n;s.mkdir();(s/'bridge-backups').mkdir()
    for f in('bridge.py','income.py','sead.py','limits.py','unit-limits.json','tune.json'):shutil.copy2(A/f,s/f)
    shutil.copytree(A/'skills',s/'skills');(s/'general.jsonl').touch();os.utime(s/'general.jsonl',(1,1));(s/'t.sh').write_text('ls $1/tools/ai-general/aa-reach.json > $BRIDGE_DIR/table-in-check 2>&1; exit 0');return s
def state(s):return {f:h(s/f) for f in F}|{'tune':(s/'tune.json').read_bytes()}
def env(s,case='x',src=V,**k):return dict(os.environ,BRIDGE_DIR=str(s),BRIDGE_PUT=str(Q/'sim.py'),BRIDGE_TEST=str(s/'t.sh'),BRIDGE_UNIT='test-only.service',CASE=case,LOOK=','.join(F),H=H,D=str(src))|k
def cmd(src=V,files=L,nums=J,x=OLD):return ['bash',str(Q/'../put_live.sh'),str(src),H,x,','.join(files),json.dumps(nums) if nums else '']
def go(s,case='x',**k):
    e=k.pop('env',{});r=subprocess.run(cmd(**k),env=env(s,case)|e,capture_output=True,text=True,timeout=300);return r.returncode,r.stdout+r.stderr
def back(s,o,case='way back'):
    l=[x for x in o.splitlines() if x.startswith('BACK: python3')]
    if not l:return None,'no command'
    r=subprocess.run(l[0][6:],shell=True,env=env(s,case),capture_output=True,text=True);return r.returncode,r.stdout+r.stderr
n=lambda s:len((s/'starts').read_text().splitlines()) if (s/'starts').exists() else 0
# 1. the way back
s=fixture('fresh');z=state(s);r,o=go(s);(X/'fresh.out').write_text(o);a=state(s);b,t=back(s,o);say('way back after a fresh run',r==0 and b==0 and state(s)==z and a!=z,r,b,t.strip()[-60:])
s=fixture('retry');z=state(s);r1,o1=go(s);a=state(s);k=n(s);r2,o2=go(s);same=state(s)==a;bl=lambda o:next((x for x in o.splitlines() if x.startswith('BACK: python3')),None);say('the same call again: nothing written, no restart, and it names the way back of the first run',(r1,r2)==(0,0) and n(s)==k and same and bl(o1)==bl(o2)!=None and 'already' in o2,[l for l in o2.splitlines() if l.startswith('ALL LIVE')])
b,t=back(s,o2);say('... which leads to the start',b==0 and state(s)==z,b)
b,t=back(s,o1);say('... and a second time is refused, nothing touched',b==1 and state(s)==z,b,t.strip()[-90:])
s=fixture('retry_number');z=state(s);r1,o1=go(s);a=state(s);r2,o2=go(s,nums=J|{"tick_even":4});m=json.loads((s/'tune.json').read_text())['tick_even'];b,t=back(s,o2);one=state(s)==a;b1,t1=back(s,o1);say('again with another number: its way back leads to the first run, that one to the start',(r1,r2,m,b,b1)==(0,0,4,0,0) and one and state(s)==z,r1,r2,m,b,one,b1,state(s)==z,t.strip()[-400:])
s=fixture('retry_file');r1,o1=go(s);(s/'skills/main-effort.md').write_bytes((A/'skills/main-effort.md').read_bytes());a=state(s);r2,o2=go(s);full=h(s/'skills/main-effort.md')==h(V/'skills/main-effort.md');b,t=back(s,o2);say('again after somebody put one file back: only that one goes in and comes back',(r1,r2,b)==(0,0,0) and full and state(s)==a,r1,r2,b)
s=fixture('files_only');shutil.copy2(V/'bridge.py',s/'bridge.py');z=state(s);r,o=go(s,x=H);a=state(s);b,t=back(s,o);say('only files, the bridge is the same one: way back',r==0 and b==0 and state(s)==z and a!=z,r,b,t.strip()[-60:])
s=fixture('bridge_only');z=state(s);r,o=go(s,files=[],nums=None);a=state(s);b,t=back(s,o);say('only the bridge: way back',r==0 and b==0 and state(s)==z and a['bridge.py']==H and a['income.py']==z['income.py'],r,b)
s=fixture('back_fails');z=state(s);r,o=go(s);a=state(s);b,t=back(s,o,'the old one does not come up');say('the way back, but the old one does not come up: the new one is back with its files',r==0 and b==2 and state(s)==a,r,b,t.strip()[-80:])
# 2. the last look
s=fixture('look_in_lock');bn=s/'bin';bn.mkdir();(bn/'python3').write_text(f'''#!/usr/bin/env bash
{shutil.which("python3")} "$@"; r=$?
if [[ "$*" == *"files.py look" ]]; then ( flock -n 9 || {{ echo refused >> "$BRIDGE_DIR/writer"; exit 0; }}; echo got >> "$BRIDGE_DIR/writer"; cp "{A}/income.py" "$BRIDGE_DIR/income.py" ) 9>>"$BRIDGE_DIR/.bridge.lock"; fi
exit $r
''');(bn/'python3').chmod(0o755);r,o=go(s,env={'PATH':f'{bn}:{os.environ["PATH"]}'});w=(s/'writer').read_text().split();say('a second writer who wants the lock after the last look',r==0 and w==['refused'] and h(s/'income.py')==h(V/'income.py'),r,w)
s=fixture('changed_before_look');r,o=go(s,'changed between start and look');say('a file changed between the start and the last look: never ALL LIVE',r==3 and 'ALL LIVE' not in o,r,[l for l in o.splitlines() if 'LOOK NOW' in l][:1])
# 3. the folder changes while it waits
def waiting(name,change,want,**k):
    s=fixture(name);z=state(s);src=X/(name+'-src');shutil.copytree(V,src);os.utime(s/'general.jsonl',None);T=X/(name+'-tmp');T.mkdir();p=subprocess.Popen(cmd(src=src),env=env(s,src=src,TMPDIR=str(T)),stdout=subprocess.PIPE,stderr=subprocess.STDOUT,text=True)
    for i in range(1500):
        if any('a match asked' in q.read_text() for q in T.glob('tmp.*/out')):break
        time.sleep(.01)
    change(s,src);os.utime(s/'general.jsonl',(1,1));o=p.communicate(timeout=60)[0];st=state(s);say(name.replace('_',' '),want(p.returncode,o,s,st,z),p.returncode,[l for l in o.splitlines() if l.startswith(('ALL LIVE','NOTHING','LOOK'))],'bridge',st['bridge.py'])
def edit(s,src):
    for f in F:(src/f).open('a').write('\n# later\n')
waiting('the_folder_is_edited_while_it_waits',edit,lambda r,o,s,st,z:r==0 and all(st[f]==h(V/f) for f in F))
waiting('the_frozen_copy_itself_is_edited',lambda s,src:next((s/'bridge-backups').glob('put-*/bridge.new')).open('a').write('#x\n'),lambda r,o,s,st,z:r==1 and st==z and 'ALL LIVE' not in o)
# 4. the check has what will be live
s=fixture('table_left_out');r,o=go(s,files=[f for f in L if f!='aa-reach.json']);say('aa-reach.json left out: the check has none either',r==0 and h(s/'aa-reach.json')=='none' and 'No such file' in (s/'table-in-check').read_text() and 'runs without aa-reach.json' in o,(s/'table-in-check').read_text().strip()[-60:])
s=fixture('table_in');r,o=go(s);say('aa-reach.json in the line: the check has it',r==0 and 'No such file' not in (s/'table-in-check').read_text())
s=fixture('sead_live');(s/'sead.py').write_text((A/'sead.py').read_text()+'# live edit\n');(s/'t.sh').write_text('tail -n 1 $1/tools/ai-general/sead.py > $BRIDGE_DIR/seen');r,o=go(s);say('a live file that is not in the line: the check has the live one, not the folder\'s',r==0 and 'live edit' in (s/'seen').read_text())
for name,fs in(('with all files',L),('without the table',[f for f in L if f!='aa-reach.json'])):
    s=fixture('real_'+name.replace(' ','_'));r,o=go(s,files=fs,env={'BRIDGE_TEST':'/home/sam/linuxai/scratch/ba-types/candidate_test.sh'});say('the real candidate check '+name,r==0 or name!='with all files',r,[l for l in o.splitlines() if 'fail' in l.lower() or l.startswith(('ALL LIVE','NOTHING'))][:3])
print('FOUR',bad,'bad');sys.exit(bad>0)
