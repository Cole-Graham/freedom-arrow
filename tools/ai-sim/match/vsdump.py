"""vsdump.py OUTDIR SRC(zip|dir): plain dumps of the built FA Skirmish maps for vanilla_ai_points.py"""
import sys,zipfile,tempfile,pathlib,json
sys.path.insert(0,'work/ai-unload-1219/repo/maps/scenarios')
import common as C
out=pathlib.Path(sys.argv[1]);src=sys.argv[2]
def items():
    if src.endswith('.bamod'):
        z=zipfile.ZipFile(src)
        for n in sorted({p.split('/')[-2] for p in z.namelist() if p.endswith('.bascr') and '/[FA] [' in p and 'Skirmish' in p}):
            d=pathlib.Path(tempfile.mkdtemp())/n;d.mkdir()
            for p in z.namelist():
                if p.split('/')[-2:-1]==[n]:(d/p.split('/')[-1]).write_bytes(z.read(p))
            yield n,d
    else:
        for d in sorted(pathlib.Path(src).iterdir()):
            if d.is_dir() and d.name.startswith('[FA] [') and 'Skirmish' in d.name: yield d.name,d
for n,d in items():
    h,nd,o,m=C.read_bascr(d,n);T={x['_uid']:x['_dname'][0] for x in o if x['_type']==3}
    play=next(x for x in o if x['_type']==7 and x['_uid']==h['spz']);p,s,r=play['pos'],play['scale'],play.get('rotate') or dict(X=0,Y=0,Z=0,W=1)
    if min(abs(r['Y']),abs(abs(r['Y'])-1),abs(abs(r['Y'])-.7071))>.01: print(n,'rotated play area',r)
    sw=abs(abs(r['Y'])-.7071)<.01;sx,sz=(s['Z'],s['X']) if sw else (s['X'],s['Z'])
    sp={'A':[],'B':[]}
    for x in o:
        if x['_type']==10: sp[T[x['team']['id']]].append([x['pos']['X'],x['pos']['Y'],x['pos']['Z'],x.get('spawnType2') or [1,4,5]])
    (out/(n+'.json')).write_text(json.dumps(dict(name=n,map=h['map'],play=[p['X']-sx/2,p['X']+sx/2,p['Z']-sz/2,p['Z']+sz/2],spawns=sp,zones=[(x['_uid'],x['_dname'],x['pos']['X'],x['pos']['Z']) for x in o if x['_type']==15])))
    print(f"{n:46}",'A',[q[3] for q in sp['A']],'B',[q[3] for q in sp['B']])
