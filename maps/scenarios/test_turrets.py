"""FA TEST Chinese turrets and FA TEST Vanilla twin: the same battle twice, once with the Chinese vehicles whose turrets turn since 1.0.1-dev.9, once with base-game vehicles of the same kind on the same places (Osama 31 Dec 2026, 20:33:
"use the new animated Chinese units in a test scenario and spawn vanilla units that are similar to test performance. You'll probably need several of each unit to simulate large game"; Virgil V775). Dev builds only, like test_aircraft.py.
220 vehicles in five mixed bodies of 44 on the flat strip of Airport, 100 targets and 8 helicopters that do not shoot. A third of the targets cannot be destroyed, so the firing lasts; ammunition does not run out.
The script: start -> endless ammunition; after STAND seconds one move order for each body, DRIVE units to the north past more targets. No zones, no bots, no clock."""
import random, tempfile, uuid
from pathlib import Path
import common as C
PAIRS = [  # Chinese unit, its loadout (None = the card as it comes), base-game vehicle
    ('PLA ZTZ-99A', None, 'T-90M'), ('PLA ZTZ-99A', 'GL-6 APS', 'M1A2 SEP v2'), ('PLA ZTZ-99A', 'ZTZ-99B2', 'M1A2 SEP v3'), ('PLA ZTZ-96B', 'GL-6 APS', 'T-72B3'), ('PLA ZTZ-98', None, 'T-80U'), ('PLA ZTZ-59D', None, 'M60A1'),
    ('PLA ZTD-05', None, 'Sprut-SD'), ('PLA VU-T10', None, 'Uran-9'), ('PLA ZRZ-100', None, 'Type-X RCV'), ('PLA HQ-13 SHORAD', None, 'M6 Linebacker'), ('PLA CSK-181 Transport', None, 'Tigr')]
NAMES = ('FA TEST Chinese turrets', 'FA TEST Vanilla twin'); EACH = 20; STAND = 125; DRIVE = 850.0; GROUND = 100.0   # the strip x 4842-5492, z 3900-5100 is flat (nav grid)
CX, Z0, STEP = 5160.0, 3910.0, 14.0; BODIES = [(-85, 35), (85, 35), (0, 170), (-85, 305), (85, 305)]; BTR, MI24 = 474, 475
ROT = {'N': (0.0, 1.0), 'W': (-2**-.5, 2**-.5), 'E': (2**-.5, 2**-.5)}

def cards(T, twin):
    """[(unit id, [(modification, option)], name, model)] of the eleven, in the order of PAIRS"""
    U, M, O = T['Units'], T['ModificationsJson'], T['OptionsJson']; out = []
    for name, load, base in PAIRS:
        i = min(k for k, u in U.items() if (u.get('HUDName') if twin else u.get('Name') or '').strip() == (base if twin else name) and u.get('Type') == 4 and not u.get('IsUnitModification')); pick = []; model = U[i]['ModelFileName']; hud = U[i]['HUDName'].strip()
        for m in sorted((m for m in M.values() if m['UnitId'] == i), key=lambda m: (m.get('Order', 0), m['Id'])):
            l = sorted((o for o in O.values() if o['ModificationId'] == m['Id']), key=lambda o: (o.get('Order', 0), o['Id']))
            if not l: continue
            o = next((o for o in l if o.get('IsDefault')), l[0])
            if load and not twin:
                o = min((o for o in l if (o.get('UIName') or '').startswith(load)), key=lambda o: len(o['UIName'])); r = U[o['ReplaceUnitId']]; model, hud = r['ModelFileName'], r['HUDName'].strip()
            pick.append((m['Id'], o['Id']))
        assert model.startswith('FA/') != twin, (name, base, model, 'a vehicle of the wrong side'); out.append((i, pick, hud, model))
    return out

