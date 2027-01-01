"""test.py NEWDIR : put_live.sh with the real bridge_put.py (sim.py), on a copy of the live files. Exit code 1 when one case does not end as it should"""
import hashlib,json,os,shutil,subprocess,sys,time
from pathlib import Path
Q=Path(__file__).resolve().parent;V=Path(sys.argv[1]).resolve();LIVE=Path(os.environ['BEFORE_COPY']);h=lambda p:hashlib.sha256(Path(p).read_bytes()).hexdigest()[:12] if Path(p).is_file() else 'none'
L=['income.py','aa-reach.json']+['skills/'+x+'.md' for x in('take-what-is-open','attack-when-behind','ground-money-attacks','main-effort','tanks-with-aa-and-aps')];F=['bridge.py']+L;J='{"tick_even": 2, "aa_behind_vehicle": 125, "aa_behind_foot": 60}';bad=0
shutil.rmtree(Q/'run',ignore_errors=True)
def case(name,rc,end,test='exit 0',before=None,files=L,same=False,after=None,starts=None):
    """end: old | new | {file: hash or 'old'/'new', 'tune': tick_even}"""
    global bad;s=Q/'run'/name.replace(' ','_').replace(',','');s.mkdir(parents=True);(s/'bridge-backups').mkdir()
    for f in('bridge.py','income.py','sead.py','limits.py','unit-limits.json','tune.json'):shutil.copy2(LIVE/f,s/f)
    shutil.copytree(LIVE/'skills',s/'skills');(s/'general.jsonl').touch();os.utime(s/'general.jsonl',(1,1));(s/'t.sh').write_text(test.replace('$S',str(s)))
    if same:shutil.copy2(V/'bridge.py',s/'bridge.py')
    if before:before(s)
    old={f:h(s/f) for f in F}|{'tune':json.loads((s/'tune.json').read_text()).get('tick_even')};raw=(s/'tune.json').read_bytes();new={f:h(V/f) for f in F}|{'tune':2};x=old['bridge.py'] if not same else new['bridge.py']
    env=dict(os.environ,BRIDGE_DIR=str(s),BRIDGE_PUT=str(Q/'sim.py'),BRIDGE_TEST=str(s/'t.sh'),BRIDGE_UNIT='test-only.service',CASE=name,LOOK=','.join(F),H=new['bridge.py'],D=str(V))
    r=subprocess.run(['bash',str(Q/'../put_live.sh'),str(V),new['bridge.py'],x,','.join(files),J],env=env,capture_output=True,text=True,timeout=200);got={f:h(s/f) for f in F}|{'tune':json.loads((s/'tune.json').read_text()).get('tick_even')}
    want=old if end=='old' else new if end=='new' else {**old,**{k:{'old':old,'new':new}[v][k] if v in('old','new') else v for k,v in end.items()}}
    seen=[json.loads(l) for l in open(s/'starts')] if (s/'starts').exists() else [];word=lambda v:'all new' if v==new else 'all old' if v==old else 'MIXED '+str({k:v[k] for k in v if v[k] not in(old[k],)});views=[word(v) for v in seen];left=[str(p.relative_to(s)) for p in s.rglob('*.tmp*') if p.is_file()]
    faults=[t for t,c in((f'exit {r.returncode}, not {rc}',r.returncode==rc),(f'lies there: {[(k,got[k],want[k]) for k in want if got[k]!=want[k]]}',got==want),(f'started: {views}, not {starts}',starts is None or views==starts),(f'left over {left}',not left),('no line that says what lies there','--- now: bridge.py' in r.stdout),('tune.json is not byte for byte the old one',end!='old' or (s/'tune.json').read_bytes()==raw)) if not c]
    if after and (q:=after(s,r,env)):faults.append(q)
    w=(s/'withs').read_text().split('\n')[:-1] if (s/'withs').exists() else [];bad+=bool(faults);print('BAD' if faults else 'ok ',name,'| exit',r.returncode,'| starts:',views or 'none','| files written:',w or 'never','|',next((l for l in r.stdout.splitlines() if l.startswith(('ALL LIVE','TAKEN BACK','LOOK NOW','NOTHING LIVE')) ),''),*faults,flush=True)
    (s/'out.txt').write_text(r.stdout+r.stderr)
    if faults:print(r.stdout[-1500:],r.stderr[-800:])
def busy(s):os.utime(s/'general.jsonl',None)
def back(s,r,env):
    l=next(x for x in r.stdout.splitlines() if x.startswith('BACK: '))[6:];a=LIVE;q=subprocess.run(l,shell=True,env={**env,'CASE':'way back'},capture_output=True,text=True)
    ok=q.returncode==0 and all(h(s/f)==h(a/f) for f in F) and (s/'tune.json').read_bytes()==(a/'tune.json').read_bytes();return '' if ok else 'the way back: '+q.stdout+q.stderr
case('all well',0,'new',starts=['all new'],after=back)
case('lock held',1,{'aa-reach.json':'new'},starts=[])
case('does not come up',2,'old',starts=['all new','all old'])
case('numbers not writable',1,'old',before=lambda s:(s/'tune.json.tmp').mkdir(),starts=[])
case('one file not writable',1,'old',before=lambda s:(s/'skills/main-effort.md.tmp').mkdir(),starts=[])
case('a match begins during the test',0,'new',test='[ -e $S/once ] || { touch $S/once $S/general.jsonl; (sleep 3; touch -d "2 hours ago" $S/general.jsonl) & }; exit 0',starts=['all new'])
case('the test fails',1,'old',test='exit 1',starts=[])
case('cancel before swap',130,'old',starts=[])
case('cancel after swap',0,'new',starts=['all new'])
def theirs(s,r,env):return '' if (s/'bridge.py').read_text().endswith('# theirs\n') and h(s/'income.py')==h(LIVE/'income.py') else 'the edit of the other is gone'
case('swap refused',1,{'bridge.py':hashlib.sha256((LIVE/'bridge.py').read_bytes()+b'# theirs\n').hexdigest()[:12]},starts=[],after=theirs)
case('other changes numbers',2,{'tune':1},starts=['all new',"MIXED {'tune': 1}"],after=lambda s,r,e:'' if (d:=json.loads((s/'tune.json').read_text())).get('sam_turn')==777 and 'aa_behind_foot' not in d and 'aa_behind_vehicle' not in d else 'numbers: '+str(d))
case('other changed a file before',1,{'income.py':hashlib.sha256(b'theirs').hexdigest()[:12]},test='printf theirs > $S/income.py',starts=[])
case('backup damaged',1,'old',before=lambda s:(s/'bridge-backups'/('income.py.'+h(s/'income.py'))).write_text('x'),starts=[])
case('undo fails',3,{'income.py':hashlib.sha256((V/'income.py').read_bytes()+b'# theirs\n').hexdigest()[:12]},starts=None)
case('only files',0,'new',same=True,starts=['all new'])
case('only files, does not come up',2,'old',same=True,starts=['all new','all old'])
print('SWAPTEST',bad,'bad');sys.exit(bad>0)
