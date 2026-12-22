"""Model performance gate (Lateralus 19 Dec 2026: "we need a system that prevents anyone working on models or new units from
re-introducing these performance problems"). Checks every native model bundle in a model build against the budget in
perf_budget.json and returns one line per problem. package.py runs it on model builds and stops the build on any problem.

What it checks, per bundle with a unit model (the largest LODGroup):
- seats:   passenger seat placeholders (UnitSeatAnimation 2) - 0.9.14: 31 hidden seats cost ~1.8 ms/frame in the 162-unit test.
- levels:  the last detail level has at most far_pieces pieces (native_pack.py adds a one-piece far level) - dev.14.
- pieces:  renderers per level 0-2 within the budget for the unit's model (default or per-model limit) - dev.13 packing.
- pivots:  animated parts (FAA| wheels, doors, guns) per model within the budget - each is written every frame (dev.15/16).
- packed:  the bundle is the packed copy pinned in pack_inputs.json (a new or changed model that skipped native_pack.py fails).
Exceptions live in perf_budget.json "exempt" with a reason and who approved it (Osama or Lateralus)."""
import json, struct, re, collections, sys, hashlib
from pathlib import Path
import UnityPy

HERE = Path(__file__).parent
SUFFIX = re.compile(r'_L\d$')

def measure(blob):
    env = UnityPy.load(blob); objs = {o.path_id: o for o in env.objects}
    lods = [o for o in objs.values() if o.type.name == 'LODGroup']
    if not lods: return None
    lod = max(lods, key=lambda o: sum(len(x.renderers) for x in o.read().m_LODs))
    t = lod.read_typetree()
    per = [sum(1 for e in L['renderers'] if e['renderer']['m_PathID'] in objs) for L in t['m_LODs']]
    seats = 0; pivots = set()
    for o in objs.values():
        if o.type.name == 'MonoBehaviour':
            raw = o.get_raw_data()
            if b'UnitSeatAnimation' not in raw and len(raw) > 4096: continue
            try:
                if o.read_typetree().get('UnitSeatAnimation') == 2: seats += 1
            except Exception: pass
        elif o.type.name == 'GameObject':
            n = o.read().m_Name
            if n.startswith('FAM_FAA|'): pivots.add(SUFFIX.sub('', n[4:]))
    return dict(levels=len(per), pieces=per, seats=seats, pivots=len(pivots))

def check(name, m, budget, packed_ok):
    key = name.rsplit('/', 1)[-1]
    if name.split('/')[3] in budget.get('exempt_sets', {}): return []
    ex = budget['exempt'].get(key, {})
    lim = dict(budget['limits']); lim.update(budget['per_model'].get(key, {}))
    out = []
    def bad(rule, text):
        if rule not in ex: out.append(f"{key}: {text}")
    if m['seats'] > lim['seats']: bad('seats', f"{m['seats']} passenger seat placeholder(s) (limit {lim['seats']}) - run tools/native-models/native_pack.py")
    if m['pieces'][-1] > lim['far_pieces']:
        bad('levels', f"{m['levels']} detail levels, the last one {m['pieces'][-1]} pieces (limit {lim['far_pieces']}: native_pack.py adds a one-piece far level)")
    for i, p in enumerate(m['pieces'][:3]):
        if p > lim['pieces'][i]: bad('pieces', f"{p} pieces on detail level {i} (limit {lim['pieces'][i]}) - merge parts or run native_pack.py")
    if m['pivots'] > lim['pivots']: bad('pivots', f"{m['pivots']} animated parts (limit {lim['pivots']}) - each one is moved every frame")
    if not packed_ok: bad('packed', "not the packed copy pinned in pack_inputs.json - run native_pack.py and update the pins")
    return out

def gate(files, release=False):
    """files: {name: bytes or a function returning bytes} of native battle .bundle files in the build. Returns (problems, report)."""
    budget = json.loads((HERE / 'perf_budget.json').read_text())
    pins = json.loads((HERE / 'pack_inputs.json').read_text())
    if release: pins.update(json.loads((HERE / 'pack_inputs_release.json').read_text()))   # release sets: own packed copies, see native_pack.package_delta
    problems, report = [], {}
    for name, blob in sorted(files.items()):
        if 'armory' in name.rsplit('/', 1)[-1]: continue   # Armory-only models are never in a battle
        if callable(blob): blob = blob()
        m = measure(blob)
        if m is None: continue
        target = pins.get(name, [None, None])[1]
        packed_ok = target is not None and hashlib.sha256(blob).hexdigest() == target
        report[name] = m
        problems += check(name, m, budget, packed_ok)
    return problems, report

if __name__ == '__main__':
    # python perf_gate.py <game or package root> [report.json] [--release]   (reads UserData/FreedomArrow/Native/*/*.bundle)
    release = '--release' in sys.argv
    if release: sys.argv.remove('--release')
    root = Path(sys.argv[1])
    files = {str(p.relative_to(root)): p.read_bytes for p in sorted(root.glob('UserData/FreedomArrow/Native/*/*.bundle'))}
    problems, report = gate(files, release)
    if len(sys.argv) > 2: Path(sys.argv[2]).write_text(json.dumps(report, indent=1))
    print(f'checked {len(report)} model bundles, {len(problems)} problem(s)')
    for p in problems: print('  ' + p)
    sys.exit(1 if problems else 0)
