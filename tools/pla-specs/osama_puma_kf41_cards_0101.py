"""Puma and KF41 Lynx: what the card offers (Osama 1 Jan 2027, Virgil V993, V995, V998, V999, V1000, V1003). DEV BUILDS ONLY. The Puma is a public preview card, so a release keeps the old one until the new turret is approved.
- Puma, armour: "Class A armor is the lighter armor like a moderate armored IFV. Class C armor brings it up to T-15 armor", "class C costs +60". A = the BUSK values the card had for +10, C = the T-15's row. Default and BUSK3 leave.
- Puma, missiles: "also optional Spike missiles", "Spike +20": 45 without, 65 with two (the price of today, which had them always).
- Puma, protection: "MUSS and Iron fist both options": MUSS = the Shtora jammer's numbers at its +10 (BMP-3F), Iron Fist +40 as before, never both. Engine as before.
- KF41: "should also have 4x spike armament option": the Puma's weapon and round, four carried, two loaded (CV-9035 Mk.IV), +20. "55mm is lynx it's an experimental cannon", "a 55mm experimental gun that's the stat clone of the russian 57mm", "I think its a +25 upgrade":
  a copy of the T-15's 2A91 and its two rounds in every number. One weapon category with the four pairs, because an option names one turret and the turret carries both; each with or without StrikeShield.
The turret is in the missile category, the protection category has none (as the BMP-3F). The Hunter AFV shares the Puma's old turret and armour rows: the Puma gets its own."""
from itertools import product
PUMA, KF41, T15, SPIKE, JAM, NONE = 'DE Puma', 'DE KF41 Lynx', 2000437, 714, 7, 'Custom_Option_None'; GUN55 = '55 mm Experimental Cannon'
LINES = ('MaxHealthPoints',) + tuple(k + s for k in ('HeatArmor', 'KinArmor') for s in ('Front', 'Sides', 'Rear', 'Top'))


