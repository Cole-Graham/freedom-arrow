"""Model performance gate (Lateralus 19 Dec 2026: "we need a system that prevents anyone working on models or new units from
re-introducing these performance problems"). Checks every native model bundle in a model build against the budget in
perf_budget.json and returns one line per problem. package.py runs it on model builds and stops the build on any problem.

What it checks, per bundle with a unit model (the largest LODGroup):
- seats:   passenger seat placeholders (UnitSeatAnimation 2) - 0.9.14: 31 hidden seats cost ~1.8 ms/frame in the 162-unit test.
- levels:  the last detail level has at most far_pieces pieces (native_pack.py adds a one-piece far level) - dev.14.
- pieces:  renderers per level 0-2 within the budget for the unit's model (default or per-model limit) - dev.13 packing.
- pivots:  animated parts (FAA| wheels, doors, guns) per model within the budget - each is written every frame (dev.15/16).
- aim:     no two parts that aim at each other (31 Dec 2026, 240 Warriors 54.9 -> 91.8 fps without them), unless aim-pairs.json leaves the model its pairs with a reason.
- packed:  the bundle is the packed copy pinned in pack_inputs.json (a new or changed model that skipped native_pack.py fails).
- tris, textures (Lateralus 27 Dec 2026: "Yes 1.25x sounds good"): triangles of detail level 0 and the memory of the textures the model
  draws, each at most battle.factor x the vanilla median of the unit's Role. Models that were over on 27 Dec 2026 are in battle.known_over
  with their numbers: they pass as long as they do not get heavier.
- soldiers (set INF, 28 Dec 2026): infantry has no unit row, Role or packed copy, so soldier_check applies instead: three detail levels of one
  piece each, triangles within soldier.tris and the sheets of one man within soldier.tex_mib (perf_budget.json).
Exceptions live in perf_budget.json "exempt" with a reason and who approved it (Osama or Lateralus)."""
import json, struct, re, collections, sys, hashlib
from pathlib import Path
import UnityPy
sys.path.insert(0, str(Path(__file__).parent))
import aim_pairs

HERE = Path(__file__).parent
SUFFIX = re.compile(r'_L\d$')
ROLE_MIB = json.loads((HERE / 'arsenal-budget.json').read_text())['role_mib']   # vanilla texture median per Role, MiB: one list for the Arsenal and the battle limit

def measure(blob):
    env = UnityPy.load(blob); objs = {o.path_id: o for o in env.objects}
    lods = [o for o in objs.values() if o.type.name == 'LODGroup']
    if not lods: return None
    name = lambda o: objs[o.read_typetree()['m_GameObject']['m_PathID']].read().m_Name; part = lambda o: name(o).startswith('FAO_')   # an armour part (BuildRocNative.AddParts)
    ours = lambda o: any(name(q).startswith('FAM_') for x in o.read().m_LODs for q in [objs.get(e.renderer.m_PathID) for e in x.renderers] if q is not None)
    body = [o for o in lods if ours(o)] if any(map(part, lods)) else []   # with parts: the body is the group with our FAM_ pieces, not the part with more pieces (M60A3 TTS)
    lod = max(body or lods, key=lambda o: sum(len(x.renderers) for x in o.read().m_LODs))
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
    tris, tex = weight(objs, t)
    looks = [o for o in lods if o.path_id != lod.path_id and part(o)]
    pairs = [] if aim_pairs.model(objs) in aim_pairs.LIST['leave'] else [f'{a} <-> {b}' for *_, a, b in aim_pairs.find(objs)]
    return dict(aim=pairs, levels=len(per), pieces=per, seats=seats, pivots=len(pivots), tris=tris, tex_mib=tex, all_looks_mib=weight(objs, {'m_LODs': [x for o in [lod, *looks] for x in o.read_typetree()['m_LODs']]})[1] if looks else tex)

