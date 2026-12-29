"""F-16C Block 50 OCU for the Netherlands (Osama 29 Dec 2026 03:20 PST, #virgil-fable): "New F-16 called Block 50 OCU, these have SEAD missiles, they're the lowest quality
F-16 out of the 3 but they're like the F-16CJ in that they have HARM armaments".

A new card of spec 92, beside the F-16AM MLU and the F-16C Block 52:
- Body, pictures, sound, gun and pylon stations of the base game's F-16CJ (286): the model with the HARM targeting pod.
- The lowest F-16 of the game as an aircraft: the ECM of the F-16C Fighting Falcon (15 %, with pods 25 %; the F-16CJ has 25 % and 35 %), flight, armour and sensor rows as every
  F-16. 100 points, the price of the American F-16C Block 50 ASF, the cheapest F-16 card (Block 52 115, MLU 145).
- One 'Weapon package' slot. Every load carries the AGM-88 HARM, an unchanged row of the base game. A package is the F-16CJ's own pylon options put together, same turrets on the
  same stations; its price is the two options added up plus 45 for the HARM pair that the American card has in its 170 points (45 is what the game asks for a HARM pair there).
  So each load costs 25 less than on the F-16CJ, which has the better ECM.
The Dutch air force never flew a Block 50; the card is his wish for the game. Nothing here has been seen in the game."""
SPEC, EURO, CJ, F16C, NAME, HUD, COST, CARDS = 92, 5, 'F-16CJ', 'F-16C Fighting Falcon', 'NL F-16C Block 50 OCU', 'F-16C Block 50 OCU', 100, 2
PACKAGE, HARM_PAIR = 'Custom_Slot_Weapon_package', 45
INNER, OUTER = 'Custom_Slot_Inner_pylons', 'Custom_Slot_Outer_pylons'
FUEL, PODS, HARM4, A9, MIX = 'Custom_Option_2xFuel', 'Custom_Option_2xECM', '2x AGM-88 HARM', '2x AIM-9 Sidewinder', '2x AIM-9, 2x AIM-120'
# package: (name, the F-16CJ's inner option, its outer option, price)
PACKS = [('Light SEAD (AGM-88)', FUEL, A9, 80), ('SEAD (AGM-88)', FUEL, MIX, 100), ('SEAD (AGM-88, ECM pods)', PODS, MIX, 120), ('Heavy SEAD (AGM-88)', HARM4, MIX, 135)]
HARMS = {FUEL: 2, PODS: 2, HARM4: 4}
FIELDS = [f'Turret{i}Id' for i in range(21)]
LINKS = ('UnitArmorsJson', 'UnitPropulsionsJson', 'SensorUnitsJson', 'TurretUnitsJson', 'WeaponAmmunitionsJson')


