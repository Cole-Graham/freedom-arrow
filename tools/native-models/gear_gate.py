"""Aircraft battle models fly with gear up and bays shut, at every level. Osama 31 Dec 2026, 16:1x: "this is a standing rule that all battle models have their gears and bays up" (Virgil V708, V720). He had asked for it in November too; then
only the wheels came off and the wells stayed open, and nobody noticed, so a build now stops on it.
gear-clean.json: bundle name -> the files (sha256) that were measured closed and looked at from below. Every battle bundle that a unit of Type 16 (plane, drone) uses must be one of them; a new or changed model stops the build until it is entered.
"open": bundle name -> why, for models that are not done or not looked at. A dev build takes them; a release or an RC only when no card that can be picked uses the model (eight planes without a card lie in Models & music since 1.0.0). Helicopters are not in it: most of their wheels do not fold.
Measure and close: work/gear-1231 (pits.py looks straight from below for hollows that are closed all round and deeper than 8 cm; cure.py closes them).
gear_gate.py MODELS_PACKAGE_OR_FOLDER GAMEPLAY.bamod [--release]: the same check by hand"""
import hashlib, json
from pathlib import Path
LIST = Path(__file__).with_name('gear-clean.json')
PLANE = 16


def planes(units):
    """addresses, as in the bundle names, of the models that planes and drones use"""
    return {u['ModelFileName'].replace('/', '_').lower(): u.get('HUDName') or u.get('Name') for u in units.values() if isinstance(u, dict) and u.get('Type') == PLANE and (u.get('ModelFileName') or '').startswith('FA/')}


def carded(tables, unit_status):
    """addresses of the plane models a card uses that can be picked in the Armory"""
    shown = {i for i, s in tables['SpecializationsJson'].items() if s and s.get('ShowInHangar') and s.get('CountryId') != unit_status.TESTING}; used = unit_status.used(tables, shown)
    return set(planes({i: u for i, u in tables['Units'].items() if i in used}))


def gate(files, release, units, cards=None, book=None):
    """files: {name: bytes or a function returning bytes} of the native bundles in the build; cards: carded(), None = take every plane as used -> (problems, how many were checked)"""
    book = book or json.loads(LIST.read_text()); who = planes(units); problems, seen, n = [], set(), 0
    for name, blob in sorted(files.items()):
        key = name.rsplit('/', 1)[-1]; address = key.split('_assets_', 1)[-1].removesuffix('.bundle')
        if address not in who: continue
        n += 1; seen.add(address); digest = hashlib.sha256(blob() if callable(blob) else blob).hexdigest()
        if digest in book['clean'].get(key, []): continue
        if key in book['open'] and (not release or cards is not None and address not in cards): continue
        problems.append(f"{key} ({who[address]}): " + (f"still open: {book['open'][key]}" if key in book['open'] else 'this file was never checked for gear and open bays'))
    return problems, n


if __name__ == '__main__':
    import os, sys, zipfile
    sys.path.insert(0, str(Path(__file__).resolve().parents[1] / 'pla-specs')); import unit_labels, unit_status
    release = '--release' in sys.argv; src, game = [Path(a) for a in sys.argv[1:] if a != '--release']
    if src.is_dir(): files = {str(p.relative_to(src)): p.read_bytes for p in src.glob('UserData/FreedomArrow/Native/*/*.bundle')}
    else: z = zipfile.ZipFile(src); files = {i: (lambda i=i: z.read(i)) for i in z.namelist() if '/Native/' in i and i.endswith('.bundle')}
    g = zipfile.ZipFile(game); has = set(g.namelist()); t = unit_labels.tables(lambda n: g.read(n) if n in has else None, os.environ.get('FA_VANILLA', '/home/sam/tars/work/ba-dev/replicas/codex/work/build-inputs/vanilla-1.2.2.1'))
    cards = carded(t, unit_status); problems, n = gate(files, release, t['Units'], cards); print(n, 'aircraft battle models checked,', len(problems), 'problem(s)'); [print(' ', p) for p in problems]
    book = json.loads(LIST.read_text())['open']; here = {k.rsplit('/', 1)[-1] for k in files}; print('not finished or not looked at, let through', '(no card uses them):' if release else '(dev build):', ', '.join(sorted(k for k in book if k in here)) or 'none')
    sys.exit(bool(problems))