def weight(objs, lod):
    """(triangles on detail level 0, MiB in memory of the textures the model's renderers draw on any level). The sheets of the hidden vanilla
    stand-in and of the wreck are in the bundle too; they are not counted."""
    tris = 0; mats = set(); tex = set(); size = 0
    for i, level in enumerate(lod['m_LODs']):
        for e in level['renderers']:
            r = objs.get(e['renderer']['m_PathID'])
            if r is None: continue
            d = r.read_typetree(); mats |= {m['m_PathID'] for m in d['m_Materials']}
            if i: continue
            mesh = d.get('m_Mesh', {}).get('m_PathID')   # skinned; else from the MeshFilter beside it
            if mesh is None:
                go = objs[d['m_GameObject']['m_PathID']].read_typetree()
                f = [objs[c['component']['m_PathID']] for c in go['m_Component'] if c['component']['m_PathID'] in objs]
                mesh = next((c.read_typetree()['m_Mesh']['m_PathID'] for c in f if c.type.name == 'MeshFilter'), None)
            if mesh in objs: tris += sum(s['indexCount'] for s in objs[mesh].read_typetree()['m_SubMeshes'])//3
    for m in mats & objs.keys():
        for _, v in objs[m].read_typetree()['m_SavedProperties']['m_TexEnvs']: tex.add(v['m_Texture']['m_PathID'])
    for p in tex & objs.keys():
        d = objs[p].read(); size += d.m_CompleteImageSize or d.m_StreamData.size
    return tris, round(size/2**20, 2)

def limits(name, roles, battle):
    """(triangle limit, texture limit in MiB) for a bundle; None = no median. A model several units use gets its highest role limit."""
    key = name.rsplit('/', 1)[-1][:-len('.bundle')].split('_assets_', 1)[-1]
    rs = [str(r) for r in roles.get(key, ())]
    top = lambda t: max((t[r] for r in rs if r in t), default=None)
    return tuple(None if v is None else v*battle['factor'] for v in (top(battle['role_tris']), top(ROLE_MIB)))

def check(name, m, budget, packed_ok, roles=None):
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
    if m['aim']: bad('aim', f"parts that aim at each other: {', '.join(m['aim'])} - a model on the base game's M2A2 or a gun brings them, they cost frames (aim_pairs.py). Name it in aim-pairs.json: off, or leave with a reason")
    if m['pivots'] > lim['pivots']: bad('pivots', f"{m['pivots']} animated parts (limit {lim['pivots']}) - each one is moved every frame")
    if roles is not None:
        b = budget['battle']; known = b['known_over'].get(key, {}); lt, lm = limits(name, roles, b)
        if lt and m['tris'] > max(lt, known.get('tris', 0)):
            bad('tris', f"{m['tris']} battle triangles (limit {max(lt, known.get('tris', 0)):.0f}) - cut detail level 0")
        if lm and m['tex_mib'] > max(lm, known.get('tex_mib', 0)) + 0.01:
            bad('textures', f"{m['tex_mib']} MiB of battle textures (limit {max(lm, known.get('tex_mib', 0)):.1f}) - halve the battle (_lo) sheets, masks first")
    if not packed_ok: bad('packed', "not the packed copy pinned in pack_inputs.json - run native_pack.py and update the pins")
    return out

