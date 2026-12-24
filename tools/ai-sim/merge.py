"""Merged game tables (vanilla + the package's constants) for the offline FA Commander buying test. usage: merge.py PKG.bamod VANILLA_DIR OUT"""
import json,sys,zipfile
from pathlib import Path
pkg,van,out=sys.argv[1],Path(sys.argv[2]),Path(sys.argv[3]); out.mkdir(exist_ok=True)
z=zipfile.ZipFile(pkg); pre='UserData/FreedomArrow/constants/'
over={}
for n in z.namelist():
    if n.startswith(pre) and n.endswith('.json'):
        k=n[len(pre):-5].replace('_',''); over[k.lower()]=json.loads(z.read(n))
for f in van.glob('*.json'):
    if f.stem=='discover': continue
    key=f.stem.replace('Json','').lower(); rows=json.loads(f.read_text()); o=over.pop(key,None)
    if o:
        if isinstance(o,dict) and len(o)==1 and isinstance(next(iter(o.values())),dict) and not next(iter(o)).lstrip('-').isdigit(): o=next(iter(o.values()))
        by={r['Id']:r for r in rows}; gone=set()
        for i,p in o.items():
            if not str(i).lstrip('-').isdigit(): continue
            i=int(i)
            if p is None: gone.add(i); continue   # null = the package deletes the row (until 24 Dec 2026 it stayed in: Weapons Squad had 9 men here and 5 in the game)
            if i in by: by[i].update(p)
            else: r={'Id':i,**p}; rows.append(r); by[i]=r
        rows=[r for r in rows if r['Id'] not in gone]
    (out/f.name).write_text(json.dumps(rows,ensure_ascii=False)); print(f.name,len(rows),'patched' if o else '')
print('unused overrides',list(over))
