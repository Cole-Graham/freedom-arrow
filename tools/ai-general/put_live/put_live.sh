#!/usr/bin/env bash
# put_live.sh DIR HASH EXPECT [FILES] [NUMBERS] : the bridge of DIR goes live at the first moment no match has asked for 60 s (Virgil V397), only for a file TARS has passed. Its own bridge_test.py is the check. FILES (a,b,skills/c.md) go from DIR each to
# the same place, NUMBERS ('{"x": 1}') into tune.json. Bridge, files and numbers go in together and come back together (TARS #889, #890): bridge_put.py calls files.py "go" inside its lock, after the last look for quiet and right before the swap, and
# files.py "undo" when the swap is refused or cancelled or, when the new bridge does not come up, before the old one is started. undo takes back only what this run wrote, and only where it still lies as written.
# What lies there is written down before the check is made; when one file the general reads is another one when it is time, nothing goes in and the call ends in 1: the check was for other files, call again. The way back is refused, with nothing
# touched, when something newer lies there (TARS #892, 18:32).
# The bridge is copied too before the wait and must still be HASH when it goes in; the last look at all files is made inside the lock, by bridge_put.py --after. The same call again when all of it is live: nothing is written, no restart (TARS #892).
# Ends with what lies there now and the exit code of bridge_put.py: 0 live | 1 nothing live | 2 the old one is back | 3 LOOK NOW | 130 cancelled, nothing live
set -u; W=/home/sam/tars/work/ba-dev/replicas/codex/work; S=${BRIDGE_DIR:-$W/ai-server}; D=$(readlink -f "$1"); H=$2; X=$3; L=${4:-}; J=${5:-}; B=$S/bridge-backups; h(){ [ -f "$1" ] && sha256sum "$1" | cut -c1-12 || echo none; }
PUT=${BRIDGE_PUT:-/home/sam/linuxai/scratch/ba-types/bridge_put.py}; TEST=${BRIDGE_TEST:-/home/sam/linuxai/scratch/ba-types/candidate_test.sh}
[ "$(h $D/bridge.py)" = $H ] || { echo "STOP: $D/bridge.py is not $H"; exit 1; }
[ "$(h $S/bridge.py)" = $X ] || [ "$(h $S/bridge.py)" = $H ] || { echo "STOP: the live bridge is $(h $S/bridge.py), not $X"; exit 1; }
python3 $PUT --help 2>/dev/null | grep -q -- --after || { echo "STOP: $PUT does not know --with, --undo, --want and --after"; exit 1; }
stop(){ echo "STOP: $*. Nothing live"; exit 1; }
for q in $(ls -td $B/put-*/ 2>/dev/null); do q=${q%/}; [ -f $q/wrote ] && grep -q "^def cut_off" $q/files.py && python3 -B $q/files.py cut_off || continue   # an earlier run was killed on its way: its files go back first
  flock -n "$S/.bridge.lock" bash -c '
    python3 -B "$1/files.py" cut_off || exit 1
    echo "an earlier run was cut off (${1##*/}): its files are taken back first"
    exec python3 -B "$1/files.py" undo
  ' recovery "$q" || stop "recovery state changed, lock busy or undo failed; inspect before retrying"