def soldier_check(files, budget):
    """Set INF: prefab bundles name meshes, sheets and materials in bundles of their own, so the whole set is read as one."""
    lim = budget['soldier']; out, report = [], {}; blobs = {n: (b() if callable(b) else b) for n, b in files.items()}
    env = UnityPy.Environment(); [env.load_file(b, name=n.rsplit('/', 1)[-1]) for n, b in blobs.items()]
    for n in sorted(blobs):
        objs = {o.path_id: o for o in UnityPy.load(blobs[n]).objects}; lods = [o for o in objs.values() if o.type.name == 'LODGroup']
        if not lods: continue
        root = next(o for o in env.objects if o.type.name == 'LODGroup' and o.path_id == lods[0].path_id and o.assets_file.name == lods[0].assets_file.name); key = n.rsplit('/', 1)[-1]; tris, sheets = [], {}
        for level in root.read().m_LODs:
            rs = [e.renderer.read() for e in level.renderers]; tris.append(sum(sum(x.indexCount for x in r.m_Mesh.read().m_SubMeshes) // 3 for r in rs))
            if len(rs) != 1: out.append(f'{key}: {len(rs)} pieces on a detail level (limit 1)')
            for r in rs:
                for m in r.m_Materials:
                    for _, v in m.read().m_SavedProperties.m_TexEnvs:
                        if v.m_Texture.m_PathID: t = v.m_Texture.read(); sheets[t.m_Name] = t.m_CompleteImageSize or t.m_StreamData.size
        mib = round(sum(sheets.values()) / 2**20, 2); report[n] = dict(levels=len(tris), soldier_tris=tris, tex_mib=mib, sheets=len(sheets))
        if len(tris) != len(lim['tris']) or any(t > l for t, l in zip(tris, lim['tris'])): out.append(f"{key}: triangles {tris} (limit {lim['tris']})")
        if not sheets or mib > lim['tex_mib']: out.append(f"{key}: {mib} MiB in {len(sheets)} sheets (limit {lim['tex_mib']})")
    return out, report

def unit_roles(units):
    """units.json rows -> {native address as in the bundle name: Roles of the units that use it}"""
    out = collections.defaultdict(set)
    for u in units.values():
        a = isinstance(u, dict) and u.get('ModelFileName') or ''
        if a.startswith('FA/'): out[a.replace('/', '_').lower()].add(u.get('Role'))
    return out

def gate(files, release=False, units=None):
    """files: {name: bytes or a function returning bytes} of native battle .bundle files in the build. units: the build's units.json rows, for
    the triangle and texture limits per Role (None = these two are not checked). Returns (problems, report)."""
    roles = None if units is None else unit_roles(units)
    budget = json.loads((HERE / 'perf_budget.json').read_text())
    pins = json.loads((HERE / 'pack_inputs.json').read_text())
    if release: pins.update(json.loads((HERE / 'pack_inputs_release.json').read_text()))   # release sets: own packed copies, see native_pack.package_delta
    inf = {n: b for n, b in files.items() if n.split('/')[3] == 'INF'}; problems, report = soldier_check(inf, budget) if inf else ([], {})
    for name, blob in sorted(files.items()):
        if name in inf: continue
        key = name.rsplit('/', 1)[-1]; own = budget['battle']['known_over'].get(key.replace('_armory.bundle', '.bundle'), {})
        if 'armory' in key and 'armory_mib' not in own: continue   # Armory-only models are never in a battle; arsenal_budget.py limits them before they are built
        if callable(blob): blob = blob()
        m = measure(blob)
        if m is None: continue
        # Exceptions with a ceiling of their own (Virgil V559, 30 Dec 2026): a model with armour parts holds the sheets of all its looks at once
        if 'armory' in key:
            if m['all_looks_mib'] > own['armory_mib'] + 0.05: problems.append(f"{key}: {m['all_looks_mib']} MiB of Armory textures (its own ceiling {own['armory_mib']})")
            continue
        if 'all_looks_mib' in own and m['all_looks_mib'] > own['all_looks_mib'] + 0.05: problems.append(f"{key}: {m['all_looks_mib']} MiB of battle textures in all its looks (its own ceiling {own['all_looks_mib']})")
        target = pins.get(name, [None, None])[1]
        packed_ok = target is not None and hashlib.sha256(blob).hexdigest() == target
        report[name] = m
        if roles is not None and None in limits(name, roles, budget['battle']): m['no_limit'] = True   # no unit row uses it, or its Role has no vanilla median
        problems += check(name, m, budget, packed_ok, roles)
    return problems, report

if __name__ == '__main__':
    # python perf_gate.py <game or package root> [report.json] [--release]   (reads UserData/FreedomArrow/Native/*/*.bundle)
    release = '--release' in sys.argv
    if release: sys.argv.remove('--release')
    root = Path(sys.argv[1])
    files = {str(p.relative_to(root)): p.read_bytes for p in sorted(root.glob('UserData/FreedomArrow/Native/*/*.bundle'))}
    uj = root/'UserData/FreedomArrow/constants/units.json'   # a gameplay package or a game folder has it; a Models & music package has not
    problems, report = gate(files, release, json.loads(uj.read_text()) if uj.is_file() else None)
    if not uj.is_file(): print('no units.json under', root, '- triangles and textures are not checked')
    if len(sys.argv) > 2: Path(sys.argv[2]).write_text(json.dumps(report, indent=1))
    print(f'checked {len(report)} model bundles, {len(problems)} problem(s)')
    for p in problems: print('  ' + p)
    sys.exit(1 if problems else 0)
