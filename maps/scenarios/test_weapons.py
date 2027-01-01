"""FA TEST New weapons: one start that shows the weapons of 1 January 2027 nobody has seen fire yet (Virgil V901 2f, V903 4, V905 7): the canister of the Cheetah and the M60A3 Yongwu beside a 105 mm HE round (LISTEN to the hit too: a burst of 12.7 mm bullets, not a shell; too thin for 30 pellets? V915), whether a dart after a canister
shows the tank's own muzzle blast, the arc of the 120 mm Vulcano and whether the gun shows a mortar puff after it, the Brimstone 3 against a helicopter that flies, the Rapier with its radar on at 3,000 m, the OTOMATIC's sabot round.
One lane each on the flat strip of Airport, all firing west. The targets do not shoot and cannot be destroyed, the rounds under test do not run out, every other round is taken away. Dev builds only, like test_turrets.py."""
import tempfile, uuid
from pathlib import Path
import common as C
NAME = 'FA TEST New weapons'; X, Z0, LANE = 5160.0, 3950.0, 90.0; GROUND = 100.0; BTR, MI24 = 474, 475; MEN = 'Motostrelki'
# unit, its loadout (None = the card as it comes), the rounds it keeps (part of the name on the card), targets: (kind, distance in units of 2 m, how many), title
LANES = [
    ('ROC Cheetah 105', None, ['Canister'], [('men', 200, 4), ('men', 420, 4)], 'Canister, Cheetah'),
    ('ROC M60A3 TTS', 'Yongwu', ['Canister'], [('men', 200, 4), ('men', 420, 4)], 'Canister, Yongwu'),
    ('M60A1', None, ['HESH'], [('men', 200, 4), ('men', 420, 4)], '105 mm HE beside them'),
    ('ROC Cheetah 105', None, ['Canister', 'APFSDS'], [('men', 220, 3), ('car', 320, 2)], 'Canister and dart: one muzzle blast?'),
    ('IT Centauro II Vulcano', None, ['Vulcano'], [('car', 900, 3)], 'Vulcano at 1,800 m'),
    ('IT Ariete Vulcano', None, ['Vulcano', 'APFSDS'], [('car', 1100, 2), ('car', 450, 2)], 'Vulcano, then darts: a mortar puff?'),
    ('IT OTOMATIC', None, ['APFSDS'], [('car', 500, 3)], '76 mm sabot'),
    ('UK Apache AH-64E', 'Multirole (Brimstone 3, CRV-7)', ['Brimstone'], [('flies', 650, 1)], 'Brimstone against a helicopter that flies'),
    ('TEST UK Tracked Rapier', None, ['Rapier'], [('air', 1400, 1), ('air', 1700, 1)], 'Rapier, radar on: 2,800 m yes, 3,400 m no')]
LEGS, LEG, SWING = 12, 25, 160.0      # the helicopter flies to and fro across its lane: so many times, seconds for each, units to each side

