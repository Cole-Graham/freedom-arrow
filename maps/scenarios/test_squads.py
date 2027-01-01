"""FA TEST Squads: do squads get INTO a held village (Osama 31 Dec 2026: "all the infantry is just running back and forth outside b in a cluster"; Virgil V840, V846 1). Bay of Winds, four villages: in each 4 squads, 2 TOW teams and a tank hold,
and a bot of ours with 20 squads and a tank stands 1,000 to 1,400 m before it. The places are houses in which squads stood for 30 s and more in 13 real matches on this map. The script does nothing: orders, the four arms and the
measuring are in the DLL (CommanderSquadTest.cs, by the scenario's name). Dev builds only, like test_smoke.py."""
import math, tempfile, uuid
from pathlib import Path
import common as C
NAME = 'FA TEST Squads'; GROUND = 100.0
# village: (its middle, the side ours come from in degrees as in CommanderSquadTest.cs, places of ours, places of his)
LANES = {
    'Bravo': ((5737, 2970), 337, [(6008, 2423), (6066, 2425), (6266, 2959), (6206, 3095), (6355, 3030), (6166, 2438), (6225, 3032), (6264, 3110), (5807, 2403), (6398, 3044), (5769, 2479), (6247, 3244), (6352, 3166), (6415, 3179), (6355, 2775), (5732, 2476), (6375, 2665), (6215, 3415), (5742, 2365), (6272, 2776)], [(5688, 2847), (5734, 2849), (5704, 2968), (5814, 2962), (5634, 2940), (5590, 2984)]),
    'Juliett': ((5274, 1725), 337, [(5679, 1429), (5834, 1701), (5924, 2017), (5856, 1373), (5770, 1429), (5871, 1952), (5825, 1637), (5822, 1427), (5566, 1311), (5899, 1906), (5858, 1874), (5733, 1223), (5737, 1330), (5893, 1692), (5800, 1961), (5710, 1974), (5679, 1323), (5884, 1628), (5863, 2020), (5763, 1885)], [(5396, 1797), (5241, 1670), (5293, 1672), (5396, 1662), (5410, 1722)]),
    'India': ((6877, 1646), 100, [(6297, 1951), (6241, 1956), (6352, 1836), (6416, 1941), (6344, 1876), (6239, 1842), (6450, 1994), (6316, 2014), (6469, 2210), (6458, 2136), (6254, 1883), (6196, 1875), (7267, 2132), (6814, 2168), (7171, 2151), (6615, 2215), (6624, 2302), (6728, 2288), (6606, 2156), (7357, 2159)], [(6852, 1615), (6885, 1793), (6825, 1526), (6817, 1712), (6984, 1721), (6871, 1502)]),
    'Golf': ((7493, 3348), 160, [(6846, 3122), (7074, 3050), (6999, 3012), (7480, 3914), (7471, 3871), (6934, 3510), (6935, 3455), (6935, 3655), (6895, 3685), (6975, 3095), (6801, 3159), (6971, 3058), (7021, 3079), (6984, 3431), (6993, 3323), (7450, 4008), (7443, 3941), (6953, 3512), (6928, 3679), (6988, 3701)], [(7379, 3401), (7389, 3454), (7420, 3242), (7468, 3387), (7545, 3212), (7352, 3325)]),
}
OURS = ['Mech. Riflemen MAAWS']*8+['Mech. Riflemen']*7+['Airborne']*5; HIS = ['Airborne', 'Mech. Riflemen MAAWS', 'TOW-2A', 'TOW-2A', 'Mech. Riflemen MAAWS', 'Airborne']      # squads of the battle for Bravo in match c62529d1, both sides
TANK, HIS_TANK = 'M1A2 Abrams', 'M1A2 SEP'

