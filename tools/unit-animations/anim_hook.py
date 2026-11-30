"""focolate's unit animation add-on (FA unit animation pivots v1.2.7) in model builds.

Osama 30 Nov 2026 00:4x (thread 1576879892048511068): "please apply this animation pack to the chinese units in our dev build".
Source: FA-0.9.8--v1.2.7.zip (sha256 1ce4b3d3...52a2dd). animation.rigs, FAUnitAnimationPivots.dll, fam.py and
paint_materials.py are focolate's files, unchanged; this module replaces his build_overlay.py inside package.py.

How it works:
- Each rigged model gets a copy named <model>_faa_<family>.fam: the same triangles, split onto extra bones
  (turret, gun, doors, rotors, racks). The original file stays in the package; the copy is new.
- The unit's models.json entry points at the copies. FAUnitAnimationPivots.dll drives those bones every frame from
  the native unit's turret/gun/door state. Entries without "_faa_" are not touched by the DLL.
- A copy is made only when the source model is byte-identical to the one focolate rigged (sha256 in the recipe).
  A unit whose model changed since then keeps its plain model and is listed in the build log ("skipped").
- Dev and test builds only, like ROC. A release/RC model build removes the copies, the DLL and the models.json names.
- Every model build first undoes the previous add-on (models.json names back to the originals), then applies it again,
  so a build over Assets that already had it gives the same result.
"""
import hashlib, json, re, sys, tempfile, zipfile
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
from fam import split_fam                      # noqa: E402  focolate's FAM splitter
from paint_materials import repair_paint, PAINT_ATLASES  # noqa: E402

DLL = 'Mods/FAUnitAnimationPivots.dll'
FAM = 'UserData/FAModels/'
MJ = FAM + 'models.json'
SIDE = FAM + 'unit-animations.json'   # {unit: its align value before the add-on (null = no align key)}
COPY = re.compile(r'_faa_[0-9a-f]+(?=\.(fam|mat\.json)$)')
SCOPE = ('PLA ',)   # Osama: "the chinese units". The rigs also cover 45 other FA units; add their prefix here to include them.


def _sha(b): return hashlib.sha256(b).hexdigest()


def _strip(name): return COPY.sub('', name) if name else name


def _cfgs(entry): return [entry, *entry.get('variants', [])]


def _rename(entry, fn):
    for cfg in _cfgs(entry):
        for k in ('file', 'battle'):
            if cfg.get(k): cfg[k] = fn(cfg[k])
        if 'lods' in cfg: cfg['lods'] = [fn(f) if f else f for f in cfg['lods']]


def _material(name, data):
    """focolate's paint_materials.write_material on bytes."""
    model = re.sub(r'(?:_lo)?(?:_static)?(?:_l[12])?$', '', name.removesuffix('.mat.json').removeprefix('ol_').removeprefix('m_'))
    if model in PAINT_ATLASES:
        mats = json.loads(data.decode('utf-8-sig'))
        if repair_paint(model, mats): return (json.dumps(mats, ensure_ascii=False, indent=1) + '\n').encode()
    return data


