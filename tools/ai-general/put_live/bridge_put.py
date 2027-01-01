#!/usr/bin/env python3
"""bridge_put.py NEWFILE --expect HASH [--quiet-min N] [--no-restart] [--check CMD]: the ONE way to change the live general's bridge.py (Virgil's copies and BA Codex).
HASH = first 12 of the sha256 of the live file you started from. Holds a lock from the check to the end, keeps a backup by hash, swaps in one step, restarts
fa-ai-public, and checks that the new process itself holds the port and gives the gate's own answer (locally, no model asked: a provider outage is not our fault).
When the service does not come up it puts the old file back, but only if nobody changed the file meanwhile, and checks that too. Going back = the same command with the backup.
NEWFILE is read once, into a staged copy beside the live file. That copy is compiled, given to CMD (a shell command, $CANDIDATE = the copy, must exit 0; see
candidate_test.sh) and then published, so what goes live is what was tested, whatever happens to NEWFILE or to the backup meanwhile (TARS #857 D).
The swap EXCHANGES the two files, so what came out is looked at: an edit by someone without the lock is found, given back and kept in bridge-backups/.
The same file again (after --no-restart, or after this was killed halfway): CMD is asked again and a failure stops it here too (TARS #857 E); then 0 when the running
process started after the file was put there, else it restarts it.
--with CMD (files that belong to the new one: income.py, skills, tune.json): runs inside the lock after the last look for quiet, right before the swap. It must undo nothing itself. --undo CMD takes back what --with wrote: it runs when --with fails,
when the swap is refused, and, when the new one does not come up, after the old bridge.py is back and BEFORE it is started, so no bridge ever starts beside the files of the other. Both must exit 0; an --undo that fails ends in 3. With --with a file
that is live already is restarted too. --want HASH: NEWFILE must be this one when it is read, whatever happened to it while somebody waited for quiet. --loads A,B: files beside the live one that are read at the start too; a process older than one of them counts as not running. --after CMD: looks at the result, still inside the
lock, after the new process answers; when it fails the answer is 3, never 0 (TARS #892). A cancel (INT, TERM, HUP) before the swap undoes and ends in 1; after the swap it is put off until the end (TARS #890 B, Virgil V725, 31 Dec 2026).
Exit 0 live and running (with --no-restart: in place) | 1 nothing changed | 2 failed, old file back and serving | 3 LOOK NOW: not serving, not known, or someone else's edit is in the way
(TARS #857 B and C, 27 Dec 2026: earlier versions could lose another edit, say "taken back" or "already live" when it was not, and take any 403 for ours.)"""
import argparse,ctypes,fcntl,hashlib,json,os,shutil,signal,subprocess,sys,time,urllib.error,urllib.request
S=os.environ.get('BRIDGE_DIR','/home/sam/tars/work/ba-dev/replicas/codex/work/ai-server'); U=os.environ.get('BRIDGE_UNIT','fa-ai-public.service'); PORT=os.environ.get('BRIDGE_PORT','8978'); L=S+'/bridge.py'; B=S+'/bridge-backups'
h=lambda p:hashlib.sha256(open(p,'rb').read()).hexdigest()[:12]
def sc(*a): return subprocess.run(['systemctl','--user',*a],capture_output=True,text=True,timeout=90)
def pid(): return sc('show',U,'-p','MainPID','--value').stdout.strip()
def holds_port(p):
    """the service's own process listens on PORT, not some other program"""
    ino=set()
    for f in ('/proc/net/tcp','/proc/net/tcp6'):
        for l in open(f).read().splitlines()[1:] if os.path.exists(f) else []:
            c=l.split()
            if c[3]=='0A' and int(c[1].rsplit(':',1)[1],16)==int(PORT): ino.add(f'socket:[{c[9]}]')
    try: return any(os.readlink(f'/proc/{p}/fd/{x}') in ino for x in os.listdir(f'/proc/{p}/fd'))
    except OSError: return False
def ready(p):
    """it holds the port and answers a bad match id the way our gate does"""
    if not holds_port(p): return False
    try: urllib.request.urlopen(urllib.request.Request(f'http://127.0.0.1:{PORT}/general/ready-check',b'{}'),timeout=5); return False
    except urllib.error.HTTPError as e:
        try: return e.code==403 and json.loads(e.read())=={'error':'match id'}
        except Exception: return False
    except Exception: return False