def build(T, version, out):
    U, M, O = T['Units'], T['ModificationsJson'], T['OptionsJson']; head, nodes, objects, meta = C.read_bascr(Path(__file__).resolve().parent/'bay_of_winds_3v3', 'layout'); goals = C.native_goals_out_of_reach
    who = {o['_dname']: o for o in objects if o.get('_type') == 13}; uid = max(o['_uid'] for o in objects); names = {}; n = 0
    def at(x, z, y=GROUND): v = dict(X=float(x), Y=float(y), Z=float(z)); C.mag(v); return v
    def find(name, kind):
        l = sorted(k for k, u in U.items() if (u.get('HUDName') or '').strip() == name and u.get('Type') == kind and u.get('CountryId') == 2 and not u.get('IsUnitModification')); assert l, (NAME, 'no unit', name); i = l[0]; items = []
        for m in sorted((m for m in M.values() if m['UnitId'] == i), key=lambda m: (m.get('Order', 0), m['Id'])):
            l = sorted((o for o in O.values() if o['ModificationId'] == m['Id']), key=lambda o: (o.get('Order', 0), o['Id']))
            if l: items.append({'mod': m['Id'], 'opt': next((o for o in l if o.get('IsDefault')), l[0])['Id']})
        return i, items
    def put(name, kind, player, x, z, look):
        nonlocal uid, n
        i, items = names.setdefault(name, find(name, kind)); uid += 1; n += 1; a = math.radians(90-look)/2
        objects.append({'uid': i, 'visible': True, 'mods': {'items': items, 'skin': 0}, 'group': '', 'player': {'id': who[player]['_uid'], 'type': 13}, 'isPartOfDeck': True, 'cacpureNearBuilt': False, 'CargoGroup': '', 'way_type': 91, 'imrtl': True, 'hp': 100.0, 'holdFire': False,
            'PercentOfAmmo': 100, 'CriticalEffects': {'Optics': 0, 'Mobility': 0, 'Targeting': 0, 'Loading': 0, 'HasValues': False}, 'PresenceProbability': 100, 'pos': at(x, z), 'rotate': {'X': 0.0, 'Y': math.sin(a), 'Z': 0.0, 'W': math.cos(a)},
            'scale': {'X': 1.0, 'Y': 1.0, 'Z': 1.0, 'SqrMagnitude': 3.0}, 'v': 2, '_uid': uid, '_type': 1, '_dname': f'{name} [{i}]'})
    objects[:] = [o for o in objects if o.get('_type') != 1 and not (o.get('_type') == 15 and o['_dname'] not in LANES)]      # no Humvees at the spawns, only the four villages
    for o in objects:
        if o.get('_type') == 15: o['hudText'] = o['_dname']
    assert {o['_dname'] for o in objects if o.get('_type') == 15} == set(LANES)
    for lane, (zone, ((cx, cz), side, ours, his)) in enumerate(LANES.items()):
        a = math.radians(side); dx, dz = math.cos(a), math.sin(a); assert len(ours) == len(OURS), zone; his = [*his, *((cx-20, cz-20*k) for k in range(len(HIS)-len(his)))]
        for name, (x, z) in zip(OURS, ours): put(name, 2, f'Alpha Player {lane+1}', x, z, side+180)
        for name, (x, z) in zip(HIS, his): put(name, 2, 'Bravo Player 1', x, z, side)
        put(TANK, 4, f'Alpha Player {lane+1}', cx+660*dx, cz+660*dz, side+180); put(HIS_TANK, 4, 'Bravo Player 1', cx-60*dx, cz-60*dz, side)
    bots = {f'Alpha Player {k}' for k in range(1, 5)} | {'Bravo Player 1'}      # he takes the slot of Alpha Player 5 and looks on
    for name, o in who.items(): o['isBot'] = name in bots
    for t in meta.get('teams', []):
        for s in t.get('slots', []): s['bot'] = s['playerName'] in bots
    nodes['b'], nodes['c'] = [dict(v=0, nnKey='start', px=0.0, py=0.0, id=1, rtpt=True, props_v2=[dict(k='Start', v='True', t=2)])], []; C.add_camera(objects, 'Alpha team', 'Camera A', dict(X=6400, Y=GROUND, Z=2400), dict(X=5737, Y=GROUND, Z=2970)); head['editorCamPos'] = at(6300, 2500, 700)
    C.stamp(head, meta, NAME, str(uuid.uuid5(uuid.NAMESPACE_URL, NAME)), f'Freedom Arrow {version}: four bots, each with 20 squads and a tank, attack a village that 4 squads, 2 TOW teams and a tank hold. Four settings of the squads at once, a log line every 5 s. It takes 13 minutes, nothing to do. Start it 8 times.', 'BA Codex', 0, False)
    C.native_goals_out_of_reach = lambda *a: None      # no conquest in it
    try: C.write(out, NAME, head, objects, nodes, meta)
    finally: C.native_goals_out_of_reach = goals
    print(f'{NAME}: {n} units in {len(LANES)} villages ({", ".join(LANES)})')

def files(T, version):
    """{path in the package: bytes}"""
    with tempfile.TemporaryDirectory() as d:
        build(T, version, Path(d)); return {'UserData/FreedomArrow/scenarios/'+f.relative_to(d).as_posix(): f.read_bytes() for f in Path(d).rglob('*') if f.is_file()}
