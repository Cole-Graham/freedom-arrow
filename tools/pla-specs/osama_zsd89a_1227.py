"""ZSD-89A: 40 -> 30 points, its 12.7 mm machine gun back (Osama 27 Dec 2026 20:56 PST, Virgil's channel: "30 points with machine gun sounds good added to our next Dev
build"). On 13 Nov it took the M1283 AMPV's stats "just no weapons" at 25 points, on 16 Nov it went to 40; the AMPV has a .50 and costs 25. It keeps the AMPV's armor, 12 seats and
its 800 supplies (AMPV 500), hence 30. The gun goes on the mount it had (turret 2010930, left without a user since), 200 rounds as the ZSD-05, the M113A3 and the AMPV,
and with the ZSD-05's round: damage 0.8, that of the .50 cal, where its own old round had 1.0.
Only the card in play (1248, Heavy CAB transport); the hidden copies 1065, 1249 and 1250 stay as they are."""
ZSD89A, MOUNT, SISTER, ROUNDS, ROUND, ZSD05 = 1248, 2010930, 1064, 200, 2020757, 1412      # SISTER: the hidden ZSD-89, which kept the same gun; its rows are the templates


def apply(t, g, ok, rec):
    U, W, A = t['Units'], t['WeaponsJson'], t['AmmunitionsJson']
    rows = lambda tab, **kw: sorted((r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())), key=lambda r: r['Id'])
    ok((U[ZSD89A]['HUDName'], U[ZSD89A]['Cost'], U[SISTER]['HUDName']) == ('ZSD-89A', 40, 'ZSD-89') and not U[ZSD89A].get('OriginalCost'), ('ZSD-89A at 40', U[ZSD89A]['Cost']))
    ok(not rows('TurretUnitsJson', UnitId=ZSD89A) and not rows('WeaponAmmunitionsJson', UnitId=ZSD89A) and not rows('TurretUnitsJson', TurretId=MOUNT), 'unarmed, and its old mount is free')
    gun = [r['WeaponId'] for r in rows('TurretWeaponsJson', TurretId=MOUNT)]
    ok(len(gun) == 1 and W[gun[0]]['HUDName'] == 'QJC-88 12.7 mm', ('the old mount carries the 12.7 mm', gun))
    load = rows('WeaponAmmunitionsJson', UnitId=SISTER)
    ok(len(load) == 1 and A[load[0]['AmmunitionId']]['HUDName'] == 'QJC-88 12.7 mm ammunition', 'the ZSD-89 has one gun, one round')
    ok(A[ROUND]['Damage'] == 0.8 and any(r['AmmunitionId'] == ROUND for r in rows('WeaponAmmunitionsJson', UnitId=ZSD05)), "the ZSD-05's 12.7 mm round, damage 0.8")
    with g.scope('plb'):   # reserved block of the live China and later rows: no other row number moves
        g.add('TurretUnitsJson', rows('TurretUnitsJson', UnitId=SISTER)[0], {'UnitId': ZSD89A, 'TurretId': MOUNT})
        g.add('WeaponAmmunitionsJson', load[0], {'UnitId': ZSD89A, 'WeaponId': gun[0], 'AmmunitionId': ROUND, 'Quantity': ROUNDS})
    g.put('Units', ZSD89A, {'Cost': 30})
    r = rows('WeaponAmmunitionsJson', UnitId=ZSD89A)
    ok(len(r) == len(rows('TurretUnitsJson', UnitId=ZSD89A)) == 1 and (r[0]['WeaponId'], r[0]['Quantity'], U[ZSD89A]['Cost'], U[ZSD89A]['InfantrySlots']) == (gun[0], ROUNDS, 30, 12), 'ZSD-89A: one 12.7 mm, 30 points, 12 seats')
    rec['osama_zsd89a_1227'] = {'unit': ZSD89A, 'cost': [40, 30], 'weapon': gun[0], 'rounds': ROUNDS}
    return rec['osama_zsd89a_1227']