SETUP=240      # a match asks once when its setup begins and not again before the battle, 168 s later in the middle of 141 matches, 226 s in the longest
def asked():
    """until when a match has last needed us: the end of the last question of each match in general.jsonl, and SETUP s more for one that is in its setup (a bridge that starts again in there has lost the decks, they come with the first question only). Questions without a match id do not
    count: ready() above asks such a one, the bridge writes it down, and the file's own time then said "a match asked just now" to the very call that had looked: a put of files beside the same bridge (--with, same hash) could never find it quiet (1 Jan 2027, v839: 47 looks in 5 min, nothing
    live). A line that cannot be read counts as a match, at the file's time; so does an empty file. Something written while we read: now"""
    G=S+'/general.jsonl'
    try:
        with open(G,'rb') as f: n=f.seek(0,2); m=os.fstat(f.fileno()).st_mtime; f.seek(max(0,n-(1<<20))); rows=f.read().split(b'\n')[n>1<<20:]
        if (os.path.getsize(G),os.path.getmtime(G))!=(n,m): return time.time()
        t,best,seen,edge=m,None,set(),m
        for r in reversed(rows):
            if not r.strip(): continue
            d=json.loads(r); t=float(d['time']); edge=min(m,t+float(d.get('seconds') or 0))
            if d.get('match')=='ready-check' and d.get('refused')=='match id' or d.get('match') in seen: continue
            if best is not None and t<best-900: break
            seen.add(d.get('match')); st=d.get('state'); e=edge+(SETUP if isinstance(st,dict) and (st.get('t') or 0)<0 else 0); best=e if best is None else max(best,e)
        # A setup just outside this tail can be as recent as its oldest complete record.
        if n>1<<20: return max(best or 0,edge+SETUP)
        return min(m,t) if best is None else best      # None: nothing but such questions in the last megabyte, no match since the oldest of them
    except Exception:
        try: return os.path.getmtime(G)
        except OSError: return time.time()
def busy():
    """a question is being answered right now: an open connection on PORT. The bridge writes its line only when the answer is there, so the log cannot know of it (TARS #898, 1 Jan 2027: a restart cut an accepted question off). The bridge closes after every answer"""
    for f in ('/proc/net/tcp','/proc/net/tcp6'):
        for l in open(f).read().splitlines()[1:] if os.path.exists(f) else []:
            c=l.split()
            if c[3]=='01' and int(c[1].rsplit(':',1)[1],16)==int(PORT): return True
    return False
LOADS=[]   # --loads: what the general reads once, at its start (income.py, aa-reach.json ..), beside the live file
def runs_live_file(p):
    """the process started after the file got its name (ctime = the swap), so that is the file it read; the same for every file of --loads (TARS #892: a run that was killed before the restart left a process with the old income.py)"""
    try: t=int(open(f'/proc/{p}/stat').read().rsplit(')',1)[1].split()[19])/os.sysconf('SC_CLK_TCK')
    except (OSError,IndexError,ValueError): return False
    try: newest=max(os.stat(f).st_ctime for f in (L,*(f'{S}/{x}' for x in LOADS)))
    except OSError: return False
    return time.time()-float(open('/proc/uptime').read().split()[0])+t>newest
def restart():
    old=pid(); r=sc('restart',U)
    if r.returncode: return f'restart failed: {r.stderr.strip()[:150]}'
    for _ in range(20):
        time.sleep(0.5); new=pid()
        if new not in ('','0',old) and ready(new): return ''
    return f'no new process of ours answering on {PORT} after 10 s (pid {old} -> {pid()})'
def keep(p):
    b=f'{B}/{h(p)}.py'; os.makedirs(B,exist_ok=True)
    if not os.path.exists(b): shutil.copy2(p,b)
    if h(b)!=h(p): raise OSError(f'backup {b} is not what it should be')
    return b
def exchange(a,b):
    if ctypes.CDLL(None,use_errno=True).renameat2(-100,a.encode(),-100,b.encode(),2): raise OSError(ctypes.get_errno(),'exchange failed')
class Changed(Exception): pass
def stage(src,want):
    """a copy of src beside the live file, with exactly the content `want`"""
    t=f'{S}/bridge.py.tmp-{os.getpid()}'
    try:
        shutil.copy(src,t); os.chmod(t,0o755)
        if h(t)!=want: raise Changed(f'{src} is not {want} any more')
        return t
    except BaseException: drop(t); raise
def drop(t,*known):
    if os.path.exists(t):
        if known and h(t) not in known: keep(t)
        os.unlink(t)
