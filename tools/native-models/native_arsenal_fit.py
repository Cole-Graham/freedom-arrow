"""native_fit.py (runs on Vengeance): the Arsenal texture limit for the native units (Lateralus 20 Dec 2026, #roc: 7x in memory, crunch for
the download). Inputs: the native build inputs ~/ba-native/in/<set> (links to FAModels files) and the set configs (<set>-config.json: the
Armory-only address of a unit holds its Arsenal model; the other address holds the battle model and its lighter levels).
  plan  [--only NAME]   size plan, files copied to out/ and resized, out/list.txt for FACrunch written
  link                  after FACrunch: check out/ and point every in/<set> entry of a changed file at out/<file> (old targets in links.json)
Sheets a battle model draws are never touched. Uses tools/native-models/arsenal_budget.py (tool/)."""
import sys, json, os, shutil, hashlib, struct, time
N = os.path.expanduser('~/ba-native'); T = os.environ.get('FA_FIT_DIR') or N + '/arsenal-fit-1220'; sys.path.insert(0, T + '/tool')
import arsenal_budget as ab
SETS = ['pla', 'pla2', 'usru', 'usru2']; OUT = T + '/out/'; real = [N + '/in/' + s for s in SETS]
# FA_FIT_PLAN_IN: a copy of in/ whose entries point at the ORIGINAL files (a second fit always starts from the originals).
# FA_FIT_REUSE: out folders of earlier runs (a:b); a file there with the wanted size and format is taken as it is.
stages = [(os.environ.get('FA_FIT_PLAN_IN') or N + '/in') + '/' + s for s in SETS] if sys.argv[1] == 'plan' else real
REUSE = [d for d in (os.environ.get('FA_FIT_REUSE') or '').split(':') if d]   # folders of files from earlier runs
def md5(p): return hashlib.md5(open(p, 'rb').read()).hexdigest()
cmd = sys.argv[1]
if cmd == 'plan':
    only = sys.argv[sys.argv.index('--only') + 1] if '--only' in sys.argv else None
    roles = json.load(open(T + '/roles.json')); models = {}; role2 = {}
    for s in SETS:
        units = json.load(open(f'{N}/{s}-config.json'))['units']; base = {u['name']: u for u in units if not u.get('armoryOnly')}
        for n, b in base.items(): models[n + '|' + s] = dict(battle=b['fams'][0], lods=b['fams'][1:]); role2[n + '|' + s] = roles.get(n)
        for u in units:
            if u.get('armoryOnly'): models[u['name'] + '|' + s]['file'] = u['fams'][0]
    rows, sheets = ab.collect(stages, models, role2)
    miss = [r for r in rows if r.get('missing')]; ok = [r for r in rows if not r.get('missing') and r['limit']]
    nolim = [r for r in rows if not r.get('missing') and not r['limit']]
    nofile = sorted({t for r in rows if not r.get('missing') for t in r['area'] if 'c' not in sheets[t]['files']})
    print(f'{len(rows)} Arsenal models of native units; file missing {len(miss)} {[r["fam"] for r in miss][:8]}; no role limit {[(r["unit"], r["role"]) for r in nolim]}')
    print(f'sheets named by a model without a colour file in the inputs: {len(nofile)} {nofile[:6]}')
    if only: rows = [r for r in rows if r['unit'].split('|')[0] == only]; ok = [r for r in ok if r in rows]; assert rows, 'no such unit'
    over = [r for r in ok if ab.weight(r, sheets) > r['limit']]
    target, stuck = ab.plan(rows, sheets, None); resize, crunch = ab.jobs_of(target, sheets)
    rep = []
    for r in sorted(ok, key=lambda r: r['unit']):
        b, n = ab.weight(r, sheets), ab.weight(r, sheets, target)
        rep.append(dict(unit=r['unit'], fam=r['fam'], role=r['role'], before=b, after=n, limit=r['limit']))
        if only or b > r['limit']: print(f"  {r['unit'][:40]:40} {b / 2**20:7.1f} -> {n / 2**20:6.1f} MiB (limit {r['limit'] / 2**20:.1f})" + ('  STILL OVER' if n > r['limit'] else ''))
    print(f'{len(ok)} with a limit, over {len(over)}; memory sum {sum(x["before"] for x in rep) / 2**20:.0f} -> {sum(x["after"] for x in rep) / 2**20:.0f} MiB; '
          f'{len(resize)} to resize, {len(crunch)} to crunch; cannot reach the limit: {stuck}')
    os.makedirs(OUT, exist_ok=True); names = {}
    for p in sorted({j[0] for j in resize} | {c[0] for c in crunch}):
        n = os.path.basename(p); src = os.path.realpath(p); assert n not in names; names[n] = src
        for s in stages:   # the same name in another set must be the same file
            q = os.path.join(s, n)
            if os.path.exists(q) and os.path.realpath(q) != src: assert md5(q) == md5(src), ('differs between sets', n)
    size2 = {os.path.basename(p): (tw, th) for p, tw, th in resize}; fmt2 = {os.path.basename(p): f for p, f in crunch}; reused = 0
    for n, src in names.items():   # a file an earlier run made from the same original with the same size and format is taken as it is
        if os.path.exists(OUT + n): continue
        want = tuple(size2.get(n, ab.hdr(src)[:2])) + (fmt2.get(n),); take = src
        for d in REUSE:
            if os.path.exists(d + '/' + n) and tuple(ab.hdr(d + '/' + n)[:3]) == want: take = d + '/' + n; reused += 1; break
        shutil.copyfile(take, OUT + n + '.tmp'); os.replace(OUT + n + '.tmp', OUT + n)
    print('taken from the earlier run as they are:', reused, 'of', len(names))
    before = sum(os.path.getsize(v) for v in names.values())
    from multiprocessing import Pool
    todo = [(OUT + os.path.basename(p), tw, th) for p, tw, th in resize if ab.hdr(OUT + os.path.basename(p))[:2] != (tw, th)]; assert all(ab.hdr(j[0])[2] in (25, 27) for j in todo)
    import multiprocessing
    with multiprocessing.get_context("fork").Pool(10) as pool: res = pool.map(ab._resize, todo, chunksize=1)
    open(OUT + 'list.txt', 'w').write(''.join(f'{os.path.basename(p)}\t{f}\t{"n" if p.endswith("_n.fat") else "x"}\n' for p, f in crunch))
    json.dump(dict(report=rep, sources=names, resize=[(os.path.basename(p), tw, th) for p, tw, th in resize], crunch=[(os.path.basename(p), f) for p, f in crunch],
                   missing=[r['fam'] for r in miss], nofile=nofile, only=only), open(T + '/plan.json', 'w'), indent=0)
    print(f'{len(names)} files, {before / 2**20:.0f} MiB as they are; resized now {len(res)}; out/list.txt {len(crunch)} lines')