def build(T, version, out):
    U, M, O, A = T['Units'], T['ModificationsJson'], T['OptionsJson'], T['AmmunitionsJson']; head, nodes, objects, meta = C.read_bascr(Path(__file__).resolve().parent/'airport_4v4', 'layout'); goals = C.native_goals_out_of_reach
    own, foe = (next(o['_uid'] for o in objects if o.get('_type') == 13 and o['_dname'] == n) for n in ('Alpha Player 1', 'Bravo Player 1')); uid = max(o['_uid'] for o in objects); look = next(o for o in objects if o.get('_type') == 6 and o['_dname'] == 'Cam look at alpha')
    men = min(i for i, u in U.items() if (u.get('Name') or '').strip() == MEN and u.get('Type') == 2); W_, E_ = (-2**-.5, 2**-.5), (2**-.5, 2**-.5)
    def at(x, y, z): v = dict(X=float(x), Y=float(y), Z=float(z)); C.mag(v); return v
    def put(i, items, label, x, z, face, group, target):
        nonlocal uid
        uid += 1; s, c = face; objects.append({'uid': i, 'visible': True, 'mods': {'items': items, 'skin': 0}, 'group': group, 'player': {'id': foe if target else own, 'type': 13}, 'isPartOfDeck': True, 'cacpureNearBuilt': False, 'CargoGroup': '', 'way_type': 91, 'imrtl': True, 'hp': 100.0, 'holdFire': target,
            'PercentOfAmmo': 0 if target else 100, 'CriticalEffects': {'Optics': 0, 'Mobility': 0, 'Targeting': 0, 'Loading': 0, 'HasValues': False}, 'PresenceProbability': 100, 'pos': at(x, GROUND, z), 'rotate': {'X': 0.0, 'Y': s, 'Z': 0.0, 'W': c},
            'scale': {'X': 1.0, 'Y': 1.0, 'Z': 1.0, 'SqrMagnitude': 3.0}, 'v': 2, '_uid': uid, '_type': 1, '_dname': f'{label} [{i}]'})
    B, K = [], []
    def block(key, x, y, v=0, **p): B.append(dict(v=v, nnKey=key, px=float(x), py=float(y), id=len(B)+1, rtpt=True, props_v2=[dict(k=k, t=t) if a is None else dict(k=k, v=str(a), t=t) for k, (a, t) in p.items()])); return len(B)
    def wire(a, pin, b, pout): K.append(dict(a=a, b=b, c=pin, d=pout, e=b))
    start = block('start', -1200, 0, Start=('True', 2))
    for n, (name, load, keep, targets, title) in enumerate(LANES):
        z = Z0+LANE*n; g = f'Lane {n+1}'; i, = [k for k, u in U.items() if (u.get('Name') or '').strip() == name]; items = []
        for m in sorted((m for m in M.values() if m['UnitId'] == i), key=lambda m: (m.get('Order', 0), m['Id'])):
            l = sorted((o for o in O.values() if o['ModificationId'] == m['Id']), key=lambda o: (o.get('Order', 0), o['Id']))
            if l: items.append({'mod': m['Id'], 'opt': (next((o for o in l if o.get('UIName') == load), None) or next((o for o in l if o.get('IsDefault')), l[0]))['Id']})
        assert not load or any(O[q['opt']]['UIName'] == load for q in items), (name, load); has = {A[r['AmmunitionId']]['HUDName'] for r in T['WeaponAmmunitionsJson'].values() if r and r['UnitId'] == i}; assert all(any(k in h for h in has) for k in keep), (name, keep, has)
        put(i, items, title, X, z, W_, g, False)
        last = block('nSetAmmoV2', -800, 260*n, gr=(g, 1), ammo=(0, 1), infAmmo=('False', 1), unitTrgt=('c0', 3), ammoType=('Any', 3), ammoName=(None, 3)); wire(last, 'in', start, 'flow')      # everything away, then the rounds under test back, without end
        for q, k in enumerate(keep): b = block('nSetAmmoV2', -400+400*q, 260*n, gr=(g, 1), ammo=(100, 1), infAmmo=('True', 1), unitTrgt=('c0', 3), ammoType=('Any', 3), ammoName=(k, 3)); wire(b, 'in', last, 'out'); last = b
        for kind, d, count in targets:
            for c in range(count): put(men if kind == 'men' else BTR if kind == 'car' else MI24, [], f'target {2*d} m', X-d-(6*(c % 2)), z+(c-(count-1)/2)*9, E_, 'Flies' if kind == 'flies' else '', True)
            if kind != 'flies': continue
            ends = []
            for side in (-1, 1): uid += 1; ends.append(uid); objects.append(dict(look, pos=at(X-d, GROUND, z+side*SWING), _uid=uid, _dname=f'Turn {side}'))
            for leg in range(LEGS):
                w = block('delay', -800, 2600+220*leg, Time=(3+leg*LEG, 1), igGmSp=('True', 1)); wire(w, 'in2', start, 'flow')
                mv = block('moveSimple', -400, 2600+220*leg, targetTag=(f'c{ends[leg % 2]}', 1), AggressiveRadius2=('0:0:0', 1), forUnit2=('c0', 3), forGroup2=('Flies', 3), pathType=('Normal', 3), moveAttack=('False', 3), atDest=('Nothing', 3), orderq=('False', 3), lt=(-1, 3), bl=('False', 3)); wire(mv, 'in2', w, 'out2')
    nodes['b'], nodes['c'] = B, K; objects[:] = [o for o in objects if o.get('_type') != 15]; mid = Z0+LANE*(len(LANES)-1)/2; look['pos'] = at(X-250, GROUND, mid)
    for o in objects:
        if o.get('_type') == 18 and o['_dname'] == 'Camera A': o['pos'] = at(X+120, GROUND, mid); o['height'] = 220.0
        if o.get('_type') == 13: o['isBot'] = False
    head['editorCamPos'] = at(X+300, 400, mid)
    C.stamp(head, meta, NAME, str(uuid.uuid5(uuid.NAMESPACE_URL, NAME)), f'Freedom Arrow {version}: one lane each, from south to north: {"; ".join(l[4] for l in LANES)}. Nothing to do, all of them fire by themselves for five minutes. The targets do not shoot.', 'BA Codex', 0, False)
    for t in meta.get('teams', []):
        for s in t.get('slots', []): s['bot'] = False
    C.native_goals_out_of_reach = lambda *a: None      # no conquest in it
    try: C.write(out, NAME, head, objects, nodes, meta)
    finally: C.native_goals_out_of_reach = goals
    print(f'{NAME}: {len(LANES)} lanes, {len(B)} blocks')

def files(T, version):
    """{path in the package: bytes}"""
    with tempfile.TemporaryDirectory() as d:
        build(T, version, Path(d)); return {'UserData/FreedomArrow/scenarios/'+f.relative_to(d).as_posix(): f.read_bytes() for f in Path(d).rglob('*') if f.is_file()}