def swap(t,want,expect):
    """'' = the staged file t is live and what it replaced was `expect`. Otherwise why not; then the live file is the other's edit, a copy of it in bridge-backups/"""
    try:
        if h(t)!=want: return 'the staged copy was changed'
        if h(L)!=expect: return f'live is {h(L)} now, not {expect}: changed by someone without the lock'
        exchange(t,L)
        if h(t)==expect: return ''
        theirs=keep(t); exchange(t,L); return f'someone without the lock wrote it in that very moment; theirs is live again and kept as {theirs}'
    finally: drop(t,want,expect)
def tested(t,want,cmd):
    """'' = the staged copy compiles and passes cmd, and is still the same file"""
    try: compile(open(t,'rb').read(),t,'exec')
    except (SyntaxError,ValueError) as x: return f'the new file does not compile ({x})'
    if cmd:
        r=subprocess.run(cmd,shell=True,capture_output=True,text=True,timeout=900,env={**os.environ,'CANDIDATE':t})
        if r.returncode: return f'the new file fails its test (exit {r.returncode}): {(r.stdout+r.stderr).strip()[-300:]}'
    return '' if h(t)==want else 'its test changed the staged copy'
late=cancelled=False   # late: from --with to the end a cancel is only noted
def on_signal(n,_):
    global cancelled
    if not late: raise KeyboardInterrupt
    cancelled=True
def run(cmd,what):
    """'' = cmd went well. In a session of its own: a Ctrl-C does not reach it"""
    if not cmd: return ''
    p=None
    try:
        p=subprocess.Popen(cmd,shell=True,stdout=subprocess.PIPE,stderr=subprocess.STDOUT,text=True,start_new_session=True); o=p.communicate(timeout=60)[0].strip()
        if o: print(o)
        return f'{what} failed (exit {p.returncode}): {o[-300:]}' if p.returncode else ''
    except Exception as x:
        if p and p.poll() is None: os.killpg(p.pid,signal.SIGKILL); p.wait()
        return f'{what} failed: {type(x).__name__}: {x}'
def main():
    for n in (signal.SIGINT,signal.SIGTERM,signal.SIGHUP): signal.signal(n,on_signal)
    try: return put()
    except KeyboardInterrupt: print('cancelled before anything was changed: nothing done'); return 1
