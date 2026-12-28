"""France preview, Osama 28 Dec 2026, 14:5x PST (thread 1567745029781454889): "hellfires added to tiger" and "MAN HX can be copied to France".

- Tiger HAP: the three Hellfire loadouts of the Tiger HAD, which left the same day (osama_units_out_1228.py), with its weapons, rounds and prices. The HAD had the Mistrals on its wingtips;
  the HAP's body has four pylons and carries them on the outer pair, as in its own air escort loadout. Its two old loadouts keep their numbers, prices and the default.
- MAN HX77: a card in the France preview, the same unit as in the Germany preview and in spec 92 (a supply truck may stand in more than one spec, UNIT-STANDARDS.md). France lost its own
  truck, the GBC 180, the same day. Dev builds only, as the truck is.
New rows of the 'euro' block, before osama_units_out_1228.remove (the HAD must still be there)."""
HAP, HAD, HELLFIRE, EMPTY, FRANCE = 'TEST FR Tiger HAP', 'TEST FR Tiger HAD', 125, 160, 24
PRICES = {'Heavy anti-armor (Hellfire, Mistral)': 140, 'Heavy anti-armor (Hellfire)': 90, 'Multirole (Hellfire, SNEB 68 mm)': 105}
TRUCK, CARDS = 'DE MAN HX77', 6


def apply(t, g, ok, rec):
    U, O, T = t['Units'], t['OptionsJson'], t['TurretsJson']
    rows = lambda tab, **kw: sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])
    def unit(name): ids = [i for i, u in U.items() if u and u.get('Name') == name]; ok(len(ids) == 1, (name, 'one unit', ids)); return ids[0]
    a, b = unit(HAP), unit(HAD); (ma,), (mb,) = rows('ModificationsJson', UnitId=a), rows('ModificationsJson', UnitId=b)
    have = {r['TurretId'] for r in rows('TurretUnitsJson', UnitId=a)}; old = rows('OptionsJson', ModificationId=ma['Id']); src = {o['UIName']: o for o in rows('OptionsJson', ModificationId=mb['Id'])}; out = {}
    ok(HELLFIRE not in have and len(old) == 2 and T[HELLFIRE]['ModelFileName'] == 'Weapon/Hellfire/Hellfire_4', 'the HAP has two loadouts and no Hellfire yet')
    for n, (ui, cost) in enumerate(PRICES.items()):
        o = src[ui]; tip = [o['Turret5Id'], o['Turret6Id']]; outer = [o['Turret3Id'], o['Turret4Id']]
        ok(o['Cost'] == cost and [o['Turret1Id'], o['Turret2Id']] == [HELLFIRE] * 2 and (set(tip) <= {0, EMPTY} or set(outer) <= {0, EMPTY}), (ui, 'as on the HAD', o['Cost'], tip, outer))
        at = [HELLFIRE, HELLFIRE, *(outer if set(tip) <= {0, EMPTY} else tip)]
        g.add('OptionsJson', o, {'ModificationId': ma['Id'], 'Name': f'EU {HAP} {ui}', 'IsDefault': False, 'Order': len(old) + n, **{f'Turret{i + 1}Id': x or EMPTY for i, x in enumerate(at)}, 'Turret5Id': 0, 'Turret6Id': 0}); out[ui] = {'cost': cost, 'pylons': at}
        for x in at:
            if x and x not in have: g.add('TurretUnitsJson', next(r for r in rows('TurretUnitsJson', UnitId=b) if r['TurretId'] == x), {'UnitId': a}); have.add(x)
    w, = [r['WeaponId'] for r in rows('TurretWeaponsJson', TurretId=HELLFIRE)]; wa, = rows('WeaponAmmunitionsJson', UnitId=b, WeaponId=w); g.add('WeaponAmmunitionsJson', wa, {'UnitId': a}); ok(wa['Quantity'] == 4, 'four Hellfires a pylon')
    fires = {r['WeaponId'] for r in rows('WeaponAmmunitionsJson', UnitId=a)}
    ok(all(r['WeaponId'] in fires for o in rows('OptionsJson', ModificationId=ma['Id']) for i in range(1, 5) if o[f'Turret{i}Id'] for r in rows('TurretWeaponsJson', TurretId=o[f'Turret{i}Id'])), 'every weapon of every loadout has its rounds')
    ok([o['IsDefault'] for o in rows('OptionsJson', ModificationId=ma['Id'])].count(True) == 1, 'one default loadout')
    c = unit(TRUCK); cards = rows('SpecializationAvailabilitiesJson', UnitId=c)
    ok(U[c]['Role'] == 14 and U[c]['CountryId'] == t['SpecializationsJson'][FRANCE]['CountryId'] and FRANCE not in {r['SpecializationId'] for r in cards}, 'a supply truck of the same country, no card in France yet')
    g.add('SpecializationAvailabilitiesJson', cards[0], {'SpecializationId': FRANCE, 'MaxAvailabilityXp0': CARDS})
    rec['osama_tiger_truck_1228'] = {'tiger': {'unit': a, 'loadouts': out}, 'truck': {'unit': c, 'specs': sorted(r['SpecializationId'] for r in rows('SpecializationAvailabilitiesJson', UnitId=c)), 'cards': CARDS}}; return rec['osama_tiger_truck_1228']
