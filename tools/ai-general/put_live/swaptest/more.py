"""more.py NEWDIR : the faults of TARS #890 (31 Dec 17:47) and every place where the disk can be full or somebody else can write. files.py runs in this process with hooks; the script itself with a cp that fails.
A case is right when what lies there is ALL old (or the other's own file) and the exit code says so, or ALL new with exit 0"""
import builtins,contextlib,hashlib,io,json,os,runpy,shutil,subprocess,sys,tempfile
from pathlib import Path
Q=Path(__file__).resolve().parent;V=Path(sys.argv[1]).resolve();A=Path(os.environ['BEFORE_COPY']);h=lambda p:hashlib.sha256(Path(p).read_bytes()).hexdigest()[:12] if Path(p).is_file() else 'none'
L=['income.py','aa-reach.json']+['skills/'+x+'.md' for x in('take-what-is-open','attack-when-behind','main-effort','tanks-with-aa-and-aps')];F=['bridge.py']+L;J='{"tick_even": 2, "aa_behind_vehicle": 125, "aa_behind_foot": 60}';bad=0;X=Q/'more-run';shutil.rmtree(X,ignore_errors=True);X.mkdir()
def fixture(name):
    s=X/name;s.mkdir();(s/'bridge-backups').mkdir()
    for f in('bridge.py','income.py','sead.py','limits.py','unit-limits.json','tune.json'):shutil.copy2(A/f,s/f)
    shutil.copytree(A/'skills',s/'skills');(s/'general.jsonl').touch();os.utime(s/'general.jsonl',(1,1));return s
def plan(s):
    p=s/'bridge-backups/put-x';(p/'new/skills').mkdir(parents=True);(p/'files').write_text(''.join(f'{f} {h(s/f)} {h(V/f)}\n' for f in L));(p/'numbers').write_text(J)
    for f in L:shutil.copy2(V/f,p/'new'/f)
    t=Path(sys.argv[2] if len(sys.argv)>2 else Q/'../put_live.sh').read_text();(p/'files.py').write_text(t.split("files.py <<'E'",1)[1].split('\n',1)[1].split('\nE\n',1)[0]+'\n');shutil.copy2(V/'bridge.py',p/'bridge.new');subprocess.run([sys.executable,'-B',str(p/'files.py'),'seen'],check=True);return p
def run(p,what):
    o=io.StringIO();av=sys.argv;sys.argv=[str(p/'files.py'),what]
    try:
        with contextlib.redirect_stdout(o):runpy.run_path(str(p/'files.py'),run_name='__main__')
        return 0,o.getvalue()
    except SystemExit as x:return x.code or 0,o.getvalue()
    finally:sys.argv=av
def say(name,ok,*t):
    global bad;bad+=not ok;print('ok ' if ok else 'BAD',name,'|',*t,flush=True)
state=lambda s:{f:h(s/f) for f in L+['tune.json']}
# 1. the disk is full at the n-th write of files.py go (every open for writing, every copy), then undo on a disk with room again
def full(n,torn):
    s=fixture(f'full_{n}_{torn}');p=plan(s);old=state(s);c=[0];ro,rc,r2=builtins.open,shutil.copyfile,shutil.copy2
    def tick():
        c[0]+=1
        if c[0]==n:raise OSError(28,'simulated: no space')
    def op(path,mode='r',*a,**k):
        if any(m in mode for m in 'wax') and str(path).startswith(str(s)):
            c[0]+=1
            if c[0]==n:
                if torn and str(path).endswith('/wrote'):
                    with ro(path,mode) as o:o.write('["file", "inco')
                raise OSError(28,'simulated: no space')
        return ro(path,mode,*a,**k)
    def cf(a,b,**k):tick();return rc(a,b,**k)
    builtins.open,shutil.copyfile=op,cf
    try:g,go=run(p,'go')
    finally:builtins.open,shutil.copyfile=ro,rc
    if c[0]<n:return None,c[0]
    u,uo=run(p,'undo');now=state(s);left=[str(x.relative_to(s)) for x in s.rglob('*.tmp')]
    return (g==1 and u==0 and now==old),f'write {n}: go {g}, undo {u}, all old {now==old}, {go.strip()[-90:]} {uo.strip()[-120:] if u else ""} {"left over "+str(left) if left else ""}'
for torn in(0,1):
    res=[]
    for n in range(1,99):
        ok,t=full(n,torn)
        if ok is None:break
        res.append(ok)
        if not ok:say(f'disk full, torn line {torn}',False,t)
    say(f'disk full at each of {len(res)} writes, line of "wrote" {"cut off" if torn else "not written"}',all(res) and len(res)>10,f'{sum(res)} of {len(res)}: everything old again, go 1, undo 0')
