#!/usr/bin/env python3
"""After every Broken Arrow update: does the new game code still call every method our DLLs hook?

A hook on a method that the new build compiled into its callers still installs and logs "installed", but never runs. BA 1.5.0 (16 Dec 2026) did
this to MainShopButtonUI.GameUpdate; the plane-sale line and the K/D "+N" were gone for 10 days before a player noticed (Lateralus 26 Dec 2026).
Lateralus 26 Dec 2026 18:0x PST: "we should make it standard to check everything whenever the vanilla game updates, especially in major updates".

  hook_sweep.py sweep --old GAME_DIR DUMP_CS --new GAME_DIR DUMP_CS --package GAMEPLAY.bamod [--package ASSETS.bamod] [--ilspy PATH]
      GAME_DIR holds GameAssembly.dll. DUMP_CS is Il2CppDumper's dump.cs of that build (the dumper must read metadata version 39).
      Counts the direct native callers of every game method in both builds, and reports for each method named in a hook of our source or of a
      third-party DLL in the packages:  gone (the method is not there), dead (had callers, has none), fewer (some call sites were compiled in).
      It also lists hooked methods whose code changed, for a read. Needs pefile and capstone.
      Writes hook-sweep.json. A finding keeps its verdict while its numbers stay the same; a new one has verdict "" and must be filled in by hand.
  hook_sweep.py gate      stops (exit 1) when hook-sweep.json is not for the game build pinned in compatibility.json, or a finding has no verdict.
                          package.py runs it at the start of every build.
Not seen by this check: methods reached only through a table, delegate or interface (no direct caller in either build), changed UI prefabs, and
changed values in the data tables. The update guide lists the checks for those: docs/development/GAME-UPDATE.md."""
import argparse,bisect,collections,difflib,hashlib,json,pathlib,re,struct,subprocess,sys,tempfile,zipfile
HERE=pathlib.Path(__file__).resolve().parent;ROOT=HERE.parents[1];RECORD=HERE/'hook-sweep.json'
PIN=ROOT/'mod/source/UserData/FreedomArrow/compatibility.json'
OWN=('FreedomArrow.Runtime.dll','FABALocalSkirmish.dll','FreedomArrowReplay.dll','FANative.dll','FAModels.dll','FAMusic.dll','FAUnitAnimationPivots.dll')   # read from source

def methods(dump):
    out=collections.defaultdict(list);cls='';rva=None
    for l in open(dump,encoding='utf-8',errors='replace'):
        m=re.match(r'^\S.*?\b(?:class|struct|interface|enum) ([\w.<>`|]+)',l)
        if m and not l.startswith('//'):cls=m[1];continue
        m=re.search(r'// RVA: 0x([0-9A-F]+) ',l)
        if m:rva=int(m[1],16);continue
        if rva is not None and l.startswith('\t') and '(' in l and not l.strip().startswith('['):
            out[(cls,l.split('(')[0].split()[-1])].append(rva);rva=None
    if len(out)<50000:sys.exit(f'{dump}: only {len(out)} methods, not a full dump.cs')
    return out
class Game:
    def __init__(s,folder,dump):
        import pefile
        s.path=pathlib.Path(folder)/'GameAssembly.dll';s.sha=hashlib.sha256(s.path.read_bytes()).hexdigest();s.m=methods(dump);s.pe=pefile.PE(str(s.path),fast_load=True)
        s.starts=sorted({r for v in s.m.values() for r in v});want=set(s.starts);s.calls=collections.Counter();u=struct.Struct('<i').unpack_from
        for sec in s.pe.sections:
            if not sec.Name.startswith((b'il2cpp',b'.text')):continue
            d=sec.get_data();va=sec.VirtualAddress
            for x in re.finditer(b'[\xe8\xe9]',d):   # call rel32, jmp rel32
                i=x.start()
                if i+5<=len(d):
                    t=va+i+5+u(d,i+1)[0]
                    if t in want:s.calls[t]+=1
    def callers(s,k):return sum(s.calls[r] for r in s.m[k])
    def code(s,k):   # instructions with the addresses left out
        import capstone
        md=capstone.Cs(capstone.CS_ARCH_X86,capstone.CS_MODE_64);out=[]
        for r in s.m[k]:
            j=bisect.bisect_right(s.starts,r);n=min((s.starts[j] if j<len(s.starts) else r+4096)-r,12000)
            out+=[i.mnemonic+' '+re.sub(r'0x[0-9a-f]{3,}','#',i.op_str) for i in md.disasm(s.pe.get_data(r,n),r) if i.mnemonic!='int3']
        return out
