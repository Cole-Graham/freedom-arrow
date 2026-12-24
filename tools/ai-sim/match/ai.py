# 20 Dec 2026 (Lateralus thread, supply test): stage a reflink copy of the installed game with a test FreedomArrow.Runtime.dll, the
# Local Skirmish autorun file and the commander offline-test flag; swap it in; swap the original back after the game exits.
# Usage: ai.py stage|restore|watch   (pattern of bench1218/bench.py and ba-ldtest-1219/ld.py)
import sys,os,json,hashlib,shutil,subprocess,ctypes,time
from pathlib import Path
H=Path.home(); game=H/'.local/share/Steam/steamapps/common/broken_arrow'; p=H/'ba-aitest-llm'; g=p/'copy'; rec=p/'before.json'
def sha(f):return hashlib.sha256(Path(f).read_bytes()).hexdigest()
def ino(a):return os.stat(a).st_ino
def busy():return subprocess.run(['pgrep','-f','BrokenArrow.ex[e]'],stdout=subprocess.DEVNULL).returncode==0
def exchange(a,b):
    libc=ctypes.CDLL(None,use_errno=True)
    if libc.renameat2(-100,os.fsencode(a),-100,os.fsencode(b),2)!=0:raise OSError(ctypes.get_errno(),'exchange failed')
def restore():
    b=json.loads(rec.read_text())
    if ino(game)==b['copy']: assert not busy(); exchange(game,g)
    assert ino(game)==b['game']; print('RESTORED original install, inode',ino(game),flush=True)
    (p/'done.json').write_text(json.dumps(dict(restored=True,t=time.time())))
op=sys.argv[1]
if op=='stage':
    assert not busy() and not g.exists()
    (p/'done.json').unlink(missing_ok=True)
    subprocess.run(['cp','-a','--reflink=always',str(game),str(g)],check=True)
    U=g/'UserData/FreedomArrow'
    swap={}
    for m in ('FreedomArrow.Runtime.dll','FABALocalSkirmish.dll'):
        if (p/m).exists(): old=sha(g/'Mods'/m); shutil.copy2(p/m,g/'Mods'/m); swap[old]=sha(g/'Mods'/m)
    cfg=json.loads((p/'autorun.json').read_text())
    for d in sorted((p/'maps').glob('*')) if (p/'maps').exists() else []:   # test maps over the packaged ones (the mod installs them into the copy itself)
        q=U/'scenarios'/d.name;q.mkdir(parents=True,exist_ok=True)
        for f in d.iterdir():
            if (q/f.name).exists(): swap[sha(q/f.name)]=sha(f)
            shutil.copy2(f,q/f.name)
    for f in sorted((p/'files').rglob('*')) if (p/'files').exists() else []:   # other test files, same paths as in the game folder
        if f.is_file():
            q=g/f.relative_to(p/'files')
            if q.exists(): swap[sha(q)]=sha(f)
            shutil.copy2(f,q)
    def fix(f):   # every file hash pinned in a json of the package
        t=f.read_text(); n=t
        for a,b in swap.items(): n=n.replace(a,b)
        if n!=t: old=sha(f); f.write_text(n); swap[old]=sha(f); print('pins',f.name,flush=True)
    for f in [*(g/'UserData/FAConquestPrototype').glob('*.json'),U/'payload-manifest.json',U/'pla-package-manifest.json']: fix(f)
    shutil.copy2(p/'autorun.json',g/'UserData/LocalSkirmish-autorun.json')
    if not cfg.get('vanilla'): (g/'UserData/FACommander-offline-test.flag').write_text('AI test, country=%s%s%s\n'%(cfg.get('country',4),', marks' if cfg.get('marks') else '',', ready, llm='+cfg['llm'] if cfg.get('llm') else '')+(', free' if cfg.get('free') else '')+(', officers' if cfg.get('officers') else '')+(', decks='+cfg['decks'] if cfg.get('decks') else ''))
    lg=g/'MelonLoader/Latest.log'
    if lg.exists(): lg.rename(p/'old-Latest.log')
    rec.write_text(json.dumps(dict(game=ino(game),copy=ino(g),t=time.time())))
    exchange(game,g); print('STAGED dll',sha(game/'Mods/FreedomArrow.Runtime.dll')[:12],flush=True)
elif op=='restore': restore()
elif op=='watch':
    seen=False; t0=time.time()
    while time.time()-t0<3600:
        b=busy(); seen=seen or b
        if seen and not b: time.sleep(5); break
        time.sleep(3)
    if (game/'MelonLoader/Latest.log').exists(): shutil.copy2(game/'MelonLoader/Latest.log',p/'Latest.log')
    for i in range(30):
        if not busy(): break
        time.sleep(2)
    restore()