def apply(t, g, ok, rec, dev):
    if not dev: return 'dev builds only'
    U, O, AR, T, W, A, AB = (t[k] for k in ('Units', 'OptionsJson', 'ArmorsJson', 'TurretsJson', 'WeaponsJson', 'AmmunitionsJson', 'AbilitiesJson'))
    rows = lambda tab, **kw: sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])
    (puma,), (kf,) = ([i for i, u in U.items() if u and u['Name'] == n] for n in (PUMA, KF41))
    slots = lambda u: {m['UIName'][12:]: (m, sorted(rows('OptionsJson', ModificationId=m['Id']), key=lambda o: o['Order'])) for m in rows('ModificationsJson', UnitId=u)}
    numbers = lambda a: [AR[a][k] for k in LINES]; prices = lambda u: {k: [(o['UIName'], o['Cost']) for o in os] for k, (m, os) in slots(u).items()}
    before = {'puma': prices(puma), 'kf41': prices(kf)}
    ok(U[puma]['Cost'] == 65 and [c for _, c in before['puma']['Armor']] == [0, 10, 25] and before['puma']['Protection_system'] == [(NONE, 0), ('Custom_Option_IronFist_APS', 40)] and [c for _, c in before['puma']['Engine']] == [0, 10], ('Puma before', before['puma']))
    ok(U[kf]['Cost'] == 160 and before['kf41'] == {'Protection_system': [(NONE, 0), ('StrikeShield APS', 60)]}, ('KF41 before', before['kf41']))

    def weapons(unit, old, name, choices):
        """a turret of the unit's own for every choice (card text, points, picture, the gun in place of the old one or None, launcher or not), in a weapon category; the protection options lose theirs"""
        guns = [w for w in rows('TurretWeaponsJson', TurretId=old) if w['WeaponId'] != SPIKE]; m, options = slots(unit)['Protection_system']
        for r in rows('TurretUnitsJson', UnitId=unit): g.remove('TurretUnitsJson', r['Id'])
        slot = g.add('ModificationsJson', m, {'Name': f'Weapons {name}', 'UIName': 'Custom_Slot_Weapon_package', 'Type': 3, 'Order': 0})
        for o in options: g.put('OptionsJson', o['Id'], {'Turret0Id': 0})
        for n, (ui, cost, picture, gun, armed) in enumerate(choices):
            x = g.add('TurretsJson', T[old], {'Name': f'MainTurret {name} {n}', 'IsDefault': n == 0}); g.add('TurretUnitsJson', link, {'UnitId': unit, 'TurretId': x})
            for w in guns: g.add('TurretWeaponsJson', w, {'TurretId': x, **({'WeaponId': gun} if gun and w['Order'] == 0 else {})})
            if armed: g.add('TurretWeaponsJson', missile, {'TurretId': x, 'Order': len(guns), 'WeaponPriority': len(guns)})
            g.add('OptionsJson', options[0], {'ModificationId': slot, 'Name': f'Weapons {name} {n}', 'UIName': ui, 'Cost': cost, 'OptionPicture': picture, 'Order': n, 'Turret0Id': x, 'Ability1Id': 0, 'Ability2Id': 0, 'Ability3Id': 0})
    link, = [r for r in rows('TurretUnitsJson', UnitId=puma) if T[r['TurretId']]['IsDefault']]; link = dict(link); missile, = rows('TurretWeaponsJson', TurretId=link['TurretId'], WeaponId=SPIKE); carried, = rows('WeaponAmmunitionsJson', UnitId=puma, WeaponId=SPIKE)
    ok(carried['Quantity'] == 2 and W[SPIKE]['MagazineSize'] == 2, 'Puma: two Spike'); old_kf, = [r['TurretId'] for r in rows('TurretUnitsJson', UnitId=kf)]

    # Puma
    armour, options = slots(puma)['Armor']; a, busk, c = options; light = AR[busk['ArmorId']]
    ok(numbers(busk['ArmorId']) == [12, 350, 250, 60, 40, 100, 80, 60, 40] and numbers(T15) == [14, 700, 400, 100, 100, 650, 150, 100, 80], ('armour of the two classes', numbers(busk['ArmorId']), numbers(T15)))
    for r in rows('UnitArmorsJson', UnitId=puma): g.remove('UnitArmorsJson', r['Id'])
    for n, (o, src, ui, zh, cost) in enumerate(((a, light, 'Protection Class A', '防护等级A', 0), (c, AR[T15], 'Protection Class C', '防护等级C', 60))):
        x = g.add('ArmorsJson', src, {'Name': f'Armor Puma {ui[11:]}', 'IsDefault': n == 0, 'ModelFileName': None}); g.add('UnitArmorsJson', {'UnitId': puma, 'ArmorId': x})
        g.put('OptionsJson', o['Id'], {'Name': f'Armor Puma {ui[11:]}', 'UIName': f'{ui} {zh}', 'Cost': cost, 'ArmorId': x, 'Order': n})
    g.remove('OptionsJson', busk['Id'])
    weapons(puma, link['TurretId'], 'Puma', ((NONE, 0, 'EMPTY', None, False), ('2x Spike LR', 20, 'SPIKE_VILKAS', None, True))); g.put('Units', puma, {'Cost': 45})
    m, (none, fist) = slots(puma)['Protection_system']; muss = g.add('AbilitiesJson', AB[JAM], {'Name': 'MUSS Puma', 'ModelFileName': None, 'IsDefault': False})
    g.add('UnitAbilitiesJson', rows('UnitAbilitiesJson', UnitId=puma)[0], {'AbilityId': muss})
    g.add('OptionsJson', none, {'Name': 'Ability Puma MUSS', 'UIName': 'MUSS', 'Cost': 10, 'OptionPicture': 'ECM', 'Order': 1, 'Ability2Id': muss}); g.put('OptionsJson', fist['Id'], {'Order': 2})

    # KF41
    gun = g.add('WeaponsJson', W[302], {'Name': 'Autocannon 55 mm experimental', 'HUDName': GUN55}); like = {}
    for r in sorted((r for r in t['WeaponAmmunitionsJson'].values() if r and r['WeaponId'] == 302 and U[r['UnitId']]['Name'] == 'T-15 Barbaris'), key=lambda r: r['Order']): like[r['AmmunitionId']] = r
    ok(list(like) == [266, 267] and [r['Quantity'] for r in like.values()] == [26, 54] and W[302]['HUDName'].endswith('57mm'), ('the rounds of the T-15', {k: r['Quantity'] for k, r in like.items()})); rounds = []
    for (src, r), kind in zip(like.items(), ('AP', 'HE')): rounds.append(g.add('AmmunitionsJson', A[src], {'Name': f'Round 55 mm experimental {kind}', 'HUDName': f'55 mm {kind}'})); g.add('WeaponAmmunitionsJson', r, {'UnitId': kf, 'WeaponId': gun, 'AmmunitionId': rounds[-1]})
    same = lambda a, b: all(a.get(k) == b.get(k) for k in set(a) | set(b) if k not in ('Id', 'Name', 'HUDName')); ok(same(W[gun], W[302]) and same(A[rounds[0]], A[266]) and same(A[rounds[1]], A[267]), 'the 2A91 in every number')
    weapons(kf, old_kf, 'KF41', (('Wotan 35 mm', 0, 'M242', None, False), ('Wotan 35 mm, 4x Spike LR', 20, 'SPIKE_VILKAS', None, True), (GUN55, 25, '2A91_57MM', gun, False), (GUN55 + ', 4x Spike LR', 45, 'SPIKE_VILKAS', gun, True))); g.add('WeaponAmmunitionsJson', carried, {'UnitId': kf, 'Quantity': 4})

    # every combination: one turret, one armour, its weapons have rounds, what it names is on the unit, the price adds up
    out = {}
    for u, count, want in ((puma, 2 * 2 * 3 * 2, (45, 45 + 60 + 20 + 40 + 10)), (kf, 4 * 2, (160, 160 + 25 + 20 + 60))):
        s = slots(u); has = {k: {r[f] for r in rows(tab, UnitId=u)} for k, tab, f in (('Turret', 'TurretUnitsJson', 'TurretId'), ('Ability', 'UnitAbilitiesJson', 'AbilityId'), ('Armor', 'UnitArmorsJson', 'ArmorId'))}; loaded = {r['WeaponId'] for r in rows('WeaponAmmunitionsJson', UnitId=u)}; cost = []
        for pick in product(*(os for m, os in s.values())):
            turrets = [o[f'Turret{i}Id'] for o in pick for i in range(4) if o.get(f'Turret{i}Id')]; abilities = {o[f'Ability{i}Id'] for o in pick for i in (1, 2, 3) if o.get(f'Ability{i}Id')}; plates = [o['ArmorId'] for o in pick if o.get('ArmorId')]
            guns = [w['WeaponId'] for w in rows('TurretWeaponsJson', TurretId=turrets[0])]; spike = any('Spike' in o['UIName'] for o in pick)
            ok(len(turrets) == 1 and set(turrets) <= has['Turret'] and abilities <= has['Ability'] and set(plates) <= has['Armor'] and len(plates) == (u == puma) and set(guns) <= loaded and (SPIKE in guns) == spike and (gun in guns) == any(GUN55 in o['UIName'] for o in pick), (U[u]['Name'], [o['UIName'] for o in pick], turrets, guns))
            ok(not (any(AB[x]['IsAPS'] for x in abilities) and any(0 < AB[x]['ECMAccuracyMultiplier'] < 1 for x in abilities)), 'never MUSS and Iron Fist'); cost.append(U[u]['Cost'] + sum(o['Cost'] for o in pick))
        ok(len(cost) == count and (min(cost), max(cost)) == want and all(len(os) > 1 and [o['Order'] for o in os] == list(range(len(os))) and os[0]['Cost'] == 0 for m, os in s.values()), (U[u]['Name'], 'prices and defaults', len(cost), min(cost), max(cost), prices(u)))
        ok(sum(T[i]['IsDefault'] for i in has['Turret']) == 1 and sum(AR[i]['IsDefault'] for i in has['Armor']) == 1, 'one default turret and armour'); out[U[u]['HUDName']] = {'cost': U[u]['Cost'], 'combinations': len(cost), 'dearest': max(cost), **prices(u)}
    ok({r['UnitId'] for r in rows('TurretUnitsJson', TurretId=link['TurretId'])} == {7507}, 'the Hunter AFV keeps the old rows'); out['55 mm'] = {'weapon': gun, 'rounds': rounds}; rec['osama_puma_kf41_cards_0101'] = out
    return out