def sources(packages,ilspy):
    src={}
    for f in subprocess.run(['git','-C',str(ROOT),'ls-files','mod/*.cs','tools/music-player/*.cs','tools/unit-animations/*.cs'],capture_output=True,text=True,check=True).stdout.split('\n'):
        if f and '/third-party/' not in f:src[f]=(ROOT/f).read_text(encoding='utf-8',errors='replace')
    with tempfile.TemporaryDirectory() as t:
        for p in packages:
            with zipfile.ZipFile(p) as z:
                for n in z.namelist():
                    b=n.split('/')[-1]
                    if n.startswith('Mods/') and b.endswith('.dll') and b not in OWN:
                        q=pathlib.Path(t)/b;q.write_bytes(z.read(n));r=subprocess.run([ilspy,str(q)],capture_output=True,text=True)
                        if len(r.stdout)<1000:sys.exit(f'{n}: not decompiled: {r.stderr[-300:]}')
                        src[n]=r.stdout
    return src
def hooked(src,names):   # {(class, method): files}; a file counts when it patches something and names both the class and the method
    by=collections.defaultdict(list);out=collections.defaultdict(set)
    for k in names:by[k[1]].append(k)
    for f,t in src.items():
        t=re.sub(r'(?m)^\s*//.*$','',t)
        if not re.search(r'\bPatch\b|HarmonyPatch|NativeMethodInfoPtr_',t):continue
        ids=set(re.findall(r'\b[A-Za-z_]\w+\b',t))
        for n in set(re.findall(r'"([A-Za-z_]\w*)"',t))|set(re.findall(r'nameof\([\w.]*?(\w+)\)',t))|set(re.findall(r'NativeMethodInfoPtr_([A-Za-z0-9]+)_',t)):
            for k in by.get(n,()):
                if re.split(r'[<`]',k[0].split('.')[-1])[0] in ids:out[k].add(f.split('/')[-1])
    return out
def sweep(a):
    old,new=Game(*a.old),Game(*a.new);h=hooked(sources(a.package,a.ilspy),set(old.m)|set(new.m))
    before={(f['method'],f['kind'],f['before'],f['now']):f['verdict'] for f in json.loads(RECORD.read_text())['findings']} if RECORD.exists() else {}
    rows=[];changed=[]
    for k,files in sorted(h.items()):
        if k not in old.m:continue   # not in the older build: nothing to compare
        o=old.callers(k);n=new.callers(k) if k in new.m else 0;kind='gone' if k not in new.m else 'dead' if o and not n else 'fewer' if n<o else None
        name='.'.join(k)
        if kind:rows.append({'method':name,'kind':kind,'before':o,'now':n,'files':sorted(files),'verdict':before.get((name,kind,o,n),'')})
        elif k in new.m:
            x,y=old.code(k),new.code(k)
            if x!=y:changed.append((round(difflib.SequenceMatcher(None,x,y,autojunk=False).ratio(),2) if len(x)<3000 and len(y)<3000 else 0,name,sorted(files)))
    RECORD.write_text(json.dumps({'game_assembly_sha256':new.sha,'compared_with':old.sha,'hooked_methods':len(h),'findings':rows},indent=1,ensure_ascii=False)+'\n')
    print(f'{len(h)} game methods named in hooks. {len(rows)} findings, {sum(not r["verdict"] for r in rows)} without a verdict -> {RECORD}')
    for r in rows:print(f"  {r['kind']:5} {r['method']} {r['before']} -> {r['now']} {r['files']} {r['verdict'][:90]}")
    print(f'{len(changed)} hooked methods with changed code (1.0 = the same); read the low ones:')
    for c in sorted(changed):print(' ',*c)
def gate():
    pin=json.loads(PIN.read_text())['game_assembly_sha256'];r=json.loads(RECORD.read_text());bad=[]
    if r['game_assembly_sha256']!=pin:bad.append(f"the hook sweep is for game code {r['game_assembly_sha256'][:8]}, but this build is pinned to {pin[:8]}; run tools/game-update/hook_sweep.py sweep (docs/development/GAME-UPDATE.md)")
    bad+=[f"{f['method']} ({f['kind']} {f['before']} -> {f['now']}, {', '.join(f['files'])}) has no verdict in hook-sweep.json" for f in r['findings'] if not f['verdict'].strip()]
    return bad
if __name__=='__main__':
    p=argparse.ArgumentParser();q=p.add_subparsers(dest='c',required=True);q.add_parser('gate');s=q.add_parser('sweep')
    s.add_argument('--old',nargs=2,required=True);s.add_argument('--new',nargs=2,required=True);s.add_argument('--package',action='append',default=[]);s.add_argument('--ilspy',default='ilspycmd')
    a=p.parse_args()
    if a.c=='sweep':sweep(a)
    else:
        b=gate()
        for x in b:print('HOOK SWEEP:',x)
        print('Hook sweep gate:','STOP' if b else 'ok');sys.exit(bool(b))