done
P=$B/put-$H-$(date +%m%d-%H%M%S)-$$; mkdir -p $P/new && : > $P/files && printf '%s' "$J" > $P/numbers && [ "$(cat $P/numbers)" = "$J" ] || stop "no folder $P"   # stays in bridge-backups after a swap: the way back is files.py "undo" of this folder
for f in ${L//,/ }; do   # name, what is live now, what is to come: that very copy is tested and goes live. Each step is looked at (TARS #890, 31 Dec 17:47: a copy that failed went through as "none none")
  n=$(h $D/$f); [ "$n" != none ] || stop "no $D/$f"; mkdir -p $P/new/$(dirname $f) && cp $D/$f $P/new/$f || stop "$f could not be copied"; [ "$(h $P/new/$f)" = $n ] || stop "the copy of $f is $(h $P/new/$f), not $n"
  echo "$f $(h $S/$f) $n" >> $P/files || stop "$P/files could not be written"; done
cp $D/bridge.py $P/bridge.new && [ "$(h $P/bridge.new)" = $H ] || stop "bridge.py could not be copied"
[ "$(wc -l < $P/files)" = "$(wc -w <<< "${L//,/ }")" ] || stop "$P/files has not every file"
cat > $P/files.py <<'E' || stop "$P/files.py could not be written"
"""files.py go | undo | look : the files and numbers of one put_live.sh run. go: everything is looked at first, a backup by hash of each and that backup read again; then for each: written beside its place, NOTED in "wrote" (what was there, what comes) and
only then exchanged; what comes out of the exchange must be what was there at the first look, else it goes back and the run stops. The numbers last. undo: what "wrote" says, last one first, only where it still lies as this run wrote it; at the
end every file of the plan is looked at, so nothing of ours can stay without a word. Exit 1 when one thing did not go as it should, with a line that says which (TARS #890, 31 Dec 17:47)"""
import ctypes,hashlib,json,os,shutil,sys
P=os.path.dirname(os.path.abspath(__file__));B=os.path.dirname(P);S=os.path.dirname(B);T=S+'/tune.json';W=P+'/wrote'
h=lambda p:hashlib.sha256(open(p,'rb').read()).hexdigest()[:12] if os.path.isfile(p) else 'none'
L=S+'/bridge.py';WAS=P+'/bridge.was'
plan=[l.split() for l in open(P+'/files')];numbers=json.loads(open(P+'/numbers').read() or '{}');bk=lambda f,o:f'{B}/{f.replace("/","_")}.{o}'
def no(t):print(t);sys.exit(1)
def keep(f,o):
    b=bk(f,o)
    if not os.path.exists(b):shutil.copy2(f'{S}/{f}',b)
    if h(b)!=o:no(f'the backup {b} is {h(b)}')
def rename(a,b,flag):
    """flag 1: only when nothing lies at b; 2: a and b change places"""
    if ctypes.CDLL(None,use_errno=True).renameat2(-100,a.encode(),-100,b.encode(),flag):e=ctypes.get_errno();raise OSError(e,os.strerror(e),b)
def write(src,f,want,was,*entry):
    """src goes to the place of f in one step, where `was` must lie ('none' = nothing). entry = the line for "wrote", on the disk before the step"""
    p=f'{S}/{f}';t=p+'.tmp';os.makedirs(os.path.dirname(p),exist_ok=True);shutil.copy(src,t)
    if h(t)!=want:no(f'{f}: the copy beside its place is not {want}')
    if was!='none':shutil.copymode(p,t)
    if entry:note(*entry)
    if was=='none':rename(t,p,1);return
    rename(t,p,2)
    if h(t)==was:os.unlink(t);return
    theirs=h(t);rename(t,p,2);os.unlink(t);no(f'{f} was {theirs} in that moment, not {was}: somebody else changed it, his file lies there again')
def note(*a):
    with open(W,'a') as o:o.write(json.dumps(a)+'\n');o.flush();os.fsync(o.fileno())
def noted():
    """the lines of "wrote"; a last line that is cut off (disk full) belongs to a step that was not made"""
    l=open(W).read().split('\n') if os.path.exists(W) else [];return [json.loads(x) for x in l[:-1]]
def snap():
    """every file the general reads, by hash: the modules and tables beside bridge.py and all skills. Not tune.json (numbers, changed by others too), not what nobody reads"""
    d={f:h(f'{S}/{f}') for f in sorted(os.listdir(S)) if f.endswith(('.py','.json')) and not f.startswith('bridge-') and f not in('tune.json','probe-state.json') and os.path.isfile(f'{S}/{f}')}
    for a,_,c in os.walk(S+'/skills'):d.update({os.path.relpath(a+'/'+x,S):h(a+'/'+x) for x in c if not x.endswith('.tmp')})
    return d
def other(want):
    now=snap();return [f'{f} is {now.get(f,"none")}, not {want.get(f,"none")}' for f in sorted({*now,*want}) if now.get(f,'none')!=want.get(f,'none')]
seen=lambda:json.load(open(P+'/seen.json'))
def see():
    with open(P+'/seen.json.tmp','w') as o:json.dump(snap(),o);o.flush();os.fsync(o.fileno())
    os.replace(P+'/seen.json.tmp',P+'/seen.json')
def same():
    if b:=other(seen()):no('changed since the check was made: '+'; '.join(b))
def mine():
    """what must lie there after this run: what it saw, with its own files over it"""
    return {**seen(),'bridge.py':h(P+'/bridge.new'),**{f:n for f,o,n in plan}}
def fits():
    """this run is the last one that changed something: the way back may start here"""
    if not os.path.exists(W):no('this run has nothing to take back')
    b=other(mine());d=json.loads(open(T).read()) if h(T)!='none' else {}
    b+=[f'{k} is {d.get(k)} in tune.json, not {v}' for k,v in numbers.items() if d.get(k)!=v]
    if b:no('something newer lies there, nothing taken back: '+'; '.join(b))
def back():
    """the way back: looked at first, as a whole; only then something is touched, and "began" says so to forth"""
    if os.path.exists(P+'/began'):os.unlink(P+'/began')
    fits()
    with open(P+'/began','w') as o:o.flush();os.fsync(o.fileno())
    undo()
def cut_off():
    """this run was killed on its way: it wrote files, the last look never said they are live, and the bridge that lies there is the one it found"""
    sys.exit(not(os.path.exists(W) and len(noted())>1 and not os.path.exists(P+'/done') and h(L)==h(WAS)))
def forth():
    """when the way back does not get through: what it took back goes in again; nothing when it took nothing"""
    if not os.path.exists(P+'/began'):return
    os.unlink(P+'/began')
    if os.path.exists(W):no('the way back stopped half way: look at "wrote"')
    os.replace(W+'.undone',W+'.taken');global plan_seen;plan_seen=False;go()
plan_seen=True
def go():
    if os.path.exists(W):no('this folder was used already')
    if plan_seen:same()
    first={}
    for f,o,n in plan:
        if n=='none':no(f'{f} has no new file')
        first[f]=now=h(f'{S}/{f}')      # read once: this very value is looked at, kept, and asked for again at the step (TARS #890, 17:55)
        if now not in(o,n):no(f'{f} is {now} now, not {o}: somebody else changed it')
        if h(f'{P}/new/{f}')!=n:no(f'{P}/new/{f} is not {n}')
        if first[f]!='none':keep(f,first[f])
    was=h(T)
    if numbers:
        if was!='none':keep('tune.json',was)
        d=json.loads(open(T).read()) if was!='none' else {};old={k:d.get(k) for k in numbers};gone=[k for k in numbers if k not in d];d.update(numbers)
    if not os.path.exists(WAS):      # the bridge this run found, whatever the call said: the way back leads to it, and it belongs to the files below
        shutil.copy2(L,WAS+'.tmp');b=h(L)
        if h(WAS+'.tmp')!=b:no(f'the copy of the live bridge is not {b}')
        os.replace(WAS+'.tmp',WAS)
    note('start',first,old if numbers else {},gone if numbers else [])      # from here on things change
    for f,o,n in plan:
        o=first[f]
        if h(f'{S}/{f}')!=o:no(f'{f} is {h(f"{S}/{f}")} now, not {o}: somebody else changed it')
        if o==n:continue      # lies there already: not ours
        write(f'{P}/new/{f}',f,n,o,'file',f,o,n)
        if h(f'{S}/{f}')!=n:no(f'{f} is {h(f"{S}/{f}")} after writing, not {n}')
    if numbers and (gone or old!=numbers):
        open(P+'/tune.json','w').write(json.dumps(d,indent=4)+'\n');n=h(P+'/tune.json')
        if h(T)!=was:no('tune.json was changed by somebody else in this moment')
        write(P+'/tune.json','tune.json',n,was,'tune',was,n,old,gone)
        if h(T)!=n:no('tune.json is not what was written')
    print('files in place:',*(f for f,_,_ in plan),*(['tune.json '+json.dumps(numbers)] if numbers else []))
def undo():
    bad=[];steps=noted();was0=steps[0][1] if steps else {};ours={q[1] for q in steps if q[0]=='file'}
    for q in reversed(steps[1:]):
        try:
            if q[0]=='file':
                _,f,o,n=q;now=h(f'{S}/{f}')
                if now==o:continue
                if now!=n:bad.append(f'{f} is {now}, somebody else wrote it after us: left alone');continue
                if o=='none':os.unlink(f'{S}/{f}')
                elif h(bk(f,o))!=o:bad.append(f'the backup {bk(f,o)} is {h(bk(f,o))}: {f} stays new');continue
                else:write(bk(f,o),f,o,now)
                print(f'{f} put back: {h(f"{S}/{f}")}');bad+=[f'{f} is not {o}']*(h(f'{S}/{f}')!=o)
            else:
                _,o,n,old,gone=q
                if h(T)==o:continue      # noted, but the step was not made
                if h(T)==n and o!='none' and h(bk('tune.json',o))==o:write(bk('tune.json',o),'tune.json',o,n);print('tune.json put back:',h(T));continue
                now=h(T);d=json.loads(open(T).read());his=[k for k in numbers if d.get(k)!=numbers[k]]      # changed by somebody else meanwhile: the rest of it stays his, and so does one of our numbers that he changed
                if len(his)==len(numbers):print('tune.json: none of our numbers stands in it: left as it is');continue
                for k in numbers:
                    if k in his:continue
                    if k in gone:del d[k]
                    else:d[k]=old[k]
                open(P+'/tune.back','w').write(json.dumps(d,indent=4)+'\n');write(P+'/tune.back','tune.json',h(P+'/tune.back'),now);print('tune.json: our numbers taken back, the rest is as it was changed meanwhile',*(['| stays as set by somebody else: '+', '.join(his)] if his else []))
        except SystemExit:bad.append(f'{q[1] if q[0]=="file" else "tune.json"}: see the line above')
        except Exception as x:bad.append(f'{q[1] if q[0]=="file" else "tune.json"}: {type(x).__name__}: {x}')
    bad+=[f'{f} lies there new and "wrote" does not know it' for f,o,n in plan if o!=n and f not in ours and h(f'{S}/{f}')==n and was0.get(f,n)!=n]
    if bad:no('NOT taken back: '+'; '.join(bad))
    if os.path.exists(W):os.replace(W,W+'.undone')
def was():
    """the way back of this run: the hash of the bridge it found, and "nothing" when it wrote no file and found the same bridge (argument 2 = the new one)"""
    wrote=len(noted())>1;b=h(WAS);print(b if wrote or b!=sys.argv[2] else 'nothing')
def before():
    """after the way back: every file and number as this run found it"""
    f=W if os.path.exists(W) else W+'.undone';_,first,old,gone=[json.loads(x) for x in open(f).read().split('\n')[:1]][0];d=json.loads(open(T).read()) if h(T)!='none' else {}
    bad=[f'{k} is {h(f"{S}/{k}")}, not {v}' for k,v in first.items() if h(f'{S}/{k}')!=v]+[f'{k} is {d.get(k)}, not {v}' for k,v in old.items() if k not in gone and d.get(k)!=v]+[f'{k} still stands in tune.json' for k in gone if k in d]
    no('NOT as before: '+'; '.join(bad)) if bad else print('files and numbers as before')
def look():
    d=json.loads(open(T).read()) if h(T)!='none' else {};ok=True
    for f,o,n in plan:print(f'{f} {h(f"{S}/{f}")} (was {o}, wanted {n})');ok&=h(f'{S}/{f}')==n
    if numbers:print('tune.json',{k:d.get(k) for k in numbers},'income_factor',d.get('income_factor'));ok&=all(d.get(k)==v for k,v in numbers.items())
    if ok and sys.argv[1]=='look':      # "look" is asked by bridge_put inside the lock when the new process answers; "show" only shows
        with open(P+'/done','w') as o:o.flush();os.fsync(o.fileno())
    sys.exit(not ok)
try:{'go':go,'undo':undo,'look':look,'show':look,'was':was,'before':before,'seen':see,'same':same,'fits':fits,'back':back,'forth':forth,'cut_off':cut_off,'plan':lambda:[no(f'{f}: {n} is missing in the folder') for f,o,n in plan if h(f'{P}/new/{f}')!=n]}[sys.argv[1]]()
except SystemExit:raise
except Exception as x:no(f'{sys.argv[1]}: {type(x).__name__}: {x}')
E
[ "$(tail -n 1 $P/files.py)" = "except Exception as x:no(f'{sys.argv[1]}: {type(x).__name__}: {x}')" ] && python3 -B -c "compile(open('$P/files.py').read(),'files.py','exec')" && python3 -B $P/files.py plan > /dev/null || stop "$P/files.py is not whole"
python3 -B $P/files.py seen || stop "$P/seen.json could not be written"
# the check: the repository's tools with the tests of DIR; then the files the general reads are made what they will be: the live ones, and the staged ones over them. One that is neither live nor in FILES is taken out, so nothing is tested that will not be there
R=; trap '[ -z "$R" ] || rm -rf "$R"' EXIT   # 80 MB each: on 31 Dec 260 of them lay in /tmp
R=$(mktemp -d) && G=$R/tools/ai-general && mkdir -p $R/mod/source/runtime-qa && cp -r $W/kits-wt/tools $R/ && cp $W/kits-wt/mod/source/runtime-qa/*.cs $R/mod/source/runtime-qa/ && cp $D/*.py $G/ || stop "no folder for the check"
for f in $D/*.json; do [ ! -f $f ] || cp $f $G/ || stop "$f could not be copied for the check"; done
rm -rf $G/skills $G/rulebooks; for d in skills rulebooks; do [ ! -d $S/$d ] || cp -r $S/$d $G/ || stop "the live $d could not be copied for the check"; done
mkdir $R/run && cp $P/bridge.new $R/run/bridge.py || stop "no folder for the check"
for f in $S/*.py; do b=$(basename $f); case $b in bridge*) ;; *) cp $f $R/run/ || stop "$b could not be copied for the check";; esac; done
for f in $P/new/*.py; do [ ! -f $f ] || cp $f $R/run/ || stop "$f could not be copied for the check"; done
named(){ grep -qE "(^|[^a-zA-Z0-9_])((import|from) +${1%.*}([^a-zA-Z0-9_]|$)|['\"/]$1['\"])" $R/run/*.py; }   # the general itself reads a file of this name
for f in $S/*.py $S/*.json; do b=$(basename $f); case $b in bridge*.py|tune.json) continue;; esac; [ -f $f ] && { [ -f $G/$b ] || named $b; } || continue; cp $f $G/ && [ "$(h $G/$b)" = "$(h $f)" ] || stop "$b could not be copied for the check"; done
for f in $G/*.py $G/*.json; do b=$(basename $f); case $b in bridge.py|*_test.py) continue;; esac; [ -f $f ] && [ ! -f $S/$b ] && [ ! -f $P/new/$b ] && named $b || continue; rm $f || stop "$b could not be taken out of the check"; echo "the check runs without $b: it is not live and not in the line"; done
[ -z "$(ls -A $P/new)" ] || cp -r $P/new/. $G/ || stop "the new files could not be copied for the check"
while read f o n; do [ "$(h $G/$f)" = $n ] || stop "the check has $f $(h $G/$f), not $n"; done < $P/files
python3 -B $P/files.py same || stop "the live files changed while the check was made ready"
O=$(python3 -B -c "import json;print(','.join(f for f in {**json.load(open('$P/seen.json')),**dict.fromkeys(l.split()[0] for l in open('$P/files'))} if f.endswith(('.py','.json')) and '/' not in f and f!='bridge.py'))") || stop "$P/seen.json cannot be read"
A=(--want $H --after "python3 -B $P/files.py look" --loads "$O"); F=(--with "python3 -B $P/files.py go" --undo "python3 -B $P/files.py undo"); again=
[ "$(h $S/bridge.py)" = $H ] && python3 -B $P/files.py show > /dev/null && { F=(); again=1; }   # all of it lies there already: only the look, and a start when it is not running
c=0; p=; trap 'c=1; [ -n "$p" ] && kill -TERM $p 2>/dev/null' INT TERM HUP   # bridge_put.py takes back what there is to take back and ends; after the swap it goes on to the end
while [ $c = 0 ]; do
  python3 $PUT $P/bridge.new --expect $X --quiet-min 1 --check "bash $TEST $R" "${A[@]}" ${F[@]+"${F[@]}"} > $R/out 2>&1 & p=$!
  wait $p; r=$?; while kill -0 $p 2>/dev/null; do wait $p; r=$?; done; p=; o=$(cat $R/out)
  [ $r = 1 ] && [ $c = 0 ] && [[ "$o" == *"a match "* ]] && { [ -f $P/wrote.undone ] && mv $P/wrote.undone $P/wrote.before; w=$(python3 -B $P/files.py same) || { echo "$w"; r=1; break; }; sleep 5 & wait $!; r=130; continue; }; echo "$o"; break
done
[ $c = 1 ] && case ${r:-130} in 1) r=130;; 129|143)   # bridge_put.py holds a cancel back while it works; ended by it = before or after the work, and the files say which
  if [ -f $P/done ] && [ "$(h $S/bridge.py)" = $H ]; then r=0; elif [ -f $P/wrote ]; then r=3; else r=130; fi;; esac
echo "--- now: bridge.py $(h $S/bridge.py) (was $X, wanted $H)"; [ $r = 0 ] || python3 -B $P/files.py show
case $r in 0) [ -z "$again" ] && echo "ALL LIVE (looked at inside the lock, $(date +%T))" || echo "ALL LIVE: it was already, this run wrote nothing";; 2) echo "TAKEN BACK: the old one runs with the old files";; 3) echo "LOOK NOW";; *) echo "NOTHING LIVE";; esac
systemctl --user is-active ${BRIDGE_UNIT:-fa-ai-public.service}
# the way back: of this run, or, when this run wrote nothing, of the last one that did, if what it wrote still lies there
Z=$P; w=nothing; if [ $r = 0 ]; then [ -n "$again" ] || w=$(python3 -B $P/files.py was $H)
  [ "$w" != nothing ] || for q in $(ls -td $B/put-*/ 2>/dev/null); do q=${q%/}; [ -f $q/wrote ] && python3 -B $q/files.py fits > /dev/null 2>&1 && { v=$(python3 -B $q/files.py was $H) && [ "$v" != nothing ] && { Z=$q; w=$v; break; }; }; done
  if [ "$w" = nothing ]; then echo "BACK: this run changed no file, and no earlier run is found whose files still lie there as it left them"
  else back="python3 $PUT $Z/bridge.was --want $w --expect $H --quiet-min 1 --with 'python3 -B $Z/files.py back' --undo 'python3 -B $Z/files.py forth' --after 'python3 -B $Z/files.py before'"; echo "BACK: $back"
    [ -n "${BRIDGE_DIR:-}" ] || grep -qF "$Z/bridge.was" ~/.agent-changes.log || echo "$(date -Iseconds) | ${WHO:-ba-codex} | work/ai-server/bridge.py $H ${L:+with $L} ${J:+tune.json $J} (fa-ai-public.service restarted) | $D, by order of Osama through Virgil | revert: $back" >> ~/.agent-changes.log
  fi
fi
echo PUT=$r $(date +%T); exit $r
