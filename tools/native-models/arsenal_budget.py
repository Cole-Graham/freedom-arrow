"""arsenal_budget.py: Arsenal texture limit, counted in memory.

Lateralus 20 Dec 2026 (#roc): 12:25 "I'm setting a hard limit of 4x vanilla budget for arsenal, cut them all down to that"; 12:54 "we should
definitely be doing both (crunch-compression for the download, but still set limits based on in-memory size)"; 13:12, on the ZTZ-99B2 bolt
test (6144 px DXT1 whole-tank sheet, model 6.8x: "the first size I'd call fairly sharp"): "Lets go with this as the in-memory limit (7x) but I
still want crunch-compression for the download".

Rule (arsenal-budget.json): the textures an Arsenal model draws (the colour, _n and _mask .fat file of every sheet its .fam names, default
skin) may take at most FACTOR x the vanilla texture median of the unit's Role in memory. A .fat file is the graphics card's own format, so
its size is its size in memory. The medians are the ones the battle budget uses (15 Nov 2026 audit of the vanilla units: MBT 7.3 MiB,
IFV 10.7 MiB, ...). A vanilla unit draws the same textures in the Arsenal and in battle.

  audit  STAGE...            every Arsenal model of the stages against the limit (reads files only)
  fit    STAGE... [--scope frozen|all] [--apply]
                             cut the models over the limit. Without --apply it prints the plan only.

How a model over the limit is cut (the recipe of the bolt test, work/arsenal-4x-1220/knee):
  1. Vanilla's proportions: the normal map and the mask of a sheet go to half the colour sheet's size (the vanilla add-on armour sheets are
     1024 colour with 512 normal and mask). A half-size sheet is the file's own next mip level: no re-encoding.
  2. An opaque colour sheet becomes DXT1 (BC1): half the memory per pixel of BC7, the format vanilla hull sheets unpack to. A colour sheet
     that uses its alpha (cut-outs, decals) stays BC7.
  3. Still over: the sheet with the most colour pixels per square metre of surface it covers goes one size down (8192, 6144, 4096, 3072,
     2048, 1536, 1024, 768, 512, 384, 256), its normal and mask follow at half. Repeat. No colour sheet goes below 256 px.
  4. A cut sheet goes one size up again where the model still stays within the limit, least detailed sheet first.
A sheet shared by several models is cut once, for the model that needs it most. Sheets a battle model also draws are not cut here (battle
bundles would change); the model is then reported if it cannot reach the limit. Paint scheme sheets (<sheet>@<Scheme>) follow their sheet.
The originals of every changed file are kept in --backup (default work/arsenal-4x-1220/orig/<stage folder name>/). Always fit from the
originals: put them back before a fit with another factor.

scope frozen = the units tools/native-models/famodels-frozen.json lists (drawn by FAModels: their files ship as they are in the stage).
A native unit's Arsenal model is a bundle built on Vengeance from the same files: cut those with --scope all together with a rebuild of the
native sets (model_step stops a model build when a native unit's files differ from the set's stamp).
package.py runs gate() in every model build: a FAModels-drawn Arsenal model over the limit stops the build. It skips the models listed under
native_pending in arsenal-budget.json (files a native unit also uses), until the native sets are built from cut files.
Crunch (download size) is a step of the native bundle build, not of this tool: FAModels reads .fat files as raw graphics-card data."""
import json, os, sys, struct, glob, shutil, zipfile
from pathlib import Path

HERE = Path(__file__).resolve().parent
RULE = json.loads((HERE / 'arsenal-budget.json').read_text())
FACTOR = RULE['factor']; ROLE_MIB = {int(k): v for k, v in RULE['role_mib'].items()}
DXT1_COLOUR = RULE.get('opaque_colour_format') == 'DXT1'
W = '/home/sam/tars/work/ba-dev/replicas/codex/work/'
MIN = 256          # smallest colour sheet the fit leaves
LADDER = [256, 384, 512, 768, 1024, 1536, 2048, 3072, 4096, 6144, 8192]   # colour sheet widths the fit steps through (full mip chains)
MIN_NM = 256       # normal maps and masks at or below this size stay as they are
BPB = {10: 8, 12: 16, 25: 16, 27: 16}   # bytes per 4x4 block: DXT1, DXT5, BC7, BC5


