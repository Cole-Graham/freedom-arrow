"""focolate's unit animation add-on (FA unit animation pivots v1.2.7) in model builds.

Osama 30 Nov 2026 00:4x (thread 1576879892048511068): "please apply this animation pack to the chinese units in our dev build".
Source: FA-0.9.8--v1.2.7.zip (sha256 1ce4b3d3...52a2dd). animation.rigs, FAUnitAnimationPivots.dll, fam.py and
paint_materials.py are focolate's files, unchanged; this module replaces his build_overlay.py inside package.py.

How it works:
- Each rigged model gets a copy named <model>_faa_<family>.fam: the same triangles, split onto extra bones
  (turret, gun, doors, rotors, racks). The original leaves the package when nothing else names it; a deck-side store
  (STORE, <sha256>.fam) keeps it for the next build and for release builds, which put it back.
- The unit's models.json entry points at the copies. FAUnitAnimationPivots.dll drives those bones every frame from
  the native unit's turret/gun/door state. Entries without "_faa_" are not touched by the DLL.
- A copy is made only when the source model is byte-identical to the one focolate rigged (sha256 in the recipe).
  A unit whose model changed since then keeps its plain model and is listed in the build log ("skipped").
- Dev and test builds only, like ROC, until 2 Dec 2026 (IN_RELEASES). A release/RC model build with IN_RELEASES False removes the copies, the DLL and the models.json names
  and restores the moved originals from the store.
- Every model build first undoes the previous add-on (models.json names and moved originals back), then applies it again,
  so a build over Assets that already had it gives the same result.
"""
import hashlib, json, os, re, sys, tempfile, zipfile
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
SCOPE = ()   # every rigged unit. Osama asked for the China units; focolate 30 Nov: "go ahead and add the animations for the remaining
# non-Chinese units" (45 more). ('PLA ',) limits it to China again.
# Osama 2 Dec 2026 00:2x: approved units ship in RC and release builds too ("animations that are not good enough to use right now ...
# after that we queue the next build"). False = dev and test builds only again.
IN_RELEASES = True
# Osama 2 Dec 2026 00:2x (thread 1572407822849810463), after testing the add-on on 0.9.9b-rc.4: "animations that are not good enough to use
# right now and needs revision". These units keep their plain model. Feedback for focolate: work/unit-animations-review-1202/FEEDBACK.md.
REJECT = {
    'PLA Airborne Tracked Carrier': 'ZSD-251',
    'PLA ZTZ-98': 'ZTZ-98',
    'PLA Catalogue Type 86 — original turret': 'ZBD-86G (and ZBD-86 Recon, same model)',
    'PLA ZTZ-59D': 'ZTZ-59D: ERA comes off too',
    'PLA ZTD-05': 'ZTD-05: whole top side moving',
    'PLA VU-T10': 'VU-T10: other lower items moving',
    'PLA ZRZ-100': 'ZRZ-100: other items moving',
    'PLA Catalogue PGZ-95': 'PGZ-95: machine gun in front moves too',
    'PLA Catalogue HQ-12 / KS-1': 'HQ-12: missile points down',
    'PLA HQ-13 SHORAD': 'HQ-13',
    'Abrams X': 'Abrams X (Osama 2 Dec 00:5x "and remove from the Abrams X")',
}
# Osama 2 Dec 2026 00:4x (thread 1567745029781454889): "all preview units do not get animations". Every rigged unit whose only cards are in the
# Preview specs (23 Blue Dragon, 24 France, 25 Germany, 80 United Kingdom); none of them has a card outside those specs (checked 2 Dec).
PREVIEW = {'DE Eurofighter Typhoon', 'DE Leopard 2A6', 'DE Leopard 2A7', 'DE Marder 1A3', 'DE Puma', 'DE PzH 2000', 'DE TPz Fuchs', 'DE Wiesel AWC',
           'F-2A', 'F-35B (ROKN)', 'FR Leclerc XLR', 'FR Mirage 2000D RMV', 'FR Panhard GD', 'FR Rafale C', 'K2 Black Panther', 'K200 KIFV',
           'K21 KNIFV', 'K263 Vulcan', 'KF-21 Block 1', 'KF-21 Boramae', 'M48A5K', 'Type 10', 'Type 16 MCV', 'Type 87 AW', 'Type 89 FV', 'Type 90',
           'Type 93 Kin-SAM'}
