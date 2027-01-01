"""FA TEST Smoke: the measuring part of the smoke test (Osama 31 Dec 2026, 21:11: "the mortar should try to smoke retreating vehicles and enemy atgm positions"; 21:24: "the smallest salvo is usually enough. He can also do smoke walls too right?";
Virgil V785, V791, V792). Five mortars and a howitzer with smoke shells on the flat strip of Airport, one lane of 460 m each, all firing west over empty ground. The script does nothing: the orders and the measuring are in the DLL
(CommanderSmokeTest.cs, by the scenario's name). Dev builds only, like test_turrets.py."""
import tempfile, uuid
from pathlib import Path
import common as C
NAME = 'FA TEST Smoke'; X, Z0, LANE, STEP = 5160.0, 3950.0, 230.0, 14.0; GROUND = 100.0
GUNS = [('2S31 Vena', 3), ('M1064A3', 2), ('MT-LB Mortar', 1), ('PLA Lynx CS-SM8 81 mm Mortar', 2), ('PLA Catalogue PLL-09', 5), ('M109A7 Paladin', 4)]
BTR, EYES = 474, (50, 100, 150, 200, 300, 400, 550, 700)      # vehicles without ammunition: one enemy, ours 100 to 1,400 m from it, to see who sees whom with and without a cloud (Virgil V802 1)
# the guns: so many of each that the smoke shells last for 16 jobs, 40 a lane

def build(T, version, out):
    U, M, O = T['Units'], T['ModificationsJson'], T['OptionsJson']; head, nodes, objects, meta = C.read_bascr(Path(__file__).resolve().parent/'airport_4v4', 'layout'); goals = C.native_goals_out_of_reach
    own = next(o['_uid'] for o in objects if o.get('_type') == 13 and o['_dname'] == 'Alpha Player 1'); uid = max(o['_uid'] for o in objects); look = next(o for o in objects if o.get('_type') == 6 and o['_dname'] == 'Cam look at alpha'); names = []
    def at(x, y, z): v = dict(X=float(x), Y=float(y), Z=float(z)); C.mag(v); return v
    foe = next(o['_uid'] for o in objects if o.get('_type') == 13 and o['_dname'] == 'Bravo Player 1')
    def put(i, items, label, player, x, z, face, group=''):
        nonlocal uid
        uid += 1; s, c = face; objects.append({'uid': i, 'visible': True, 'mods': {'items': items, 'skin': 0}, 'group': group, 'player': {'id': player, 'type': 13}, 'isPartOfDeck': True, 'cacpureNearBuilt': False, 'CargoGroup': '', 'way_type': 91, 'imrtl': True, 'hp': 100.0, 'holdFire': True,
            'PercentOfAmmo': 100 if group else 0, 'CriticalEffects': {'Optics': 0, 'Mobility': 0, 'Targeting': 0, 'Loading': 0, 'HasValues': False}, 'PresenceProbability': 100, 'pos': at(x, GROUND, z), 'rotate': {'X': 0.0, 'Y': s, 'Z': 0.0, 'W': c},
            'scale': {'X': 1.0, 'Y': 1.0, 'Z': 1.0, 'SqrMagnitude': 3.0}, 'v': 2, '_uid': uid, '_type': 1, '_dname': f'{label} [{i}]'})
    W_, E_ = (-2**-.5, 2**-.5), (2**-.5, 2**-.5)
    put(BTR, [], 'looked at', foe, X-500, Z0, E_)      # on the 1,000 m target of the first lane
    for d in EYES: put(BTR, [], 'eyes', own, X-500+d, Z0-25, W_)
    for lane, (name, n) in enumerate(GUNS):
        i = min(k for k, u in U.items() if (u.get('Name') or '').strip() == name and u.get('Type') == 4); items = []; names.append(U[i]['HUDName'].strip())
        for m in sorted((m for m in M.values() if m['UnitId'] == i), key=lambda m: (m.get('Order', 0), m['Id'])):
            l = sorted((o for o in O.values() if o['ModificationId'] == m['Id']), key=lambda o: (o.get('Order', 0), o['Id']))
            if l: items.append({'mod': m['Id'], 'opt': next((o for o in l if o.get('IsDefault')), l[0])['Id']})
        for k in range(n): put(i, items, names[-1], own, X+STEP*k, Z0+LANE*lane, W_, f'Lane {lane+1}')
    nodes['b'], nodes['c'] = [dict(v=0, nnKey='start', px=0.0, py=0.0, id=1, rtpt=True, props_v2=[dict(k='Start', v='True', t=2)])], []; objects[:] = [o for o in objects if o.get('_type') != 15]; mid = Z0+LANE*(len(GUNS)-1)/2; look['pos'] = at(X-500, GROUND, mid)
    for o in objects:
        if o.get('_type') == 18 and o['_dname'] == 'Camera A': o['pos'] = at(X+250, GROUND, mid); o['height'] = 700.0
        if o.get('_type') == 13: o['isBot'] = False
    head['editorCamPos'] = at(X+500, 700, mid)
    C.stamp(head, meta, NAME, str(uuid.uuid5(uuid.NAMESPACE_URL, NAME)), f'Freedom Arrow {version}: {", ".join(names)} lay smoke at 500 to 2,000 m, as one cloud, as walls of 160 and 320 m and with a single shell. The times are written to the log. It takes 15 minutes, nothing to do.', 'BA Codex', 0, False)
    for t in meta.get('teams', []):
        for s in t.get('slots', []): s['bot'] = False
    C.native_goals_out_of_reach = lambda *a: None      # no conquest in it
    try: C.write(out, NAME, head, objects, nodes, meta)
    finally: C.native_goals_out_of_reach = goals
    print(f'{NAME}: {sum(n for _, n in GUNS)} guns in {len(GUNS)} lanes ({", ".join(names)})')

def files(T, version):
    """{path in the package: bytes}"""
    with tempfile.TemporaryDirectory() as d:
        build(T, version, Path(d)); return {'UserData/FreedomArrow/scenarios/'+f.relative_to(d).as_posix(): f.read_bytes() for f in Path(d).rglob('*') if f.is_file()}
