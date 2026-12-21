"""arsenal_budget.py: Arsenal texture limit, counted in memory, and crunch for the download.

Lateralus 20 Dec 2026 (#roc): 12:25 "I'm setting a hard limit of 4x vanilla budget for arsenal, cut them all down to that"; 12:54 "we should
definitely be doing both (crunch-compression for the download, but still set limits based on in-memory size)"; 13:12, on the ZTZ-99B2 bolt
test (6144 px DXT1 whole-tank sheet, model 6.8x: "the first size I'd call fairly sharp"): "Lets go with this as the in-memory limit (7x) but I
still want crunch-compression for the download".

Rule (arsenal-budget.json): the textures an Arsenal model draws (the colour, _n and _mask .fat file of every sheet its .fam names, default
skin) may take at most FACTOR x the vanilla texture median of the unit's Role in memory. Memory is read from the file header (size, format,
mip levels): a crunched file is small on disk and unpacks to DXT1 or DXT5 in memory. The medians are the ones the battle budget uses
(15 Nov 2026 audit of the vanilla units: MBT 7.3 MiB, IFV 10.7 MiB, ...). A vanilla unit draws the same textures in the Arsenal and in battle.

  audit  STAGE...            every Arsenal model of the stages against the limit (reads files only)
  fit    STAGE... [--scope frozen|all] [--apply] [--crunch-list FILE]
                             size the models over the limit and list every Arsenal file to crunch. Without --apply it prints the plan only.

Arsenal sheets end as crunched files, the formats vanilla uses: opaque colour DXT1 (half the memory per pixel of BC7), colour that uses its
alpha, masks and normal maps DXT5 (normal maps with x in alpha and y in green, as the game's own). The memory is counted in those formats.
How a model over the limit is sized (the recipe of the bolt test, work/arsenal-4x-1220/knee):
  1. Masks first, and only as far as the limit needs it: one size down, then to half the colour sheet's size (the vanilla add-on armour
     sheets are 1024 colour with a 512 mask); one sheet at a time, the sheet with the most pixels per square metre first.
  2. Still over: the sheet with the most colour pixels per square metre of surface it covers goes one size down (8192, 6144, 4096, 3072,
     2048, 1536, 1024, 768, 512, 384, 256): colour and normal map together, the mask at half. Repeat. No colour sheet goes below 256 px.
     The normal map is never cut before the colour sheet: it holds the bolts, panel lines and anti-slip surfaces.
  3. A cut sheet goes one size up again where the model still stays within the limit, least detailed sheet first.
A sheet shared by several models is cut once, for the model that needs it most. Sheets a battle model also draws are not touched (battle
bundles would change). Paint scheme sheets (<sheet>@<Scheme>) follow their sheet.
Every skin follows the limit (Lateralus 20 Dec 2026 16:0x: "all skins should follow the new standards"): a paint scheme sheet has at most the
size of its default sheet and is crunched when that sheet is. scheme_gate() checks it in every model build.
fit --apply resizes (half sizes are the file's own mip levels; other sizes are decoded, resized and encoded in the file's format) and writes
the crunch list. Crunching is done by Unity's own compressor on Vengeance (Editor/FACrunch.cs, crunch.sh): the .fat file then holds the
crunched bytes with TextureFormat DXT1Crunched (28) or DXT5Crunched (29). FAModels and the native builder load them with the same
LoadRawTextureData call as before.
The originals of every changed file are kept in --backup (default work/arsenal-4x-1220/orig/<stage folder name>/). Always fit from the
originals: put them back before another fit.

scope frozen = the units tools/native-models/famodels-frozen.json lists (drawn by FAModels: their files ship as they are in the stage).
A native unit's Arsenal model is a bundle built on Vengeance from the same files: fit those with --scope all together with a rebuild of the
native sets (model_step stops a model build when a native unit's files differ from the set's stamp).
package.py runs gate() in every model build: a FAModels-drawn Arsenal model over the limit stops the build. It skips the models listed under
native_pending in arsenal-budget.json (files a native unit also uses), until the native sets are built from cut files."""
import json, os, sys, struct, glob, shutil, zipfile
from pathlib import Path