elif cmd == 'link':
    pl = json.load(open(T + '/plan.json')); want = dict(pl['crunch']); size = {n: (w, h) for n, w, h in pl['resize']}; bad = []
    for n, src in pl['sources'].items():
        w, h, fmt, mips, lin, nb = ab.hdr(OUT + n); ow, oh = ab.hdr(src)[:2]
        if os.path.getsize(OUT + n) != 28 + nb or fmt != want.get(n, fmt) or (w, h) != size.get(n, (ow, oh)): bad.append(n)
    assert not bad, ('not as planned', bad[:8])
    L = json.load(open(T + '/links.json')) if os.path.exists(T + '/links.json') else {}; k = 0
    for s in real:
        for n in pl['sources']:
            q = os.path.join(s, n)
            if not os.path.lexists(q): continue
            if os.path.islink(q):
                if os.readlink(q) == OUT + n: continue
                L.setdefault(q, os.readlink(q)); os.unlink(q)
            else:
                d = T + '/replaced/' + os.path.basename(s); os.makedirs(d, exist_ok=True); L.setdefault(q, 'FILE:' + d + '/' + n); os.replace(q, d + '/' + n)
            os.symlink(OUT + n, q); k += 1
    json.dump(L, open(T + '/links.json', 'w'), indent=0)
    print(f'{k} input entries now point at out/; {len(L)} old targets in links.json; out/ {sum(os.path.getsize(OUT + n) for n in pl["sources"]) / 2**20:.0f} MiB')