def put():
    global late
    p=argparse.ArgumentParser(); p.add_argument('new'); p.add_argument('--expect',required=True); p.add_argument('--quiet-min',type=float,default=0); p.add_argument('--no-restart',action='store_true'); p.add_argument('--check'); p.add_argument('--with',dest='with_'); p.add_argument('--undo'); p.add_argument('--want'); p.add_argument('--after'); p.add_argument('--loads',default=''); a=p.parse_args(); LOADS[:]=[x for x in a.loads.split(',') if x]
    if bool(a.with_)!=bool(a.undo) or a.with_ and a.no_restart: p.error('--with and --undo go together, and not with --no-restart')
    k=open(S+'/.bridge.lock','w')
    try: fcntl.flock(k,fcntl.LOCK_EX|fcntl.LOCK_NB)
    except OSError: print('someone else is changing the bridge now: nothing done'); return 1
    new=h(a.new); live=h(L)
    if a.want and new!=a.want[:12]: print(f'{a.new} is {new}, not {a.want[:12]}: it was changed. Nothing done'); return 1
    def good(text):
        """the last word, inside the lock"""
        e=run(a.after,'--after')
        if not e and h(L)!=new: e=f'the live file is {h(L)}'
        print(f'LOOK NOW: {text}, but {e}' if e else text); return 3 if e else 0
    idle=lambda:0 if busy() else (time.time()-asked())/60; age=idle(); noisy=f'a match asked {max(age,0):.1f} min ago{" or is in its setup" if age<0 else ""}, wanted {a.quiet_min}: nothing done'
    if new==live:
        q=pid(); on=runs_live_file(q) and ready(q); is_='already live and running' if on else 'in place, NOT running yet'
        if (not on or a.with_) and not a.no_restart and age<a.quiet_min: print(f'{new} is {is_}; '+noisy); return 1
        t=''
        try: t=stage(a.new,new); e=tested(t,new,a.check)
        except Exception as x: e=f'{type(x).__name__}: {x}'
        finally:
            if t: drop(t,new)
        was,q=on,pid(); on=runs_live_file(q) and ready(q); is_='already live and running' if on else 'in place, NOT running yet'   # the test may have taken minutes: look again
        if was and not on: print(f'LOOK NOW: {new} was running when I began and is not answering now (pid {q}){"; "+e if e else ""}. Not restarted by me: the same command again does that'); return 3
        if not e and h(L)!=new: e=f'someone changed the live file meanwhile (now {h(L)})'
        if not e and (not on or a.with_) and not a.no_restart and idle()<a.quiet_min: e='a match began while the file was tested'
        if e: print(f'{new} is {is_}, but {e}: nothing done'); return 1
        if on and not a.with_: return good(f'{new} is {is_}')
        if a.with_:
            late=True; e=run(a.with_,'--with') or ('cancelled before the restart' if cancelled else '') or ('a match began while the files went in' if not a.no_restart and idle()<a.quiet_min else '')
            if e:
                u=run(a.undo,'--undo'); print(f'LOOK NOW: {new} runs on, but {e}; {u}' if u else f'{new} runs on as before: {e}; its files are taken back'); return 3 if u else 1
        if a.no_restart: print(f'{new} is {is_}: runs from the next restart'); return 0
        try: e=restart()
        except Exception as x: e=f'{type(x).__name__}: {x}'
        if a.with_ and e and h(L)==new:
            print(f'{new} did not come up with the new files: {e}'); u=run(a.undo,'--undo'); e=restart()
            if u or e: print(f'LOOK NOW: {u or "the files are the old ones again"}; restart: {e or "answering"}'); return 3
            print(f'{new} is answering again with the old files'); return 2
        if e or h(L)!=new: print(f'LOOK NOW: {new} was in place but did not come up: {e or "file is "+h(L)}. Earlier files: {B}/'); return 3
        return good(f'{new} was in place, now running and answering')
    if live!=a.expect[:12]: print(f'live is {live}, not {a.expect[:12]}: start again from the live file. Nothing done'); return 1
    if age<a.quiet_min: print(noisy); return 1
    t=''
    try:
        t=stage(a.new,new); e=tested(t,new,a.check)
        if not e and idle()<a.quiet_min: e='a match began while the new file was tested'
        if e: print(f'{e}: nothing done'); return 1
        b=keep(L); late=True
        e='live changed while I made the backup' if h(b)!=live else run(a.with_,'--with') or ('cancelled before the swap' if cancelled else '') or ('a match began while the files went in' if idle()<a.quiet_min else '') or swap(t,new,live)
    except Exception as x:
        same=h(L)==live; u=run(a.undo,'--undo') if late and h(L)!=new else ''; print(f'{"LOOK NOW: "+u if u else "nothing changed" if same else "LOOK NOW: half done, live is "+h(L)}: {type(x).__name__}: {x}'); return 1 if same and not u else 3
    finally:
        if t: drop(t,new,live)
    if e:
        u=run(a.undo,'--undo'); print(f'LOOK NOW: {u}. The swap did not happen: {e}' if u else f'nothing of mine is live: {e}'); return 3 if u else 1
    try:
        back=f'back: {sys.argv[0]} {b} --expect {new}'
        if a.no_restart and h(L)!=new: print(f'LOOK NOW: someone changed the file right after the swap (now {h(L)}); left alone'); return 3
        if a.no_restart: print(f'{live} -> {new} in place, NOT running yet: runs from the next restart | {back}'); return 0
        e=restart()
        if h(L)!=new: print(f'LOOK NOW: someone changed the file while I restarted (now {h(L)}); left alone. {e}'); return 3
        if not e: return good(f'{live} -> {new} live and answering | {back}')
        print(f'{new} did not come up: {e}'); e=swap(stage(b,live),live,new)
        if e: print(f'LOOK NOW: could not put {live} back: {e}{"; the files of --with still lie there" if a.with_ else ""}'); return 3
        u=run(a.undo,'--undo'); e=restart()   # the files first, then the start; a bridge beside wrong files is better than none, but that is a 3
        if e or u or h(L)!=live: print(f'LOOK NOW: put {live} back, but: {"; ".join(filter(None,(u,e))) or "file is "+h(L)}'); return 3
        print(f'{live} is back and answering'); return 2
    except Exception as x: print(f'LOOK NOW: {type(x).__name__}: {x}; live file is {h(L) if os.path.exists(L) else "GONE"}, wanted {new}, before {live} ({b})'); return 3
if __name__=='__main__': sys.exit(main())
