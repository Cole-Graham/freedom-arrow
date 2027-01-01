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
import hashlib, json, os, re, shutil, sys, tempfile, zipfile, atexit
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
from fam import split_fam                      # noqa: E402  focolate's FAM splitter
from paint_materials import repair_paint, PAINT_ATLASES  # noqa: E402

DLL = 'Mods/FAUnitAnimationPivots.dll'
FIX_DLL_HELD = True
FIX_DLL = 'Mods/FA099bAnimationFix.dll'   # focolate's kit 1.2.8 (2 Dec): wheel roll, muzzle flash, tracers; pairs with the pivots DLL
FAM = 'UserData/FAModels/'
MJ = FAM + 'models.json'
SIDE = FAM + 'unit-animations.json'   # {unit: its align value before the add-on (null = no align key)}
COPY = re.compile(r'_faa_[0-9a-z_]+(?=\.(fam|mat\.json)$)')   # _faa_<family>, kit 1.2.8: _faa_<family>_rev, _faa_field_rev, _faa_whl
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
    # Osama 3 Dec 21:4x ("the glass has camo on it"): the CSK-181 window fix (csk181-win-1201, staged since 2 Dec) changed m_csk181_*, so the
    # 1.2.7 rig step skipped these two, but focolate's 1.2.8 kit then wrote its own pre-fix copies (camo through the windows) over them. Held:
    # the plain, fixed model ships until the kit is re-rigged on the new mesh.
    'PLA CSK-181 Transport': 'CSZ-181 / CTL-181 transport: window fix + new layers (Osama 3 Dec), kit copies are pre-fix',
    'PLA Catalogue CSK-181': 'CSK-181 catalogue card: same m_csk181 model as the transport',
    # Osama 6 Dec 00:1x (thread 1573561286803980289): "that's fine for the ZTZ-99A and its variants we turn it off". The entry also carries
    # the ZTZ-99B variants (APS loadouts, ztz99b-variant), so 99A and 99B stay plain.
    'PLA ZTZ-99A': 'ZTZ-99A and its ZTZ-99B variants (Osama 6 Dec: turned off)',
}
# Osama 2 Dec 2026 00:4x (thread 1567745029781454889): "all preview units do not get animations". Every rigged unit whose only cards are in the
# Preview specs (23 Blue Dragon, 24 France, 25 Germany, 80 United Kingdom); none of them has a card outside those specs (checked 2 Dec).
PREVIEW = {'DE Eurofighter Typhoon', 'DE Leopard 2A6', 'DE Leopard 2A7', 'DE Marder 1A3', 'DE Puma', 'DE PzH 2000', 'DE TPz Fuchs', 'DE Wiesel AWC',
           'F-2A', 'F-35B (ROKN)', 'FR Leclerc XLR', 'FR Mirage 2000D RMV', 'FR Panhard GD', 'FR Rafale C', 'K2 Black Panther', 'K200 KIFV',
           'K21 KNIFV', 'K263 Vulcan', 'KF-21 Block 1', 'KF-21 Boramae', 'M48A5K', 'Type 10', 'Type 16 MCV', 'Type 87 AW', 'Type 89 FV', 'Type 90',
           'Type 93 Kin-SAM',
           # UK Preview (spec 80, 1 Dec): focolate's kit 1.2.8 (2 Dec) rigs these too
           'UK Challenger 2', 'UK Warrior', 'UK Warrior 2', 'UK Ajax', 'UK Bulldog'}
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


