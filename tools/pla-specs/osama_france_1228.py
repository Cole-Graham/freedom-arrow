"""France, Osama 28 Dec 2026, 21:16 to 21:19 PST (#virgil-fable, relayed by Virgil as V233).
- "Rafale C remove", "but give all of its loadouts to the C F3-R", "Rafale F5 gets all the CAP loadouts": one card Rafale C F3-R with the loadouts of both. The OLD unit (FR Rafale C, 1404) keeps its number, price, cards
  and loadout numbers and takes the new name and the F3-R's two own loadouts, as in his rule of 13:57 (osama_units_out_1228.py); the F3-R copy of the afternoon (7225) leaves. So decks with a Rafale C stay whole and the
  public France preview keeps its Rafale. The F5 gets every air-to-air loadout of the two next to its SEAD ones.
- "Leclerc XLR rename to Leclerc Séries XXI", "Leclerc XLR V2 we don't use", "Leclerc XLR v3 is the Leclerc XLR": names of 1299 and 7214; 7050 leaves.
New rows of the 'euro' block: last, so that no number moves; before osama_units_out_1228.remove (the F3-R must still be there)."""
OLD, F3R, F5 = 'FR Rafale C', 'FR Rafale C F3-R', 'FR Rafale F5'
NAMES = {OLD: ('Rafale C', 'Rafale C F3-R'), 'FR Leclerc XLR': ('Leclerc XLR', 'Leclerc Séries XXI'), 'FR Leclerc XLR v3': ('Leclerc XLR v3', 'Leclerc XLR')}
EMPTY = 160


def apply(t, g, ok, rec):
    U = t['Units']; rows = lambda tab, **kw: sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])
    def unit(n): ids = [i for i, u in U.items() if u and u.get('Name') == n]; ok(len(ids) == 1, (n, 'one unit', ids)); return ids[0]
    a, b, c = unit(OLD), unit(F3R), unit(F5); slot = {}
    for u in (a, b, c): (m,) = rows('ModificationsJson', UnitId=u); slot[u] = m['Id']
    load = lambda u: {o['UIName']: o for o in rows('OptionsJson', ModificationId=slot[u])}; pyl = lambda o: [o[f'Turret{i}Id'] or EMPTY for i in range(1, 10)]; res = {}
    ok(all(pyl(load(a)[n]) == pyl(o) and load(a)[n]['Cost'] == o['Cost'] for n, o in load(b).items() if n in load(a)), 'a loadout both have is the same')
    cap = {n: o for u in (a, b) for n, o in load(u).items() if ' CAP ' in n}; ok(len(cap) == 4, ('air-to-air loadouts', sorted(cap)))
    for u, add in ((a, load(b)), (c, cap)):
        n = max(o['Order'] for o in load(u).values()) + 1
        for ui, o in add.items():
            if ui in load(u): continue
            g.add('OptionsJson', o, {'ModificationId': slot[u], 'Name': f"EU {U[u]['Name']} {ui}", 'IsDefault': False, 'Order': n}); n += 1; src = next(x for x in (a, b) if load(x).get(ui) and load(x)[ui]['Id'] == o['Id'])
            for x in set(pyl(o)) - {r['TurretId'] for r in rows('TurretUnitsJson', UnitId=u)}:
                g.add('TurretUnitsJson', next(r for r in rows('TurretUnitsJson', UnitId=src) if r['TurretId'] == x), {'UnitId': u})
                for w in {r['WeaponId'] for r in rows('TurretWeaponsJson', TurretId=x)} - {r['WeaponId'] for r in rows('WeaponAmmunitionsJson', UnitId=u)}:
                    for r in rows('WeaponAmmunitionsJson', UnitId=src, WeaponId=w): g.add('WeaponAmmunitionsJson', r, {'UnitId': u})
        ok([o['IsDefault'] for o in load(u).values()].count(True) == 1 and len({o['Order'] for o in load(u).values()}) == len(load(u)), (U[u]['Name'], 'one default, each place once'))
    for n, (was, now) in NAMES.items(): i = unit(n); ok(U[i]['HUDName'].replace('TEST ', '') == was, (n, U[i]['HUDName'])); g.put('Units', i, {'HUDName': now}); res[now] = i
    rec['osama_france_1228'] = {'names': res, 'loadouts': {U[u]['HUDName']: {n: o['Cost'] for n, o in load(u).items()} for u in (a, c)}}; return rec['osama_france_1228']