# "remove all plane animations for now": every fixed-wing unit (jets, bombers, transports, drones), by its donor. Helicopters keep theirs.
PLANE_DONORS = {'US_B2', 'US_F16block52', 'US_F16block70', 'US_FA18C', 'US_F35A', 'US_F35B', 'US_F22', 'US_C-130_Harvest_Hawk', 'RU_MIG29SMT',
                'RU_SU27SM', 'RU_SU30SM', 'RU_SU34', 'RU_SU35', 'RU_SU-57', 'RU_TU22M3', 'RU_IL76MD', 'RU_Forpost', 'RU_Orion',
                'DLC3_S70_Okhotnik'}
# "remove the vertical gun raising, lets keep it horizontal": the gun and recoil parts ride on the turret bone, so they turn but do not elevate.
TURN_ONLY = {'PLA Lynx CS/VP17 Rapid-Fire Gun',   # Lynx IFV
             'PLA ZBD-05', 'PLA JRVG-1'}
STORE = Path(os.environ.get('FA_ANIM_STORE', '/home/sam/tars/work/ba-dev/replicas/codex/work/unit-animations-store'))   # <sha256>.fam originals, deck only


def _turn_only(recipe):
    """Moves every gun/recoil part of a FAG turret group onto the turret bone of that path, so it turns but does not elevate."""
    def key(b):
        p = b.split('|')
        return (p[p.index('FAG') + 1], p[-1]) if 'FAG' in p else None
    turrets = {}
    for b in recipe['bones']:
        k = key(b)
        if k and k[1].startswith('turret_'): turrets.setdefault(k, b)
    def fix(b):
        k = key(b)
        if not k or not re.match(r'(weapon|recoil)_', k[1]): return b
        tur = [c for c in k[0].split('/') if c.startswith('turret_')]
        return turrets.get((k[0], tur[-1]), b) if tur else b
    return {**recipe, 'bones': [fix(b) for b in recipe['bones']], 'levels': list(dict.fromkeys(fix(b) for b in recipe['levels']))}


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


def _files(e): return {f for c in _cfgs(e) for f in [c.get('file'), c.get('battle'), *c.get('lods', [])] if f}


