"""the REAL bridge_put.py; only the restart of the service is simulated: it writes down what a bridge that starts now would read. CASE puts one fault in"""
import importlib.util,json,os,signal,sys,time,fcntl
p=importlib.util.spec_from_file_location('bp',os.path.dirname(os.path.abspath(__file__))+'/../bridge_put.py');bp=importlib.util.module_from_spec(p);p.loader.exec_module(bp);S=bp.S;C=os.environ['CASE'];assert '/swaptest/run/' in S or '/swaptest/more-run/' in S or '/swaptest/four-run/' in S or '/swaptest/five-run/' in S
def view():return {**{f:bp.h(f'{S}/{f}') if os.path.exists(f'{S}/{f}') else 'none' for f in os.environ['LOOK'].split(',')},'tune':json.load(open(S+'/tune.json')).get('tick_even')}
def restart():
    if C=='killed before the restart':os._exit(137)
    v=view();open(S+'/starts','a').write(json.dumps(v)+'\n')
    if C=='other changes numbers' and v['bridge.py']==os.environ['H']:d=json.load(open(S+'/tune.json'));d['tick_even']=1;d['sam_turn']=777;json.dump(d,open(S+'/tune.json','w'))
    if C=='undo fails' and v['bridge.py']==os.environ['H']:open(S+'/income.py','a').write('# theirs\n')
    if C=='cancel after swap':os.kill(os.getppid(),signal.SIGTERM);time.sleep(.5)
    bad={'does not come up':v['bridge.py']==os.environ['H'],'other changes numbers':v['bridge.py']==os.environ['H'],'undo fails':v['bridge.py']==os.environ['H'],'only files, does not come up':len(open(S+'/starts').readlines())==1,'the old one does not come up':v['bridge.py']!=os.environ['H']}.get(C)
    if C=='changed between start and look':open(S+'/income.py','a').write('# theirs\n')
    return 'simulated: no answer' if bad else ''
bp.restart=restart;bp.pid=lambda:'1';bp.ready=lambda q:True;bp.runs_live_file=lambda q:not os.path.exists(S+'/starts') or os.stat(S+'/starts').st_mtime>max(os.stat(f).st_ctime for f in [S+'/bridge.py']+[f'{S}/{x}' for x in bp.LOADS if os.path.exists(f'{S}/{x}')])   # the simulated process is as old as the last line of "starts"
run0=bp.run
def run(cmd,what):
    if what=='--with':open(S+'/withs','a').write(f'quiet for {time.time()-os.path.getmtime(S+"/general.jsonl"):.0f} s\n')
    if what=='--with' and C=='killed inside --with':      # right after the KILL_AT-th line of the journal, before the step it speaks of
        import subprocess;f=cmd.split()[2];subprocess.run([sys.executable,'-B','-c','import os,runpy,sys;n=[0];real=os.fsync\ndef fs(fd):\n    real(fd);n[0]+=1\n    if n[0]==int(os.environ["KILL_AT"]):os._exit(137)\nos.fsync=fs;sys.argv=[sys.argv[1],"go"];runpy.run_path(sys.argv[0],run_name="__main__")',f]);os._exit(137)
    e=run0(cmd,what)
    if what=='--with' and C=='cancel before swap':os.kill(os.getppid(),signal.SIGTERM);time.sleep(.5)
    if what=='--with' and C=='killed after --with' and not e:os._exit(137)
    if what=='--with' and C=='swap refused':open(S+'/bridge.py','a').write('# theirs\n')
    return e
bp.run=run
if C=='lock held':k=open(S+'/.bridge.lock','w');fcntl.flock(k,fcntl.LOCK_EX);open(S+'/aa-reach.json','w').write(open(os.environ['D']+'/aa-reach.json').read())
r=bp.main()
if C=='cancelled after the work' or C=='cancelled after a refusal':signal.signal(signal.SIGTERM,signal.SIG_DFL);sys.stdout.flush();os.kill(os.getppid(),signal.SIGTERM);time.sleep(3)
sys.exit(r)