def build(T, version, out, twin, name=None, more=None):
    """more(rows, objects, look, at, block, wire, start): extra blocks, for a copy that takes pictures"""
    name = name or NAMES[twin]; L = cards(T, twin); head, nodes, objects, meta = C.read_bascr(Path(__file__).resolve().parent/'airport_4v4', 'layout'); goals = C.native_goals_out_of_reach
    pl = {o['_dname']: o['_uid'] for o in objects if o.get('_type') == 13}; own, foe = pl['Alpha Player 1'], pl['Bravo Player 1']; uid = max(o['_uid'] for o in objects); rows = []
    look = next(o for o in objects if o.get('_type') == 6 and o['_dname'] == 'Cam look at alpha')
    def at(x, y, z): v = dict(X=float(x), Y=float(y), Z=float(z)); C.mag(v); return v
    def put(unit, items, label, x, z, face, group='', target=False, immortal=False):
        nonlocal uid
        uid += 1; s, c = ROT[face]; rows.append((uid, unit, label, x, z, group))
        objects.append({'uid': unit, 'visible': True, 'mods': {'items': [{'mod': m, 'opt': o} for m, o in items], 'skin': 0}, 'group': group, 'player': {'id': foe if target else own, 'type': 13}, 'isPartOfDeck': True, 'cacpureNearBuilt': False, 'CargoGroup': '', 'way_type': 91,
            'imrtl': immortal, 'hp': 100.0, 'holdFire': target, 'PercentOfAmmo': 0 if target else 100, 'CriticalEffects': {'Optics': 0, 'Mobility': 0, 'Targeting': 0, 'Loading': 0, 'HasValues': False}, 'PresenceProbability': 100,
            'pos': at(x, GROUND, z), 'rotate': {'X': 0.0, 'Y': s, 'Z': 0.0, 'W': c}, 'scale': {'X': 1.0, 'Y': 1.0, 'Z': 1.0, 'SqrMagnitude': 3.0}, 'v': 2, '_uid': uid, '_type': 1, '_dname': f'{label} [{unit}]'})
    mix = random.Random(775); tags = []      # the same mix in both scenarios
    for b, (dx, dz) in enumerate(BODIES):
        kinds = [k for k in range(len(PAIRS)) for _ in range(EACH//len(BODIES))]; mix.shuffle(kinds)
        for n, k in enumerate(kinds): i, items, hud, _ = L[k]; put(i, items, hud, CX+dx+(n % 8-3.5)*STEP, Z0+dz+(n//8-2.5)*STEP, 'N', f'Body {b+1}')
        uid += 1; tags.append(uid); objects.append(dict(look, pos=at(CX+dx, GROUND, Z0+dz+DRIVE), _uid=uid, _dname=f'Goal {b+1}'))
    for sg, f in ((-1, 'E'), (1, 'W')):
        for r in range(10):
            for k in range(3): put(BTR, [], 'target', CX+sg*(235+15*k), Z0+r*35+17*(k % 2), f, target=True)                          # can be destroyed
            put(BTR, [], 'target that lasts', CX+sg*290, Z0+r*35+8, f, target=True, immortal=True)
        for z in (4350, 4400, 4450, 4500, 4550, 4780, 4840, 4900, 4960, 5020): put(BTR, [], 'target that lasts', CX+sg*190, z, f, target=True, immortal=True)   # along the way
        for z in (4000, 4200, 4500, 4900): put(MI24, [], 'air target', CX+sg*320, z, f, target=True, immortal=True)
    B, K = [], []
    def block(key, x, y, v=0, **p): B.append(dict(v=v, nnKey=key, px=float(x), py=float(y), id=len(B)+1, rtpt=True, props_v2=[dict(k=k, t=t) if a is None else dict(k=k, v=str(a), t=t) for k, (a, t) in p.items()])); return len(B)
    def wire(a, pin, b, pout): K.append(dict(a=a, b=b, c=pin, d=pout, e=b))
    start = block('start', -1200, 0, Start=('True', 2)); wait = block('delay', -800, 0, Time=(STAND, 1), igGmSp=('True', 1)); wire(wait, 'in2', start, 'flow')
    for b, t in enumerate(tags):
        am = block('nSetAmmoV2', -800, -200-180*b, gr=(f'Body {b+1}', 1), ammo=(100, 1), infAmmo=('True', 1), unitTrgt=('c0', 3), ammoType=('Any', 3), ammoName=(None, 3)); wire(am, 'in', start, 'flow')
        mv = block('moveSimple', -400, 300*b, targetTag=(f'c{t}', 1), AggressiveRadius2=('0:0:0', 1), forUnit2=('c0', 3), forGroup2=(f'Body {b+1}', 3), pathType=('Normal', 3), moveAttack=('False', 3), atDest=('Nothing', 3), orderq=('False', 3), lt=(-1, 3), bl=('False', 3)); wire(mv, 'in2', wait, 'out2')
    if more: more(rows, objects, look, at, block, wire, start)
    nodes['b'], nodes['c'] = B, K; objects[:] = [o for o in objects if o.get('_type') != 15]; look['pos'] = at(CX, GROUND, Z0+120)
    for o in objects:
        if o.get('_type') == 18 and o['_dname'] == 'Camera A': o['pos'] = at(CX, GROUND, Z0-90); o['height'] = 140.0
        if o.get('_type') == 13: o['isBot'] = False
    head['editorCamPos'] = at(CX, 600, Z0-500); own_ = [r for r in rows if r[5]]; kinds = ', '.join(dict.fromkeys(l[2] for l in L))
    what = f'Freedom Arrow {version}: {len(own_)} vehicles, {EACH} of each: {kinds}. They fire at targets west and east of them for two minutes, then all of them drive north. The targets do not shoot. '+('Base-game vehicles on the same places as in "'+NAMES[0]+'", to compare the frame rate.' if twin else 'To look at the turning turrets. "'+NAMES[1]+'" is the same with base-game vehicles.')
    C.stamp(head, meta, name, str(uuid.uuid5(uuid.NAMESPACE_URL, name)), what, 'BA Codex', 0, False)
    for t in meta.get('teams', []):
        for s in t.get('slots', []): s['bot'] = False
    C.native_goals_out_of_reach = lambda *a: None      # no conquest in it
    try: C.write(out, name, head, objects, nodes, meta)
    finally: C.native_goals_out_of_reach = goals
    print(f'{name}: {len(own_)} vehicles ({kinds}), {sum(r[1] == BTR for r in rows)} targets, {sum(r[1] == MI24 for r in rows)} helicopters'); return rows

def files(T, version):
    """{path in the package: bytes}"""
    with tempfile.TemporaryDirectory() as d:
        for twin in (False, True): build(T, version, Path(d), twin)
        return {'UserData/FreedomArrow/scenarios/'+f.relative_to(d).as_posix(): f.read_bytes() for f in Path(d).rglob('*') if f.is_file()}