# 2. somebody else writes file f right after the first look, and right before each exchange
for f in L+['tune.json']:
    for when in('after the first look','in the moment of the step'):
        s=fixture(f'other_{f.replace("/","_")}_{when[:5]}');p=plan(s);old=state(s);ro=builtins.open;rc=shutil.copymode;rx=shutil.copyfile;done=[0];his='{"sam_turn": 777}\n' if f=='tune.json' else 'second writer\n'
        def put():
            if not done[0]:done[0]=1;q=s/(f+'.his');q.write_text(his);os.replace(q,s/f)
        def op(path,mode='r',*a,**k):
            if when[0]=='a' and str(path)==str(p/'wrote') and 'a' in mode:put()
            r=ro(path,mode,*a,**k)
            return r
        real=os.fsync
        def fs(fd):      # the last thing before the exchange of the step that was just noted
            real(fd)
            l=[x for x in ro(p/'wrote').read().split('\n') if x]
            if when[0]=='i' and len(l)>1 and ((q:=json.loads(l[-1]))[1]==f or q[0]=='tune' and f=='tune.json'):put()
        builtins.open=op;os.fsync=fs
        try:g,go=run(p,'go')
        finally:builtins.open=ro;os.fsync=real
        u,uo=run(p,'undo');now=state(s);want={**old,f:hashlib.sha256(his.encode()).hexdigest()[:12]}
        say(f'another writer, {f}, {when}',done[0]==1 and g==1 and now==want,f'go {g}, undo {u} ({"clean" if u==0 else "asks for a look"}), his file lies there, the rest is old: {now==want}',*([go,uo] if now!=want else []))
# 3. the script: a cp that does not copy one staged file / one file of the check
def script(name,victim,rc,end,line=None,test=None):
    s=fixture(name);b=X/(name+'-bin');b.mkdir();old={**state(s),'bridge.py':h(s/'bridge.py')};(s/'t.sh').write_text(test or 'exit 0')
    (b/'cp').write_text(f'#!/usr/bin/env bash\nfor a in "$@"; do case "$a" in {victim}) echo "simulated: no space" >&2; exit 1;; esac; done\nexec {shutil.which("cp")} "$@"\n');(b/'cp').chmod(0o755)
    env=dict(os.environ,PATH=f'{b}:{os.environ["PATH"]}' if victim else os.environ['PATH'],BRIDGE_DIR=str(s),BRIDGE_PUT=str(Q/'sim.py'),BRIDGE_TEST=test and '/home/sam/linuxai/scratch/ba-types/candidate_test.sh' or str(s/'t.sh'),BRIDGE_UNIT='test-only.service',CASE=name,LOOK=','.join(F),H=h(V/'bridge.py'),D=str(V))
    r=subprocess.run(['bash',str(Q/'../put_live.sh'),str(V),h(V/'bridge.py'),h(A/'bridge.py'),','.join(line or L),J],env=env,capture_output=True,text=True,timeout=600);now={**state(s),'bridge.py':h(s/'bridge.py')}
    good=now==old if end=='old' else all(now[f]==h(V/f) for f in F);(s/'out.txt').write_text(r.stdout+r.stderr);say(name,r.returncode==rc and good,f'exit {r.returncode}, {end}: {good} |',[l for l in r.stdout.splitlines() if l.startswith(('STOP','ALL LIVE','NOTHING','LOOK','TAKEN'))]);return s,r
for f in L:script('staging_fails_'+f.replace('/','_'),f'*/new/{f}',1,'old')
s=fixture('helper_not_written');old=state(s);t=(Q/'../put_live.sh').read_text();bt=Q/'more-run/bad.sh'
for name,a,b in(('the helper file is empty',"cat > $P/files.py <<'E' ||","cat > /dev/null <<'E' ||"),('the helper file is cut off',"cat > $P/files.py <<'E' ||","head -c 3000 > $P/files.py <<'E' ||")):
    assert t.count(a)==1;bt.write_text(t.replace(a,b));r=subprocess.run(['bash',str(bt),str(V),h(V/'bridge.py'),h(A/'bridge.py'),','.join(L),J],env=dict(os.environ,BRIDGE_DIR=str(s),BRIDGE_PUT=str(Q/'sim.py'),BRIDGE_TEST=str(s/'t.sh'),BRIDGE_UNIT='test-only.service',CASE='x',LOOK=','.join(F),H=h(V/'bridge.py'),D=str(V)),capture_output=True,text=True,timeout=300)
    say(name,r.returncode==1 and state(s)==old and 'not whole' in r.stdout,f'exit {r.returncode}',r.stdout.strip()[-120:])
script('check_folder_fails','*/runtime-qa/',1,'old')
s,r=script('real_check_without_the_money_lesson',None,0,'new',test='real')
say('ground-money-attacks.md stays away',not(s/'skills/ground-money-attacks.md').exists() and len(list((s/'skills').glob('*.md')))==len(list((A/'skills').glob('*.md')))+2,len(list((s/'skills').glob('*.md'))),'skills')
print('MORE',bad,'bad');sys.exit(bad>0)