def parse_fam(d):
    """[(tex, area m2)] of a .fam (bytes): texture name and surface area of every sub-mesh."""
    assert d[:4] == b'FAM1'; o = 4; out = []
    def i32():
        nonlocal o; v = struct.unpack_from('<i', d, o)[0]; o += 4; return v
    def s():
        nonlocal o; n = i32(); v = d[o:o + n].decode(); o += n; return v
    for _ in range(i32()):
        s()
        for _ in range(i32()):
            tex = s(); o += 16; nv = i32(); pos = struct.unpack_from('<%df' % (3 * nv), d, o); o += 4 * 8 * nv
            ni = i32(); idx = struct.unpack_from('<%di' % ni, d, o); o += 4 * ni; a = 0.0
            for k in range(0, ni, 3):
                p, q, r = (pos[3 * idx[k + j]:3 * idx[k + j] + 3] for j in range(3))
                u = (q[0] - p[0], q[1] - p[1], q[2] - p[2]); v = (r[0] - p[0], r[1] - p[1], r[2] - p[2])
                c = (u[1] * v[2] - u[2] * v[1], u[2] * v[0] - u[0] * v[2], u[0] * v[1] - u[1] * v[0])
                a += 0.5 * (c[0] * c[0] + c[1] * c[1] + c[2] * c[2]) ** 0.5
            out.append((tex, a))
    assert o == len(d); return out


def hdr(p):
    b = open(p, 'rb').read(28); assert b[:4] == b'FAT1', p; return struct.unpack('<6i', b[4:28])   # w, h, fmt, mips, linear, bytes