def apply(t, g, ok, rec):
    U, AB, T, W = t['Units'], t['AbilitiesJson'], t['TurretsJson'], t['WeaponsJson']
    rows = lambda tab, **kw: sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])
    def one(n): ids = [i for i, r in U.items() if r and (r.get('Name') or '').strip() == n]; ok(len(ids) == 1, (n, 'one unit', ids)); return ids[0]
    cj, c = one(CJ), one(F16C); ok(not any(r and r.get('Name') == NAME for r in U.values()), (NAME, 'new'))
    ok(U[cj]['ModelFileName'] == 'US_F16CJ' and U[cj]['Cost'] == 170 and all([r[k] for r in rows(tab, UnitId=cj)] == [r[k] for r in rows(tab, UnitId=c)] for tab, k in (('UnitArmorsJson', 'ArmorId'), ('UnitPropulsionsJson', 'MobilityId'), ('SensorUnitsJson', 'SensorId'))),
       'F-16CJ and F-16C: the same armour, flight and sensor rows')
    u = g.add('Units', {**U[cj], 'Name': NAME, 'HUDName': HUD, 'Cost': COST, 'CountryId': EURO, 'DisplayInArmory': True, 'Description': None, 'OriginalName': None, 'OriginalCost': 0, 'ContentMembership': -1})
    g.add('SpecializationAvailabilitiesJson', rows('SpecializationAvailabilitiesJson', UnitId=cj)[0], {'UnitId': u, 'SpecializationId': SPEC, 'MaxAvailabilityXp0': CARDS})
    for tab in LINKS:
        for r in rows(tab, UnitId=cj): g.add(tab, r, {'UnitId': u})
    ecm = [r['AbilityId'] for r in rows('UnitAbilitiesJson', UnitId=c)]; base, pod = ecm
    ok(len(ecm) == 2 and AB[base]['IsDefault'] and (AB[base]['ECMAccuracyMultiplier'], AB[pod]['ECMAccuracyMultiplier']) == (0.85, 0.75), ('F-16C ECM rows', ecm))
    for r in rows('UnitAbilitiesJson', UnitId=c): g.add('UnitAbilitiesJson', r, {'UnitId': u})
    slot = {m['UIName']: m for m in rows('ModificationsJson', UnitId=cj)}; ok(sorted(slot) == sorted((INNER, OUTER)), (CJ, 'two pylon slots', sorted(slot)))
    opt = {s: {o['UIName']: o for o in rows('OptionsJson', ModificationId=slot[s]['Id'])} for s in slot}
    tpl = [m for m in rows('ModificationsJson', UnitId=one('NL F-16C Block 52')) if m['UIName'] == PACKAGE]; ok(len(tpl) == 1, 'the package slot of the F-16C Block 52'); tpl, = tpl
    nm = g.add('ModificationsJson', tpl, {'UnitId': u, 'Name': f'Weapon package {NAME}', 'Order': 0}); res = {}
    harm = [i for i, r in T.items() if r and (r.get('Name') or '').strip() == 'PylonTurret HARM']; ok(len(harm) == 1, ('HARM pylon', harm)); harm, = harm
    hw = [x['WeaponId'] for x in rows('TurretWeaponsJson', TurretId=harm)]; ok(len(hw) == 1 and W[hw[0]]['HUDName'] == 'AGM-88 HARM' and hw[0] < 2000000, ('the base game\'s HARM', hw))
    for n, (ui, a, b, price) in enumerate(PACKS):
        ok(a in opt[INNER] and b in opt[OUTER], (ui, 'the F-16CJ has both options', a, b)); i, o = opt[INNER][a], opt[OUTER][b]
        f = {**{k: 0 for k in FIELDS}, **{k: x[k] for x in (i, o) for k in FIELDS if x.get(k)}}
        ok(sum(f[k] == harm for k in FIELDS) == HARMS[a], (ui, 'HARMs', sum(f[k] == harm for k in FIELDS)))   # the prices: verify(), at the end of the batch
        ok(bool(i['Ability1Id']) == (a == PODS) and not i['Ability2Id'] and not o['Ability1Id'], (ui, 'only the pod option changes the ECM'))
        g.add('OptionsJson', i, {**f, 'ModificationId': nm, 'Name': f'{NAME} {ui}', 'UIName': ui, 'Cost': price, 'OptionPicture': 'AGM88_HARM', 'Ability1Id': pod if i['Ability1Id'] else 0, 'IsDefault': n == 0, 'Order': n})
        res[ui] = price
    used = {o[k] for o in rows('OptionsJson', ModificationId=nm) for k in FIELDS if o.get(k)}
    fixed = {r['TurretId'] for r in rows('TurretUnitsJson', UnitId=u)} - {o[k] for s in opt.values() for o in s.values() for k in FIELDS if o.get(k)}   # the gun
    for r in rows('TurretUnitsJson', UnitId=u):
        if r['TurretId'] not in used | fixed: g.remove('TurretUnitsJson', r['Id'])
    mounted = {x['WeaponId'] for r in rows('TurretUnitsJson', UnitId=u) for x in rows('TurretWeaponsJson', TurretId=r['TurretId'])}
    for r in rows('WeaponAmmunitionsJson', UnitId=u):
        if r['WeaponId'] not in mounted: g.remove('WeaponAmmunitionsJson', r['Id'])
    ok(mounted == {r['WeaponId'] for r in rows('WeaponAmmunitionsJson', UnitId=u)} and hw[0] in mounted, (NAME, 'every weapon has its rounds'))
    others = {n: U[one(n)]['Cost'] for n in ('NL F-16AM', 'NL F-16C Block 52')}; ok(COST < min(others.values()), ('the cheapest of the three', others))
    rec['osama_f16_ocu_1229'] = {'unit': u, 'hud': HUD, 'cost': COST, 'cards': CARDS, 'model': U[u]['ModelFileName'], 'ecm': [AB[x]['ECMAccuracyMultiplier'] for x in ecm], 'packages': res,
                                 'weapons': sorted(W[w]['HUDName'].strip() for w in mounted), 'the other two': others}
    return rec['osama_f16_ocu_1229']


def verify(t, ok):
    """At the end of the batch (the jet ECM section prices the American card's options after apply): every package costs what its two options cost on the finished F-16CJ, plus the HARM pair."""
    U = t['Units']; rows = lambda tab, **kw: sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])
    cj, = [i for i, r in U.items() if r and r.get('Name') == CJ]; u, = [i for i, r in U.items() if r and r.get('Name') == NAME]
    cost = {m['UIName']: {o['UIName']: o['Cost'] for o in rows('OptionsJson', ModificationId=m['Id'])} for m in rows('ModificationsJson', UnitId=cj)}
    pack, = [m for m in rows('ModificationsJson', UnitId=u)]; have = {o['UIName']: o['Cost'] for o in rows('OptionsJson', ModificationId=pack['Id'])}
    want = {ui: cost[INNER][a] + cost[OUTER][b] + HARM_PAIR for ui, a, b, _ in PACKS}
    ok(have == want == {ui: p for ui, _, _, p in PACKS} and U[u]['Cost'] == COST and U[cj]['Cost'] - U[u]['Cost'] == 70, ('F-16C Block 50 OCU prices against the finished F-16CJ', have, want, U[cj]['Cost']))
    return {'packages': have, 'F-16CJ': U[cj]['Cost'], 'card': U[u]['Cost']}
