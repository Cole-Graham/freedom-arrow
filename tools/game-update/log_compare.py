#!/usr/bin/env python3
"""After a Broken Arrow update: which of our log lines stopped appearing in player logs?
  log_compare.py --before 0.9.13c --after 0.9.14,0.9.14b LOG_FOLDER...      folders of MelonLoader logs (.log, .gz or .zip), sessions that reached a battle only
Prints each FREEDOM_ARROW line start whose share of sessions fell by more than two thirds. A changed text or a player's own deck name also shows up; read
the list. Lateralus 26 Dec 2026: make this standard after every game update (docs/development/GAME-UPDATE.md)."""
import argparse,collections,gzip,io,os,re,zipfile
p=argparse.ArgumentParser();p.add_argument('--before',required=True);p.add_argument('--after',required=True);p.add_argument('folder',nargs='+');a=p.parse_args()
group={v:'before' for v in a.before.split(',')}|{v:'after' for v in a.after.split(',')}
def texts(path):
    b=open(path,'rb').read()
    if b[:2]==b'\x1f\x8b':b=gzip.decompress(b)
    if b[:2]==b'PK':
        z=zipfile.ZipFile(io.BytesIO(b))
        for n in z.namelist():yield z.read(n).decode('utf-8','replace')
    else:yield b.decode('utf-8','replace')
seen=set();n=collections.Counter();count={'before':collections.Counter(),'after':collections.Counter()}
for root in a.folder:
    for d,_,fs in os.walk(root):
        for f in fs:
            try:L=list(texts(os.path.join(d,f)))
            except (OSError,EOFError,zipfile.BadZipFile):continue
            for t in L:
                m=re.search(r'Freedom Arrow v?(\d+\.\d+\.\d+[a-z]?(?:-[a-z]+\.\d+)?)',t);g=group.get(m[1]) if m else None
                if not g or 'battle=True' not in t or hash(t) in seen:continue
                seen.add(hash(t));n[g]+=1
                count[g].update({tag+' '+' '.join(re.findall(r"[A-Za-z']+",re.sub(r'\(.*?\)','',rest))[:2]) for tag,rest in re.findall(r'(FREEDOM_ARROW_[A-Z_0-9]+)([^\r\n]{0,60})',t)})
print(f"battle sessions: {n['before']} before, {n['after']} after")
if n['before'] and n['after']:
    for x,k in sorted(((c/n['before'],k) for k,c in count['before'].items() if c>=5),reverse=True):
        y=count['after'][k]/n['after']
        if y<x/3:print(f'{x:6.1%} -> {y:6.1%} {k}')