def levels(w, h, mips, bpb=16): return [((max(1, w >> L) + 3) // 4) * ((max(1, h >> L) + 3) // 4) * bpb for L in range(mips)]


def chain(w, h, bpb=16):
    """Bytes of a newly written w x h .fat (mip levels as conv.py writes them)."""
    n = 28
    while True:
        n += ((w + 3) // 4) * ((h + 3) // 4) * bpb; nw, nh = w // 2, h // 2
        if min(nw, nh) < 4 or nw % 4 or nh % 4: return n
        w, h = nw, nh


def drop_for(w, h, mips, tw, th):
    """Mip levels to drop to get tw x th exactly, or None (then the file is resized)."""
    for d in range(1, mips):
        if (w >> d, h >> d) == (tw, th) and tw % 4 == 0 and th % 4 == 0: return d
    return None


def size_after(f, tw, th, tf):
    w, h, fmt, mips, lin, n = f['hdr']
    if (tw, th, tf) == (w, h, fmt): return f['size']
    d = drop_for(w, h, mips, tw, th) if tf == fmt else None
    return 28 + sum(levels(w, h, mips, BPB[fmt])[d:]) if d else chain(tw, th, BPB[tf])


def _decode(b, w, h, fmt, level=0):
    """RGBA image of one mip level of a .fat (rows bottom-first, as stored)."""
    import texture2ddecoder
    from PIL import Image
    lv = levels(w, h, level + 1, BPB[fmt]); data = b[28 + sum(lv[:level]):28 + sum(lv)]; lw, lh = max(1, w >> level), max(1, h >> level)
    px = {25: texture2ddecoder.decode_bc7, 27: texture2ddecoder.decode_bc5, 10: texture2ddecoder.decode_bc1, 12: texture2ddecoder.decode_bc3}[fmt](data, lw, lh)
    return Image.frombytes('RGBA', (lw, lh), px, 'raw', 'BGRA')


_opaque = {}
def opaque(p):
    """True when a colour sheet does not use its alpha (read from a small mip level; 250 of 255 or more everywhere)."""
    if p not in _opaque:
        b = open(p, 'rb').read(); w, h, fmt, mips, lin, n = struct.unpack('<6i', b[4:28])
        _opaque[p] = fmt == 10 or (fmt == 25 and _decode(b, w, h, fmt, min(mips - 1, 3)).getchannel('A').getextrema()[0] >= 250)
    return _opaque[p]


def roles_from(package=None, vanilla=None):
    """Unit Name -> Role from a gameplay package's units.json over the vanilla Units table."""
    if package is None:
        c = sorted(glob.glob(W + 'pla-hotfix39-worktree/releases/0.6/out/local-*/FreedomArrow-[0-9]*.bamod'), key=os.path.getmtime)
        c = [x for x in c if 'complete' not in x and 'Assets' not in x]; package = c[-1]
    if vanilla is None: vanilla = sorted(glob.glob(W + 'build-inputs/vanilla-2*/*/Units.json'))[-1]
    rows = {int(u['Id']): dict(u) for u in json.load(open(vanilla))}
    with zipfile.ZipFile(package) as z:
        for k, o in json.loads(z.read('UserData/FreedomArrow/constants/units.json')).items():
            if isinstance(o, dict): rows.setdefault(int(k), {}).update(o)
    return {u['Name']: u.get('Role') for u in rows.values() if u.get('Name')}, package


def collect(stages, models, role_of):
    """models: {unit: models.json entry}. Returns (rows, sheets): one row per Arsenal .fam, and every sheet file with its header."""
    def find(n):
        for s in stages:
            p = os.path.join(s, n)
            if os.path.exists(p): return p
    fams = {}
    def tex(n):
        if n not in fams:
            p = find(n); fams[n] = None
            if p:
                a = {}
                for t, ar in parse_fam(open(p, 'rb').read()):
                    if t: a[t[:-4]] = a.get(t[:-4], 0) + ar
                fams[n] = a
        return fams[n]
    battle = set(); rows = []; sheets = {}
    for u, e in models.items():
        for v in [e] + e.get('variants', []):
            for f in [v.get('battle')] + v.get('lods', []):
                if f and tex(f): battle |= set(tex(f))
    for u, e in models.items():
        for v in [e] + e.get('variants', []):
            f = v.get('file')
            if not f or any(r['fam'] == f for r in rows): continue
            a = tex(f)
            if a is None: rows.append(dict(unit=u, fam=f, missing=True)); continue
            for t in a:
                if t in sheets: continue
                fs = {}
                for k, suf in (('c', ''), ('n', '_n'), ('m', '_mask')):
                    p = find(t + suf + '.fat')
                    if p: fs[k] = dict(path=p, hdr=hdr(p), size=os.path.getsize(p))
                fs['extra'] = []   # paint scheme sheets: <sheet>@<Scheme>[_n|_mask].fat
                for s in stages:
                    for p in glob.glob(os.path.join(glob.escape(s), glob.escape(t) + '@*.fat')):
                        k = 'n' if p.endswith('_n.fat') else 'm' if p.endswith('_mask.fat') else 'c'
                        fs['extra'].append(dict(path=p, hdr=hdr(p), size=os.path.getsize(p), kind=k))
                sheets[t] = dict(files=fs, battle=t in battle)
            role = role_of.get(u); mib = ROLE_MIB.get(role)
            rows.append(dict(unit=u, option=(v.get('options') or [''])[0] if v is not e else '', fam=f, role=role,
                             limit=None if mib is None else int(FACTOR * mib * 2 ** 20), area=a))
    return rows, sheets


def weight(row, sheets, target=None):
    n = 0
    for t in row['area']:
        fs = sheets[t]['files']
        for k in 'cnm':
            if k in fs: n += size_after(fs[k], *(target or {}).get((t, k), fs[k]['hdr'][:3]))
    return n


def plan(rows, sheets, scope=None):
    """target {(sheet, kind): (w, h, format)} that brings every model in scope under its limit; plus the models that cannot reach it."""
    target = {}; stuck = []
    def cur(t, k): return target.get((t, k), sheets[t]['files'][k]['hdr'][:3])
    def set_nm(t):
        fs = sheets[t]['files']
        if 'c' not in fs: return
        cw, ch, _ = cur(t, 'c')
        for k in 'nm':
            if k not in fs: continue
            w, h, f = cur(t, k); tw = max(cw // 2 // 4 * 4, min(w, MIN_NM)); th = max(ch // 2 // 4 * 4, min(h, MIN_NM))
            if tw < w or th < h: target[(t, k)] = (min(w, tw), min(h, th), f)
    def step(t, nw):
        w0, h0 = sheets[t]['files']['c']['hdr'][:2]; target[(t, 'c')] = (nw, max(4, round(nw * h0 / w0 / 4) * 4), cur(t, 'c')[2])
        for k in 'nm': target.pop((t, k), None)
        set_nm(t)
    todo = [r for r in rows if not r.get('missing') and r['limit'] and (scope is None or r['unit'] in scope)]
    for r in sorted(todo, key=lambda r: -weight(r, sheets) / r['limit']):
        if weight(r, sheets, target) <= r['limit']: continue
        free = [t for t in r['area'] if not sheets[t]['battle'] and 'c' in sheets[t]['files']]
        for t in free:
            set_nm(t)
            if DXT1_COLOUR and cur(t, 'c')[2] == 25 and opaque(sheets[t]['files']['c']['path']): target[(t, 'c')] = cur(t, 'c')[:2] + (10,)
        while weight(r, sheets, target) > r['limit']:
            c = [t for t in free if r['area'][t] > 0 and cur(t, 'c')[0] > MIN]
            if not c: stuck.append(r['fam']); break
            t = max(c, key=lambda t: cur(t, 'c')[0] * cur(t, 'c')[1] / r['area'][t])
            step(t, max(x for x in LADDER if x < cur(t, 'c')[0]))
    # Give back what the last steps took too much: a cut sheet goes one size up again when every model that draws it stays within its limit.
    users = {}
    for r in todo:
        for t in r['area']: users.setdefault(t, []).append(r)
    grew = True
    while grew:
        grew = False
        for t in sorted({t for t, k in target if k == 'c'}, key=lambda t: cur(t, 'c')[0] * cur(t, 'c')[1] / max(1e-9, max(r['area'][t] for r in users[t]))):
            w0 = sheets[t]['files']['c']['hdr'][0]; up = [x for x in LADDER + [w0] if cur(t, 'c')[0] < x <= w0]
            if not up: continue
            old = {k: target.get((t, k)) for k in 'cnm'}; step(t, min(up))
            if all(weight(r, sheets, target) <= r['limit'] for r in users[t]): grew = True
            else:
                for k, v in old.items():
                    if v is None: target.pop((t, k), None)
                    else: target[(t, k)] = v
    return target, stuck


def _resize(job):
    """(path, tw, th, tf): write the file at tw x th in format tf. Half sizes in the same format are the file's own mip levels; anything
    else is decoded, resized and encoded."""
    p, tw, th, tf = job; b = open(p, 'rb').read(); w, h, fmt, mips, lin, n = struct.unpack('<6i', b[4:28]); assert len(b) == 28 + n, p
    d = drop_for(w, h, mips, tw, th) if tf == fmt else None
    if d:
        lv = levels(w, h, mips, BPB[fmt]); assert sum(lv) == n, p; data = b[28 + sum(lv[:d]):]
        out = b'FAT1' + struct.pack('<6i', tw, th, fmt, mips - d, lin, len(data)) + data
    else:
        import numpy as np, etcpak
        from PIL import Image
        assert fmt in (10, 25, 27) and tf in (10, 25, 27) and (tf == 27) == (fmt == 27), (p, fmt, tf); im = _decode(b, w, h, fmt)
        if fmt == 27:   # BC5 holds x and y: z rebuilt before the resize, or every tilt gets weaker
            a = np.asarray(im).astype(np.float32) / 255; x, y = a[..., 0] * 2 - 1, a[..., 1] * 2 - 1; z = np.sqrt(np.clip(1 - x * x - y * y, 0, 1))
            im = Image.fromarray((np.dstack([a[..., 0], a[..., 1], z * 0.5 + 0.5, np.ones_like(z)]) * 255).round().astype(np.uint8), 'RGBA')
        lvl = im if (tw, th) == (w, h) else im.resize((tw, th), Image.LANCZOS); P = etcpak.BC7CompressBlockParams(); data = []; m = 0
        while True:
            q = lvl
            if tf == 27:
                v = np.asarray(lvl, np.float32) / 127.5 - 1; l = np.linalg.norm(v[..., :3], axis=-1, keepdims=True); l[l == 0] = 1; v[..., :3] /= l
                q = Image.fromarray(np.clip((v + 1) * 127.5, 0, 255).astype(np.uint8), 'RGBA')
            data.append(etcpak.compress_bc5(q.tobytes(), lvl.width, lvl.height) if tf == 27 else
                        etcpak.compress_bc1(q.tobytes(), lvl.width, lvl.height) if tf == 10 else etcpak.compress_bc7(q.tobytes(), lvl.width, lvl.height, P)); m += 1
            nw, nh = lvl.width // 2, lvl.height // 2
            if min(nw, nh) < 4 or nw % 4 or nh % 4: break
            lvl = lvl.resize((nw, nh), Image.LANCZOS)
        data = b''.join(data); out = b'FAT1' + struct.pack('<6i', tw, th, tf, m, lin, len(data)) + data
    open(p + '.tmp', 'wb').write(out); os.replace(p + '.tmp', p); return p, len(b), len(out)


def jobs_of(target, sheets):
    jobs = []
    for (t, k), (tw, th, tf) in sorted(target.items()):
        fs = sheets[t]['files']; w, h, f = fs[k]['hdr'][:3]
        if (tw, th, tf) != (w, h, f): jobs.append((fs[k]['path'], tw, th, tf))
        for x in fs['extra']:
            if x['kind'] != k or x['hdr'][:2] != (w, h): continue
            xf = tf if (x['hdr'][2] == f and (tf != 10 or opaque(x['path']))) else x['hdr'][2]
            if (tw, th, xf) != x['hdr'][:3]: jobs.append((x['path'], tw, th, xf))
    return jobs


def gate(models, read, size, role_of):
    """package.py: every Arsenal model left in models.json (drawn by FAModels) against the limit. read(name) -> bytes or None,
    size(name) -> file size or None, for files under UserData/FAModels. Returns the problems."""
    problems = []; done = set()
    for u, e in models.items():
        if not isinstance(e, dict): continue
        for v in [e] + e.get('variants', []):
            f = v.get('file')
            if not f or f in done or f in RULE.get('native_pending', {}): continue
            done.add(f); d = read(f); mib = ROLE_MIB.get(role_of.get(u))
            if d is None or mib is None: continue
            n = sum(size(t[:-4] + s + '.fat') or 0 for t in {t for t, _ in parse_fam(d) if t} for s in ('', '_n', '_mask'))
            if n > FACTOR * mib * 2 ** 20:
                problems.append(f'{u} ({f}): Arsenal textures {n / 2 ** 20:.1f} MiB, limit {FACTOR * mib:.1f} MiB ({FACTOR} x {mib} for role '
                                f'{role_of.get(u)}) - run tools/native-models/arsenal_budget.py fit')
    return problems


def main():
    a = sys.argv[1:]; cmd = a[0]; apply = '--apply' in a; scope = a[a.index('--scope') + 1] if '--scope' in a else 'frozen'
    backup = a[a.index('--backup') + 1] if '--backup' in a else W + 'arsenal-4x-1220/orig'
    skip = set(); [skip.update((i, i + 1)) for i, x in enumerate(a) if x in ('--scope', '--backup')]
    stages = [os.path.abspath(x) for i, x in enumerate(a[1:], 1) if not x.startswith('--') and i not in skip]
    models = {}
    for s in stages:
        for p in (os.path.join(s, 'models.json'), os.path.join(s, '../../roc-models.json')):
            if os.path.exists(p): models.update({k: v for k, v in json.load(open(p)).items() if isinstance(v, dict)})
    role_of, pkg = roles_from(); rows, sheets = collect(stages, models, role_of)
    ok = [r for r in rows if not r.get('missing') and r['limit']]
    print(f'{len(rows)} Arsenal models; roles from {os.path.basename(pkg)}; limit {FACTOR} x the vanilla role median')
    over = [r for r in ok if weight(r, sheets) > r['limit']]
    print(f'  with a role limit {len(ok)}, over the limit {len(over)}, no role or median {sum(1 for r in rows if not r.get("missing") and not r["limit"])}, '
          f'file not in these stages {sum(1 for r in rows if r.get("missing"))}')
    if cmd == 'audit':
        for r in sorted(ok, key=lambda r: -weight(r, sheets) / r['limit']):
            w = weight(r, sheets); print(f"  {r['unit'][:34]:34} {r['fam'][:30]:30} role {r['role']:>3} {w / 2 ** 20:7.1f} MiB {FACTOR * w / r['limit']:5.1f}x")
        for r in rows:
            if not r.get('missing') and not r['limit']: print('  NO LIMIT', r['unit'], r['fam'], 'role', r['role'])
        return
    sc = None if scope == 'all' else set(json.loads((HERE / 'famodels-frozen.json').read_text())['units'])
    target, stuck = plan(rows, sheets, sc); jobs = jobs_of(target, sheets)
    for r in sorted(ok, key=lambda r: r['unit']):
        if sc is not None and r['unit'] not in sc: continue
        b, n = weight(r, sheets), weight(r, sheets, target)
        if b != n or n > r['limit']:
            big = max((t for t in r['area'] if 'c' in sheets[t]['files']), key=lambda t: sheets[t]['files']['c']['size'])
            print(f"  {r['unit'][:28]:28} {r['fam'][:26]:26} {b / 2 ** 20:7.1f} -> {n / 2 ** 20:6.1f} MiB (limit {r['limit'] / 2 ** 20:.1f}); largest sheet "
                  f"{sheets[big]['files']['c']['hdr'][0]} -> {target.get((big, 'c'), sheets[big]['files']['c']['hdr'][:3])[0]}" + ('  STILL OVER' if n > r['limit'] else ''))
    also = sorted({r['unit'] for r in ok if (sc is not None and r['unit'] not in sc) and weight(r, sheets) != weight(r, sheets, target)})
    if also: print('  other models that share a changed sheet:', also)
    before = sum(os.path.getsize(j[0]) for j in jobs)
    print(f'  {len(jobs)} files to change ({sum(1 for j in jobs if j[3] == 10)} to DXT1), {before / 2 ** 20:.1f} MiB now; cannot reach the limit: {stuck}')
    if not apply: return
    for j in jobs:
        p = j[0]; d = os.path.join(backup, os.path.basename(os.path.dirname(os.path.dirname(os.path.dirname(p)))) or 'stage'); os.makedirs(d, exist_ok=True)
        if not os.path.exists(os.path.join(d, os.path.basename(p))): shutil.copy2(p, d)
    from multiprocessing import Pool
    with Pool(4) as pool: res = pool.map(_resize, jobs, chunksize=1)
    print(f'  written {len(res)} files: {sum(x[1] for x in res) / 2 ** 20:.1f} -> {sum(x[2] for x in res) / 2 ** 20:.1f} MiB; originals in {backup}')
    rows2, sheets2 = collect(stages, models, role_of)
    bad = [r['fam'] for r in rows2 if not r.get('missing') and r['limit'] and (sc is None or r['unit'] in sc) and weight(r, sheets2) > r['limit']]
    print('  read back: over the limit in scope:', bad)
    if bad and set(bad) - set(stuck): raise SystemExit('fit did not reach the limit')


if __name__ == '__main__': main()