def _kit(override, read, have, models, align, out):
    """focolate's fix kit 1.2.8 (thread 1577711274374996149, FA--.zip sha256 542613c4..., 2 Dec 2026; "Can you finish this work?").
    Runs his build_publisher.export + build_combined.wheel_overlay, unchanged, on the models the rigs step just made: revised
    bindings, follow-up meshes, 748 wheel splits and barrel repairs. Every input is checked against his checksums; a unit whose
    model changed since his kit is left out of it (keeps its 1.2.7 copies, build log "excluded_for_changes"). His data-table changes (merge_ztz80,
    merge_launchers) are left out here: they change gameplay and wait for Osama or Lateralus (docs/engine/unit-animations.md).
    Osama's 2 Dec review still applies: REJECT, PREVIEW, plane and TURN_ONLY units keep the entry and files they had before."""
    import build_publisher, build_combined
    game = Path(tempfile.mkdtemp(prefix='kit-game-', dir=out)); fam = game / build_publisher.MODELS; fam.mkdir(parents=True)
    names = {f for e in models.values() for f in _files(e)}
    for f in names:
        for n in (f, f[:-4] + '.mat.json'):
            if have(FAM + n):
                v = override.get(FAM + n)
                if isinstance(v, Path): os.symlink(v.resolve(), fam / n)
                else: (fam / n).write_bytes(read(FAM + n))
    (fam / 'models.json').write_text(json.dumps(models, ensure_ascii=False))
    keep = [u for u in models if u in REJECT or u in PREVIEW or u in TURN_ONLY or _is_plane(u)]
    # 3 Dec (0.9.11-dev.1 skipped the whole kit on one changed Preview mesh, m_pzh2000_lo_static.fam): held units are left out of
    # the kit's input, and a unit whose model no longer matches his checksums is left out too (build log "excluded"); the rest applies.
    # 28 Dec 2026 (1.0.0-dev.11): a unit that left the mod (DE Wiesel AWC) is still in his tables; it is left out as a held one.
    left = {r['unit'] for r in json.loads((HERE / 'QA/publisher-slot-audit.json').read_bytes())['rows']} - set(models)
    excluded, tries = set(keep) | left, []
    while True:
        stage = Path(tempfile.mkdtemp(prefix='kit-out-', dir=out)) / 'overlay'
        try:
            wheels = _run_kit(game, stage, excluded, models, out)
            break
        except ValueError as x:
            word = str(x).rsplit(': ', 1)[-1]
            hit = ({word} & set(models)) or {u for u in models if word in _files(models[u])} | _kit_units(word)
            if not hit - excluded or len(tries) >= 30:
                return {'applied': False, 'why': str(x), 'excluded_for_changes': tries}
            tries.append(f'{sorted(hit - excluded)}: {x}'); excluded |= hit
    new = json.loads((stage / build_publisher.MODELS / 'models.json').read_bytes())
    keep = sorted(excluded & set(models))
    held = set().union(set(), *(_files(models[u]) for u in keep))
    out_dir = stage / build_publisher.MODELS; changed, units = 0, 0
    whl = {}   # the kit writes wheel splits over some original names; they get their own name so the originals stay as they were
    for f in sorted(p.name for p in out_dir.iterdir() if p.suffix == '.fam' and '_faa_' not in p.name):
        if not have(FAM + f) or read(FAM + f) != (out_dir / f).read_bytes(): whl[f] = f[:-4] + '_faa_whl.fam'
    for u, e in new.items():
        if u in keep: continue
        _rename(e, lambda f: whl.get(f, f))
        if e == models[u]: continue
        if u not in align: align[u] = models[u].get('align')
        models[u] = e; units += 1
    for p in out_dir.iterdir():
        if p.name == 'models.json': continue
        base = p.name.removesuffix('.mat.json').removesuffix('.fam')
        if base + '.fam' in held and base + '.fam' not in whl: continue   # a held unit's file keeps its 1.2.7 content
        dst = whl.get(base + '.fam', base + '.fam')[:-4] + p.name[len(base):]
        override[FAM + dst] = p; changed += 1
    for f, w in whl.items():   # a renamed wheel split keeps its original's material
        m, n = FAM + f[:-4] + '.mat.json', FAM + w[:-4] + '.mat.json'
        if n not in override and have(m): override[n] = read(m)
    used = {f for e in models.values() for f in _files(e)}
    for n in [n for n in override if n.startswith(FAM) and COPY.search(n)]:   # 1.2.7 copies the kit replaced
        b = n[len(FAM):]; b = b[:-9] + '.fam' if b.endswith('.mat.json') else b
        if b not in used: del override[n]
    shutil.rmtree(game, ignore_errors=True)
    return {'applied': True, 'units': units, 'files': changed, 'wheel_meshes': wheels, 'renamed_wheel_originals': len(whl), 'held': len(keep),
            'excluded_for_changes': tries}


def _kit_units(name):
    """Units in focolate's kit tables that use a file name (slot audit export/source, follow-up previous/target)."""
    import build_publisher
    units = {r['unit'] for r in json.loads((HERE / 'QA/publisher-slot-audit.json').read_bytes())['rows'] if name in (r.get('export'), r.get('source'))}
    with zipfile.ZipFile(HERE / 'publisher-bindings.zip') as z:
        rules = json.loads(z.read('rules.json'))
    srcs = {n for n, r in rules.items() if r.get('source') == name}
    units |= {r['unit'] for r in json.loads((HERE / 'QA/publisher-slot-audit.json').read_bytes())['rows'] if r.get('export') in srcs}
    with zipfile.ZipFile(HERE / 'field-followup.zip') as z:
        units |= {u for u, c, slot, prev, tgt in json.loads(z.read('index.json'))['references'] if name in (prev, tgt)}
    return units