HERE = Path(__file__).resolve().parent
RULE = json.loads((HERE / 'arsenal-budget.json').read_text())
FACTOR = RULE['factor']; ROLE_MIB = {int(k): v for k, v in RULE['role_mib'].items()}
CRUNCH = bool(RULE.get('crunch_quality'))
W = '/home/sam/tars/work/ba-dev/replicas/codex/work/'
MIN = 256          # smallest colour sheet the fit leaves
LADDER = [256, 384, 512, 768, 1024, 1536, 2048, 3072, 4096, 6144, 8192]   # colour sheet widths the fit steps through (full mip chains)
MIN_NM = 256       # normal maps and masks at or below this size stay as they are
BPB = {10: 8, 12: 16, 25: 16, 27: 16, 28: 8, 29: 16}   # bytes per 4x4 block in memory: DXT1, DXT5, BC7, BC5, DXT1Crunched, DXT5Crunched
CRUNCHED = (28, 29)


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


def unpack_hdr(b): assert b[:4] == b'FAT1'; return struct.unpack('<6i', b[4:28])   # w, h, fmt, mips, linear, bytes
def hdr(p): return unpack_hdr(open(p, 'rb').read(28))
def levels(w, h, mips, bpb=16): return [((max(1, w >> L) + 3) // 4) * ((max(1, h >> L) + 3) // 4) * bpb for L in range(mips)]
def memory(h): return sum(levels(h[0], h[1], h[3], BPB[h[2]]))   # bytes in memory of a .fat, from its header


def mips_written(w, h):
    """Mip levels of a newly written w x h .fat (as conv.py writes them)."""
    n = 1
    while True:
        nw, nh = w // 2, h // 2
        if min(nw, nh) < 4 or nw % 4 or nh % 4: return n
        w, h = nw, nh; n += 1


def full_mips(w, h):
    n = 1
    while max(w, h) > 1: w, h = max(1, w // 2), max(1, h // 2); n += 1
    return n


def drop_for(w, h, mips, tw, th):
    """Mip levels to drop to get tw x th exactly, or None (then the file is resized)."""
    for d in range(1, mips):
        if (w >> d, h >> d) == (tw, th) and tw % 4 == 0 and th % 4 == 0: return d
    return None


def mem_after(f, tw, th, tf):
    """Memory of a file once it is tw x th in format tf."""
    w, h, fmt, mips, lin, n = f['hdr']
    if (tw, th, tf) == (w, h, fmt): return memory(f['hdr'])
    if tf in CRUNCHED: return sum(levels(tw, th, full_mips(tw, th), BPB[tf]))   # Unity's compressor writes every mip level
    d = drop_for(w, h, mips, tw, th) if tf == fmt else None
    return sum(levels(w, h, mips, BPB[fmt])[d:]) if d else sum(levels(tw, th, mips_written(tw, th), BPB[tf]))


def _decode(b, w, h, fmt, level=0):
    """RGBA image of one mip level of a .fat (rows bottom-first, as stored). Crunched files: level 0 only."""
    import texture2ddecoder as T
    from PIL import Image
    if fmt in CRUNCHED:
        assert level == 0; d = T.unpack_unity_crunch(b[28:]); px = (T.decode_bc1 if fmt == 28 else T.decode_bc3)(d[:((w + 3) // 4) * ((h + 3) // 4) * BPB[fmt]], w, h)
        return Image.frombytes('RGBA', (w, h), px, 'raw', 'BGRA')
    lv = levels(w, h, level + 1, BPB[fmt]); data = b[28 + sum(lv[:level]):28 + sum(lv)]; lw, lh = max(1, w >> level), max(1, h >> level)
    px = {25: T.decode_bc7, 27: T.decode_bc5, 10: T.decode_bc1, 12: T.decode_bc3}[fmt](data, lw, lh)
    return Image.frombytes('RGBA', (lw, lh), px, 'raw', 'BGRA')


_opaque = {}
def opaque(p):
    """True when a colour sheet does not use its alpha (read from a small mip level; 250 of 255 or more everywhere)."""
    if p not in _opaque:
        b = open(p, 'rb').read(); w, h, fmt, mips, lin, n = unpack_hdr(b)
        _opaque[p] = fmt in (10, 28) or (fmt == 25 and _decode(b, w, h, fmt, min(mips - 1, 3)).getchannel('A').getextrema()[0] >= 250)
    return _opaque[p]


def final_fmt(f, kind):
    """Format an Arsenal sheet file ends in: crunched DXT1 for opaque colour, crunched DXT5 for the rest; its own format without crunch."""
    fmt = f['hdr'][2]
    if not CRUNCH or fmt in CRUNCHED or fmt not in (25, 27): return fmt
    return 28 if kind == 'c' and opaque(f['path']) else 29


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
            # a model without a separate battle model is the battle model itself: its sheets are battle sheets
            for f in [v.get('battle')] + v.get('lods', []) + ([] if v.get('battle') else [v.get('file')]):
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
    """Memory of the textures a model draws, now or with the target."""
    n = 0
    for t in row['area']:
        fs = sheets[t]['files']
        for k in 'cnm':
            if k in fs: n += mem_after(fs[k], *(target or {}).get((t, k), fs[k]['hdr'][:3]))
    return n


def plan(rows, sheets, scope=None):
    """target {(sheet, kind): (w, h, format)} for every sheet of the models in scope: final formats, and sizes that bring every model under
    its limit. Plus the models that cannot reach it."""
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
    def nm_steps(t, k):
        """Sizes the normal map or mask of a sheet may take, largest first: one ladder size below its own size, then half the colour sheet's."""
        fs = sheets[t]['files']; w0, h0 = fs[k]['hdr'][:2]; cw, ch, _ = cur(t, 'c')
        hw = min(w0, max(cw // 2 // 4 * 4, min(w0, MIN_NM))); hh = min(h0, max(ch // 2 // 4 * 4, min(h0, MIN_NM)))
        if hw >= w0 and hh >= h0: return []
        mid = [x for x in LADDER if hw < x < w0]
        return ([(max(mid), max(hh, round(max(mid) * h0 / w0 / 4) * 4))] if mid else []) + [(hw, hh)]
    def step(t, nw):
        """Colour sheet to width nw. Its normal map keeps the proportion it has to the colour sheet in the original; its mask is at most
        half the colour sheet's size."""
        fs = sheets[t]['files']; w0, h0 = fs['c']['hdr'][:2]; nh = max(4, round(nw * h0 / w0 / 4) * 4); target[(t, 'c')] = (nw, nh, cur(t, 'c')[2])
        for k in 'nm':
            if k not in fs: continue
            kw, kh = fs[k]['hdr'][:2]
            if k == 'n': tw, th = max(4, round(kw * nw / w0 / 4) * 4), max(4, round(kh * nh / h0 / 4) * 4)
            else: tw, th = nw // 2 // 4 * 4, nh // 2 // 4 * 4
            target[(t, k)] = (min(kw, max(tw, min(kw, MIN_NM))), min(kh, max(th, min(kh, MIN_NM))), cur(t, k)[2])
    todo = [r for r in rows if not r.get('missing') and r['limit'] and (scope is None or r['unit'] in scope)]
    for r in todo:   # final formats first: they decide the memory
        for t in r['area']:
            if sheets[t]['battle']: continue
            for k in 'cnm':
                f = sheets[t]['files'].get(k)
                if f and (t, k) not in target and final_fmt(f, k) != f['hdr'][2]: target[(t, k)] = f['hdr'][:2] + (final_fmt(f, k),)
    for r in sorted(todo, key=lambda r: -weight(r, sheets, target) / r['limit']):
        if weight(r, sheets, target) <= r['limit']: continue
        free = [t for t in r['area'] if not sheets[t]['battle'] and 'c' in sheets[t]['files']]
        # What goes first (20 Dec 2026, after dev.23: J-36 and ZTZ-99B2 looked bad). The fine detail of these models (bolts, panel lines,
        # anti-slip surfaces) is in the normal map, so it is never cut before the colour sheet: on the ZTZ-99B2 a 6144 normal map with a
        # 6144 colour sheet keeps 82 % of the detail at 13.6x, a 4096 normal map 65 % (work/arsenal-4x-1220/knee2).
        # 1. masks one size down, 2. masks to half the colour sheet's size, each one sheet at a time with the most pixels per square
        # metre first and only until the model is within the limit; 3. below: the colour sheet and its normal map together.
        dens = sorted(free, key=lambda t: -cur(t, 'c')[0] * cur(t, 'c')[1] / max(r['area'][t], 1e-9))
        for i in (0, 1):
            for t in dens:
                if weight(r, sheets, target) <= r['limit']: break
                st = nm_steps(t, 'm') if 'm' in sheets[t]['files'] else []
                if not st: continue
                tw, th = st[min(i, len(st) - 1)]; w, h, f = cur(t, 'm')
                if tw < w or th < h: target[(t, 'm')] = (min(w, tw), min(h, th), f)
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
        cut = {t for (t, k), v in target.items() if k == 'c' and v[:2] != sheets[t]['files']['c']['hdr'][:2]}
        for t in sorted(cut, key=lambda t: cur(t, 'c')[0] * cur(t, 'c')[1] / max(1e-9, max(r['area'][t] for r in users[t]))):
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
    """(path, tw, th): write the file at tw x th in its own format. Half sizes are the file's own mip levels; other sizes are decoded,
    resized and encoded."""
    p, tw, th = job; b = open(p, 'rb').read(); w, h, fmt, mips, lin, n = unpack_hdr(b); assert len(b) == 28 + n and fmt in (25, 27), (p, fmt)
    d = drop_for(w, h, mips, tw, th)
    if d:
        lv = levels(w, h, mips, BPB[fmt]); assert sum(lv) == n, p; data = b[28 + sum(lv[:d]):]
        out = b'FAT1' + struct.pack('<6i', tw, th, fmt, mips - d, lin, len(data)) + data
    else:
        import numpy as np, etcpak
        from PIL import Image
        im = _decode(b, w, h, fmt)
        if fmt == 27:   # BC5 holds x and y: z rebuilt before the resize, or every tilt gets weaker
            a = np.asarray(im).astype(np.float32) / 255; x, y = a[..., 0] * 2 - 1, a[..., 1] * 2 - 1; z = np.sqrt(np.clip(1 - x * x - y * y, 0, 1))
            im = Image.fromarray((np.dstack([a[..., 0], a[..., 1], z * 0.5 + 0.5, np.ones_like(z)]) * 255).round().astype(np.uint8), 'RGBA')
        lvl = im.resize((tw, th), Image.LANCZOS); P = etcpak.BC7CompressBlockParams(); data = []; m = 0
        while True:
            q = lvl
            if fmt == 27:
                v = np.asarray(lvl, np.float32) / 127.5 - 1; l = np.linalg.norm(v[..., :3], axis=-1, keepdims=True); l[l == 0] = 1; v[..., :3] /= l
                q = Image.fromarray(np.clip((v + 1) * 127.5, 0, 255).astype(np.uint8), 'RGBA')
            data.append(etcpak.compress_bc5(q.tobytes(), lvl.width, lvl.height) if fmt == 27 else etcpak.compress_bc7(q.tobytes(), lvl.width, lvl.height, P)); m += 1
            nw, nh = lvl.width // 2, lvl.height // 2
            if min(nw, nh) < 4 or nw % 4 or nh % 4: break
            lvl = lvl.resize((nw, nh), Image.LANCZOS)
        data = b''.join(data); out = b'FAT1' + struct.pack('<6i', tw, th, fmt, m, lin, len(data)) + data
    open(p + '.tmp', 'wb').write(out); os.replace(p + '.tmp', p); return p, len(b), len(out)


def jobs_of(target, sheets):
    """(resize jobs [(path, w, h)], crunch jobs [(path, format)]) for the sheets and their paint scheme sheets."""
    resize = []; crunch = []
    for (t, k), (tw, th, tf) in sorted(target.items()):
        fs = sheets[t]['files']; w, h, f = fs[k]['hdr'][:3]
        for x in [fs[k]] + [x for x in fs['extra'] if x['kind'] == k and x['hdr'][:2] == (w, h)]:
            if (tw, th) != (w, h): assert x['hdr'][2] not in CRUNCHED, ('already crunched: put the originals back first', x['path']); resize.append((x['path'], tw, th))
            xf = final_fmt(x, k)
            if xf in CRUNCHED and x['hdr'][2] not in CRUNCHED: crunch.append((x['path'], xf))
    return resize, crunch


def gate(models, read, head, role_of):
    """package.py: every Arsenal model left in models.json (drawn by FAModels) against the limit. read(name) -> bytes or None,
    head(name) -> the first 28 bytes or None, for files under UserData/FAModels. Returns the problems."""
    problems = []; done = set()
    for u, e in models.items():
        if not isinstance(e, dict): continue
        for v in [e] + e.get('variants', []):
            f = v.get('file')
            if not f or f in done or f in RULE.get('native_pending', {}): continue
            done.add(f); d = read(f); mib = ROLE_MIB.get(role_of.get(u))
            if d is None or mib is None: continue
            hs = [head(t[:-4] + s + '.fat') for t in {t for t, _ in parse_fam(d) if t} for s in ('', '_n', '_mask')]
            n = sum(memory(unpack_hdr(h)) for h in hs if h)
            if n > FACTOR * mib * 2 ** 20:
                problems.append(f'{u} ({f}): Arsenal textures {n / 2 ** 20:.1f} MiB in memory, limit {FACTOR * mib:.1f} MiB ({FACTOR} x {mib} for role '
                                f'{role_of.get(u)}) - run tools/native-models/arsenal_budget.py fit')
    return problems


def scheme_gate(names, head):
    """package.py: every paint scheme sheet <sheet>@<Scheme>[_n|_mask].fat against its default sheet (Lateralus 20 Dec 2026 16:0x, #roc:
    "all skins should follow the new standards"). A scheme sheet may not have more pixels than its default sheet, and it is crunched when
    the default sheet is. names: the file names under UserData/FAModels of the package; head(name) -> the first 28 bytes or None."""
    import re
    problems = []; names = set(names)
    for f in sorted(n for n in names if '@' in n and n.endswith('.fat')):
        m = re.match(r'(.*)@[^_.]+((?:_n|_mask)?)\.fat$', f); b = m.group(1) + m.group(2) + '.fat' if m else None
        if b not in names: continue
        hs, hb = head(f), head(b)
        if not hs or not hb: continue
        s, d = unpack_hdr(hs), unpack_hdr(hb)
        if s[0] * s[1] > d[0] * d[1]: problems.append(f'{f}: {s[0]}x{s[1]}, its default sheet {b} is {d[0]}x{d[1]} - size it like the default sheet')
        elif d[2] in CRUNCHED and s[2] not in CRUNCHED: problems.append(f'{f}: not crunched, its default sheet {b} is - crunch it (crunch.sh)')
    return problems


def main():
    a = sys.argv[1:]; cmd = a[0]; apply = '--apply' in a; opt = lambda k, d: a[a.index(k) + 1] if k in a else d
    scope = opt('--scope', 'frozen'); backup = opt('--backup', W + 'arsenal-4x-1220/orig'); clist = opt('--crunch-list', None)
    skip = set(); [skip.update((i, i + 1)) for i, x in enumerate(a) if x in ('--scope', '--backup', '--crunch-list')]
    stages = [os.path.abspath(x) for i, x in enumerate(a[1:], 1) if not x.startswith('--') and i not in skip]
    models = {}
    for s in stages:
        for p in (os.path.join(s, 'models.json'), os.path.join(s, '../../roc-models.json')):
            if os.path.exists(p): models.update({k: v for k, v in json.load(open(p)).items() if isinstance(v, dict)})
    role_of, pkg = roles_from(); rows, sheets = collect(stages, models, role_of)
    ok = [r for r in rows if not r.get('missing') and r['limit']]
    print(f'{len(rows)} Arsenal models; roles from {os.path.basename(pkg)}; limit {FACTOR} x the vanilla role median, in memory')
    over = [r for r in ok if weight(r, sheets) > r['limit']]
    print(f'  with a role limit {len(ok)}, over the limit {len(over)}, no role or median {sum(1 for r in rows if not r.get("missing") and not r["limit"])}, '
          f'file not in these stages {sum(1 for r in rows if r.get("missing"))}')
    disk = lambda r: sum(sheets[t]['files'][k]['size'] for t in r['area'] for k in 'cnm' if k in sheets[t]['files'])
    if cmd == 'audit':
        for r in sorted(ok, key=lambda r: -weight(r, sheets) / r['limit']):
            w = weight(r, sheets); print(f"  {r['unit'][:34]:34} {r['fam'][:30]:30} role {r['role']:>3} memory {w / 2 ** 20:7.1f} MiB {FACTOR * w / r['limit']:5.1f}x  files {disk(r) / 2 ** 20:7.1f} MiB")
        for r in rows:
            if not r.get('missing') and not r['limit']: print('  NO LIMIT', r['unit'], r['fam'], 'role', r['role'])
        return
    sc = None if scope == 'all' else set(json.loads((HERE / 'famodels-frozen.json').read_text())['units'])
    if sc is not None:   # a sheet a native unit also uses (a file of the newest native set's stamps) is left as it is, like a battle sheet
        ns = sorted(glob.glob(W + 'build-inputs/native-sets/*/'), key=lambda p: [int(x) for x in os.path.basename(p[:-1]).split('.')])[-1]
        stamped = {os.path.basename(f) for p in (ns + 'stamp.json', ns + 'release/stamp.json') if os.path.exists(p) for e in json.load(open(p)).values() for f in e['files']}
        held = [t for t in sheets if any(t + s + '.fat' in stamped for s in ('', '_n', '_mask'))]
        for t in held: sheets[t]['battle'] = True
        print(f'  sheets of native units left as they are (native set {os.path.basename(ns[:-1])}): {len(held)}')
    target, stuck = plan(rows, sheets, sc); resize, crunch = jobs_of(target, sheets)
    for r in sorted(ok, key=lambda r: r['unit']):
        if sc is not None and r['unit'] not in sc: continue
        b, n = weight(r, sheets), weight(r, sheets, target)
        have = [t for t in r['area'] if 'c' in sheets[t]['files']]   # none: every sheet of the model is outside these stages
        big = max(have, key=lambda t: memory(sheets[t]['files']['c']['hdr'])) if have else None
        print(f"  {r['unit'][:28]:28} {r['fam'][:26]:26} memory {b / 2 ** 20:7.1f} -> {n / 2 ** 20:6.1f} MiB (limit {r['limit'] / 2 ** 20:.1f}); largest sheet "
              + (f"{sheets[big]['files']['c']['hdr'][0]} -> {target.get((big, 'c'), sheets[big]['files']['c']['hdr'][:3])[0]}" if big else 'not in these stages')
              + ('  STILL OVER' if n > r['limit'] else ''))
    also = sorted({r['unit'] for r in ok if (sc is not None and r['unit'] not in sc) and weight(r, sheets) != weight(r, sheets, target)})
    if also: print('  other models that share a changed sheet:', also)
    print(f'  {len(resize)} files to resize, {len(crunch)} files to crunch ({sum(1 for c in crunch if c[1] == 28)} DXT1, {sum(1 for c in crunch if c[1] == 29)} DXT5), '
          f'{sum(os.path.getsize(p) for p in {j[0] for j in resize} | {c[0] for c in crunch}) / 2 ** 20:.1f} MiB on disk now; cannot reach the limit: {stuck}')
    if not apply: return
    for p in sorted({j[0] for j in resize} | {c[0] for c in crunch}):
        d = os.path.join(backup, os.path.basename(os.path.dirname(os.path.dirname(os.path.dirname(p)))) or 'stage'); os.makedirs(d, exist_ok=True)
        if not os.path.exists(os.path.join(d, os.path.basename(p))): shutil.copy2(p, d)
    from multiprocessing import Pool
    with Pool(4) as pool: res = pool.map(_resize, resize, chunksize=1)
    print(f'  resized {len(res)} files: {sum(x[1] for x in res) / 2 ** 20:.1f} -> {sum(x[2] for x in res) / 2 ** 20:.1f} MiB; originals in {backup}')
    if clist:
        open(clist, 'w').write(''.join(f'{p}\t{f}\t{"n" if p.endswith("_n.fat") else "x"}\n' for p, f in crunch)); print(f'  crunch list: {clist} ({len(crunch)} files)')


if __name__ == '__main__': main()