def apply(override, z, drops, dev, scratch):
    """Change override (path -> bytes|Path) and drops (base files to remove) in place. Returns a summary dict."""
    names = set(z.namelist())
    def read(n):
        v = override.get(n)
        if v is None: return z.read(n)
        return v.read_bytes() if isinstance(v, Path) else v
    def have(n): return n in override or (n in names and n not in drops)
    models = json.loads(read(MJ).decode('utf-8-sig'))
    side = json.loads(read(SIDE)) if have(SIDE) else {}
    undone = 0
    for unit, e in models.items():
        before = json.dumps(e, sort_keys=True); _rename(e, _strip)
        if before != json.dumps(e, sort_keys=True):
            undone += 1
            if unit in side:
                if side[unit] is None: e.pop('align', None)
                else: e['align'] = side[unit]
    side = {}
    override.pop(SIDE, None)
    if SIDE in names: drops.append(SIDE)
    old = {n for n in set(override) | names if n.startswith(FAM) and COPY.search(n)}
    for n in old: override.pop(n, None)
    gone = sorted(n for n in old if n in names)
    if DLL in override: del override[DLL]
    if DLL in names: gone.append(DLL)
    done, skipped, files = [], {}, 0
    if dev:
        rigs = zipfile.ZipFile(HERE / 'animation.rigs'); cat = json.loads(rigs.read('catalog.json'))
        out = Path(tempfile.mkdtemp(prefix='unit-anim-', dir=scratch))
        made = set()
        for unit, hs in cat['units'].items():
            if not unit.startswith(SCOPE): continue
            e = models.get(unit)
            if e is None: skipped[unit] = 'not in models.json'; continue
            if len(_cfgs(e)) != len(hs): skipped[unit] = f'{len(_cfgs(e))} configs, rigged {len(hs)}'; continue
            why = None
            for cfg, h in zip(_cfgs(e), hs):
                fam = cat['families'][h]
                used = {cfg.get(k) for k in ('file', 'battle') if cfg.get(k)} | {f for f in cfg.get('lods', []) if f}
                if not used <= set(fam['files']): why = 'models.json names other files than the rig'; break
                for f in fam['files']:
                    if not have(FAM + f): why = 'missing ' + f; break
                    if _sha(read(FAM + f)) != json.loads(rigs.read(h + '/' + f + '.json'))['sha256']: why = 'model changed since the rig: ' + f; break
                if why: break
            if why: skipped[unit] = why; continue
            for cfg, h in zip(_cfgs(e), hs):
                fam = cat['families'][h]
                for f in fam['files']:
                    dst = f[:-4] + '_faa_' + h + '.fam'
                    if dst in made: continue
                    fb = fam.get('lodFallbacks', {}).get(f)
                    p = out / dst
                    if fb: p.write_bytes((out / (fb[:-4] + '_faa_' + h + '.fam')).read_bytes())
                    else: p.write_bytes(split_fam(read(FAM + f), json.loads(rigs.read(h + '/' + f + '.json'))))
                    made.add(dst); override[FAM + dst] = p; files += 1
                    mat = FAM + (fb or f)[:-4] + '.mat.json'
                    if have(mat): override[FAM + dst[:-4] + '.mat.json'] = _material((fb or f)[:-4] + '.mat.json', read(mat))
            for cfg, h in zip(_cfgs(e), hs):
                for k in ('file', 'battle'):
                    if cfg.get(k): cfg[k] = cfg[k][:-4] + '_faa_' + h + '.fam'
                if 'lods' in cfg: cfg['lods'] = [f[:-4] + '_faa_' + h + '.fam' if f else f for f in cfg['lods']]
            side[unit] = e.get('align')
            if not cat['families'][hs[0]]['preserveAlign']: e['align'] = False
            done.append(unit)
        override[DLL] = (HERE / 'FAUnitAnimationPivots.dll').read_bytes()
        override[SIDE] = (json.dumps(side, indent=1, ensure_ascii=False) + '\n').encode()
        gone = [n for n in gone if n not in override]
        drops[:] = [n for n in drops if n not in override]
    override[MJ] = (json.dumps(models, indent=1, ensure_ascii=False) + '\n').encode()
    drops[:] = sorted(set(drops) | set(gone))
    final = {n for n in (names | set(override)) - set(drops)}
    for e in models.values():
        for cfg in _cfgs(e):
            for f in [cfg.get('file'), cfg.get('battle'), *cfg.get('lods', [])]:
                assert not f or FAM + f in final, ('unit animations: models.json names a missing file', f)
    if not dev: assert not [n for n in final if COPY.search(n) or n in (DLL, SIDE)], 'unit animation files left in a release/RC package'
    return {'units': len(done), 'files': files, 'skipped': skipped, 'undone_entries': undone, 'removed_from_base': len(gone)}