def _run_kit(game, stage, excluded, models, out):
    """focolate's export + wheel_overlay, unchanged, from a copy of his kit tables without the excluded units."""
    import build_publisher, build_combined, field_followup
    kit = Path(tempfile.mkdtemp(prefix='kit-tables-', dir=out)); (kit / 'QA').mkdir()
    audit = json.loads((HERE / 'QA/publisher-slot-audit.json').read_bytes())
    audit['rows'] = [r for r in audit['rows'] if r['unit'] not in excluded]
    (kit / 'QA/publisher-slot-audit.json').write_text(json.dumps(audit))
    used = {r['export'] for r in audit['rows']}
    def copy_zip(name, edit):
        with zipfile.ZipFile(HERE / name) as src, zipfile.ZipFile(kit / name, 'w') as dst:
            for n in src.namelist():
                b = src.read(n); dst.writestr(n, edit(n, b))
    copy_zip('publisher-bindings.zip', lambda n, b: json.dumps({k: v for k, v in json.loads(b).items() if k in used}).encode() if n == 'rules.json' else b)
    def followup(n, b):
        if n != 'index.json': return b
        ix = json.loads(b); ix['references'] = [r for r in ix['references'] if r[0] not in excluded]
        ix['files'] = {k: v for k, v in ix['files'].items() if k in {r[4] for r in ix['references']}}
        return json.dumps(ix).encode()
    copy_zip('field-followup.zip', followup)
    for n in ('FAUnitAnimationPivots.dll', 'FA099bAnimationFix.dll'): os.symlink(HERE / n, kit / n)
    saved = build_publisher.KIT, build_combined.KIT, field_followup.__file__, build_publisher.traverse, build_publisher.launchers
    build_publisher.KIT = build_combined.KIT = kit; field_followup.__file__ = str(kit / 'field_followup.py')
    build_publisher.traverse = build_publisher.launchers = lambda *x: None   # data-table changes: not here
    try:
        build_publisher.export(game, stage)
        # wheel splits only for files the kit's own result still names outside the excluded units
        mj = json.loads((stage / build_publisher.MODELS / 'models.json').read_bytes())
        sel = {f for u, e in mj.items() if u not in excluded for f in _files(e)}
        copy_zip('wheel-and-barrel-bindings.zip', lambda n, b: json.dumps({k: v for k, v in json.loads(b).items() if k in sel}).encode() if n == 'index.json' else b)
        return build_combined.wheel_overlay(game, stage)
    finally:
        build_publisher.KIT, build_combined.KIT, field_followup.__file__, build_publisher.traverse, build_publisher.launchers = saved


_CAT = []
def _is_plane(unit):
    if not _CAT: _CAT.append(json.loads(zipfile.ZipFile(HERE / 'animation.rigs').read('catalog.json')))
    cat = _CAT[0]; hs = cat['units'].get(unit)
    return bool(hs) and cat['families'][hs[0]].get('donor') in PLANE_DONORS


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
    for d in (DLL, FIX_DLL):
        if d in override: del override[d]
        if d in names: gone.append(d)
    done, skipped, files, moved = [], {}, 0, {}
    if dev:
        rigs = zipfile.ZipFile(HERE / 'animation.rigs'); cat = json.loads(rigs.read('catalog.json'))
        out = Path(tempfile.mkdtemp(prefix='unit-anim-', dir=scratch))
        atexit.register(shutil.rmtree, out, True)   # 3 GB; until 31 Dec 2026 every dev model build left one behind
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
        kit = _kit(override, read, have, models, align, out)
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
        # Held from 0.9.11-dev.28 (Lateralus 5 Dec 22:2x "build a dev build without it"): its VfxHandler.Place sets
        # _parentLocalOffset on pooled effects and the game never clears it, so reused flashes, tracers and missile
        # exhausts can be placed rotated. A/B test; the kit's meshes and the pivots DLL stay.
        if kit.get('applied') and not FIX_DLL_HELD: override[FIX_DLL] = (HERE / 'FA099bAnimationFix.dll').read_bytes()
        override[SIDE] = (json.dumps({'align': align, 'moved': moved}, indent=1, ensure_ascii=False, sort_keys=True) + '\n').encode()
        gone = [n for n in gone if n not in override]
        drops[:] = [n for n in drops if n not in override]
    override[MJ] = (json.dumps(models, indent=1, ensure_ascii=False) + '\n').encode()
    drops[:] = sorted(set(drops) | set(gone))
    final = {n for n in (names | set(override)) - set(drops)}
    for e in models.values():
        for f in _files(e): assert FAM + f in final, ('unit animations: models.json names a missing file', f)
    if not dev: assert not [n for n in final if COPY.search(n) or n in (DLL, FIX_DLL, SIDE)], 'unit animation files left in a release/RC package'
    return {'units': len(done), 'files': files, 'originals_moved_out': len(moved), 'originals_restored': restored,
            'skipped': skipped, 'undone_entries': undone, 'removed_from_base': len(gone), 'kit_1_2_8': kit if dev else None}
