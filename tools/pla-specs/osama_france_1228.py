"""France, Osama 28 Dec 2026, 21:16 to 21:19 PST (#virgil-fable, relayed by Virgil as V233).
- "Rafale C remove", "but give all of its loadouts to the C F3-R", "Rafale F5 gets all the CAP loadouts": one card Rafale C F3-R with the loadouts of both. The OLD unit (FR Rafale C, 1404) keeps its number, price, cards
  and loadout numbers and takes the new name and the F3-R's two own loadouts, as in his rule of 13:57 (osama_units_out_1228.py); the F3-R copy of the afternoon (7225) leaves. So decks with a Rafale C stay whole and the
  public France preview keeps its Rafale. The F5 gets every air-to-air loadout of the two next to its SEAD ones.
- "Leclerc XLR rename to Leclerc Séries XXI", "Leclerc XLR V2 we don't use", "Leclerc XLR v3 is the Leclerc XLR": names of 1299 and 7214; 7050 leaves.
- 21:21: "surely the Mirage 2000 has a CAP loadout and a SEAD one?" (V235): the three CAP loadouts of the ROC Mirage 2000-5 with the EU MICA missiles, and one SEAD loadout with two ARMAT. The ARMAT is a copy of our ALARM
  (range 4,000, the AGM-88's numbers), and the AGM-88's model hangs on the pylon. Prices: the table of euro_packages_1225. The real 2000D is the strike version and flies with MICA IR only.
New rows of the 'euro' block: last, so that no number moves; before osama_units_out_1228.remove (the F3-R must still be there)."""
OLD, F3R, F5 = 'FR Rafale C', 'FR Rafale C F3-R', 'FR Rafale F5'
NAMES = {OLD: ('Rafale C', 'Rafale C F3-R'), 'FR Leclerc XLR': ('Leclerc XLR', 'Leclerc Séries XXI'), 'FR Leclerc XLR v3': ('Leclerc XLR v3', 'Leclerc XLR'),
         'UK Challenger 2': ('Challenger 2', 'Challenger 2 TES Megatron'), 'UK Challenger 2 v2': ('Challenger 2 v2', 'Challenger 2 LEP')}   # 21:3x: "current Challenger 2 renamed Challenger 2 TES Megatron"; its model wears the kit (side blocks, bar armour, gun station); "Challenger 2 V2 is called Challenger 2 LEP"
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


MIRAGE = 'FR Mirage 2000D RMV'
CAP = [('Light CAP (MICA EM)', 50, (5, 6)), ('CAP (MICA EM)', 70, (3, 4, 5, 6)), ('Heavy CAP (MICA EM)', 90, (1, 2, 3, 4, 5, 6))]   # as the ROC Mirage 2000-5; tips: MICA IR
SEAD = [('Light SEAD (ARMAT)', 65, (1, 2)), ('Heavy SEAD (ARMAT)', 85, (1, 2, 3, 4))]   # the second: 22:06 "can the mirage get 4 SEAD missiles?"; price: four anti-radar missiles 60, as on every European plane


def mirage(t, g, ok, rec):
    U, W, A, T = (t[k] for k in ('Units', 'WeaponsJson', 'AmmunitionsJson', 'TurretsJson')); rows = lambda tab, **kw: sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])
    one = lambda tab, n: (lambda ids: (ok(len(ids) == 1, (n, tab, ids)), ids[0])[1])([i for i, r in t[tab].items() if r and (r.get('Name') or '').strip() == n])
    weapon = lambda x: rows('TurretWeaponsJson', TurretId=x)[0]['WeaponId']; u = one('Units', MIRAGE); (m,) = rows('ModificationsJson', UnitId=u); old = rows('OptionsJson', ModificationId=m['Id']); ok(len(old) == 5, 'five strike loadouts')
    from euro_packages_1225 import PRICE
    ok(all(PRICE['micaem'][len(p)] + PRICE['ir'][2] == c for _, c, p in CAP) and all(PRICE['arm'][len(p)] + PRICE['ir'][2] == c for _, c, p in SEAD), 'prices as the table says')
    src = one('TurretsJson', 'EU PylonTurret HARM ALARM'); w = weapon(src); (a,) = {r['AmmunitionId'] for r in rows('WeaponAmmunitionsJson', WeaponId=w)}
    na = g.add('AmmunitionsJson', A[a], {'Name': 'EU ARMAT (ALARM)', 'HUDName': 'ARMAT'}); nw = g.add('WeaponsJson', W[w], {'Name': 'EU ARMAT x1 (ALARM)', 'HUDName': 'ARMAT'}); nt = g.add('TurretsJson', T[src], {'Name': 'EU PylonTurret ARMAT'})
    for r in rows('TurretWeaponsJson', TurretId=src): g.add('TurretWeaponsJson', r, {'TurretId': nt, 'WeaponId': nw})
    em = one('TurretsJson', 'EU PylonTurret AMRAAM x1 MICA EM'); tip = old[0]['Turret7Id']; have = {r['TurretId'] for r in rows('TurretUnitsJson', UnitId=u)}; pat = rows('TurretUnitsJson', UnitId=u)[-1]; rafale = one('Units', OLD)
    aa = next(o for o in rows('OptionsJson', ModificationId=rows('ModificationsJson', UnitId=rafale)[0]['Id']) if ' CAP ' in o['UIName']); f5 = next(o for o in rows('OptionsJson', ModificationId=rows('ModificationsJson', UnitId=one('Units', F5))[0]['Id']) if 'SEAD' in o['UIName'])
    for n, (ui, cost, at) in enumerate([*CAP, *SEAD]):
        x = nt if 'SEAD' in ui else em; o = f5 if x == nt else aa
        g.add('OptionsJson', o, {'ModificationId': m['Id'], 'Name': f'EU {MIRAGE} {ui}', 'UIName': ui, 'Cost': cost, 'IsDefault': False, 'Order': len(old) + n, **{f'Turret{i}Id': tip if i in (7, 8) else x if i in at else EMPTY for i in range(1, 10)}})
    for x, wid, am in ((em, weapon(em), None), (nt, nw, na)):
        ok(x not in have, (x, 'new on the Mirage')); g.add('TurretUnitsJson', pat, {'UnitId': u, 'TurretId': x})
        r = rows('WeaponAmmunitionsJson', UnitId=rafale, WeaponId=wid)[0] if am is None else next(r for r in t['WeaponAmmunitionsJson'].values() if r and r['WeaponId'] == w and r['AmmunitionId'] == a)
        g.add('WeaponAmmunitionsJson', r, {'UnitId': u, **({} if am is None else {'WeaponId': wid, 'AmmunitionId': am})}); ok(r['Quantity'] == 1, 'one missile a pylon')
    rec['osama_mirage_1228'] = {'unit': u, 'loadouts': {o['UIName']: o['Cost'] for o in rows('OptionsJson', ModificationId=m['Id'])}, 'ARMAT': {'range': A[na]['GroundRange'], 'copy of': A[a]['HUDName'], 'model': T[nt]['ModelFileName']}}; return rec['osama_mirage_1228']