def apply(override, z, drops, dev, scratch, store=STORE):
    """Change override (path -> bytes|Path) and drops (base files to remove) in place. Returns a summary dict."""
    names = set(z.namelist())
    def read(n):
        v = override.get(n)
        if v is None: return z.read(n)
        return v.read_bytes() if isinstance(v, Path) else v
    def have(n): return n in override or (n in names and n not in drops)
    models = json.loads(read(MJ).decode('utf-8-sig'))
    side = json.loads(read(SIDE)) if have(SIDE) else {}
    # 1. Undo the base Assets' add-on: names, align values, and the originals it moved out of the pack (from the store).
    undone = restored = 0
    for unit, e in models.items():
        before = json.dumps(e, sort_keys=True); _rename(e, _strip)
        if before != json.dumps(e, sort_keys=True):
            undone += 1
            a = side.get('align', {})
            if unit in a:
                if a[unit] is None: e.pop('align', None)
                else: e['align'] = a[unit]
    for f, h in side.get('moved', {}).items():
        if have(FAM + f): continue
        src = store / (h + '.fam')
        assert src.is_file(), ('unit animations: original model missing from the store', f, src)
        override[FAM + f] = src; restored += 1
        if FAM + f in drops: drops.remove(FAM + f)
    override.pop(SIDE, None)
    if SIDE in names: drops.append(SIDE)
    old = {n for n in set(override) | names if n.startswith(FAM) and COPY.search(n)}
    for n in old: override.pop(n, None)
    gone = sorted(n for n in old if n in names)
    if DLL in override: del override[DLL]
    if DLL in names: gone.append(DLL)
    done, skipped, files, moved = [], {}, 0, {}
    if dev:
        rigs = zipfile.ZipFile(HERE / 'animation.rigs'); cat = json.loads(rigs.read('catalog.json'))
        out = Path(tempfile.mkdtemp(prefix='unit-anim-', dir=scratch))
        store.mkdir(parents=True, exist_ok=True)
        made, align, src = set(), {}, {}
        def recipe(h, f, turn=False):
            r = json.loads(rigs.read(h + '/' + f + '.json'))
            return _turn_only(r) if turn else r
        def original(f, want):
            """The rigged source model: the pack's file if it is the one focolate rigged, else the store copy."""
            if have(FAM + f):
                b = read(FAM + f)
                if _sha(b) != want: return None   # the model changed since the rig
                q = store / (want + '.fam')
                if not q.is_file(): q.write_bytes(b)
                return b
            q = store / (want + '.fam')
            return q.read_bytes() if q.is_file() else None
        for unit, hs in cat['units'].items():
            if SCOPE and not unit.startswith(SCOPE): continue
            if unit in PREVIEW: skipped[unit] = 'Preview unit (Osama 2 Dec: no animations on Preview units)'; continue
            if unit in REJECT: skipped[unit] = 'not approved (Osama 2 Dec): ' + REJECT[unit]; continue
            if cat['families'][hs[0]].get('donor') in PLANE_DONORS: skipped[unit] = 'plane (Osama 2 Dec: no plane animations for now)'; continue
            e = models.get(unit)
            if e is None: skipped[unit] = 'not in models.json'; continue
            if len(_cfgs(e)) != len(hs): skipped[unit] = f'{len(_cfgs(e))} configs, rigged {len(hs)}'; continue
            why = None
            for cfg, h in zip(_cfgs(e), hs):
                fam = cat['families'][h]
                if not _files({**cfg, 'variants': []}) <= set(fam['files']): why = 'models.json names other files than the rig'; break
                for f in fam['files']:
                    if (f, h) not in src:
                        b = original(f, recipe(h, f)['sha256'])
                        if b is None: why = 'model changed since the rig or missing: ' + f; break
                        src[(f, h)] = b
                if why: break
            if why: skipped[unit] = why; continue
            for cfg, h in zip(_cfgs(e), hs):
                fam = cat['families'][h]
                for f in fam['files']:
                    dst = f[:-4] + '_faa_' + h + '.fam'
                    moved[f] = recipe(h, f)['sha256']
                    if dst in made: continue
                    fb = fam.get('lodFallbacks', {}).get(f)
                    p = out / dst
                    if fb: p.write_bytes((out / (fb[:-4] + '_faa_' + h + '.fam')).read_bytes())
                    else: p.write_bytes(split_fam(src[(f, h)], recipe(h, f, unit in TURN_ONLY)))
                    made.add(dst); override[FAM + dst] = p; files += 1
                    mat = FAM + (fb or f)[:-4] + '.mat.json'
                    if have(mat): override[FAM + dst[:-4] + '.mat.json'] = _material((fb or f)[:-4] + '.mat.json', read(mat))
            for cfg, h in zip(_cfgs(e), hs):
                for k in ('file', 'battle'):
                    if cfg.get(k): cfg[k] = cfg[k][:-4] + '_faa_' + h + '.fam'
                if 'lods' in cfg: cfg['lods'] = [f[:-4] + '_faa_' + h + '.fam' if f else f for f in cfg['lods']]
            align[unit] = e.get('align')
            if not cat['families'][hs[0]]['preserveAlign']: e['align'] = False
            done.append(unit)
            src.clear()   # one unit's source models in memory at a time
        # 2. Move, not copy (focolate 30 Nov: "Is it really necessary to keep all those model copies?"): an original that no
        # models.json entry or infantry list still names leaves the pack. The deck store keeps it for the next build and for releases.
        keep = set().union(*(_files(x) for x in models.values()))
        for jn, keys in (('infantry-weapons.json', ('file', 'battle')), ('infantry-bodies.json', ('file',))):
            if have(FAM + jn):
                for r in json.loads(read(FAM + jn)):
                    keep |= {f for f in [*(r.get(k) for k in keys), *r.get('lods', [])] if f}
        moved = {f: h for f, h in moved.items() if f not in keep}
        for f, h in moved.items():
            assert (store / (h + '.fam')).is_file(), ('unit animations: store copy missing', f)
            if FAM + f in override: del override[FAM + f]
            if FAM + f in names and FAM + f not in drops: gone.append(FAM + f)
        override[DLL] = (HERE / 'FAUnitAnimationPivots.dll').read_bytes()
        override[SIDE] = (json.dumps({'align': align, 'moved': moved}, indent=1, ensure_ascii=False, sort_keys=True) + '\n').encode()
        gone = [n for n in gone if n not in override]
        drops[:] = [n for n in drops if n not in override]
    override[MJ] = (json.dumps(models, indent=1, ensure_ascii=False) + '\n').encode()
    drops[:] = sorted(set(drops) | set(gone))
    final = {n for n in (names | set(override)) - set(drops)}
    for e in models.values():
        for f in _files(e): assert FAM + f in final, ('unit animations: models.json names a missing file', f)
    if not dev: assert not [n for n in final if COPY.search(n) or n in (DLL, SIDE)], 'unit animation files left in a release/RC package'
    return {'units': len(done), 'files': files, 'originals_moved_out': len(moved), 'originals_restored': restored,
            'skipped': skipped, 'undone_entries': undone, 'removed_from_base': len(gone)}
