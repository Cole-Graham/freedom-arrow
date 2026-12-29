"""KF51 Panther: its own 130 mm gun with autoloader and 24 rounds (Osama 29 Dec 2026 02:15-02:17 PST, Virgil's channel): "KF51 should have 24 rounds total, 12 APFSDS, 6 HEAT and 6 HE its 6-7
seconds autoloaded"; "its APFSDS should keep 525-575 penetration but have 12 damage"; "HEAT and HE should have slightly increased damage since this is a 130 mm gun".
Before: the SEP v3's M256 120 mm (6-7 s, a loader) with 16 / 16 / 8 of the American rounds, 10 / 9.5 / 9.5 damage.
- Gun: the Leopard 2A8's L/55A1 row (Rheinmetall's sound and picture, the same 6-7 s) with the autoloader. Name of the real gun: Rh-130 L/52.
- Rounds: copies of the three rounds it had. APFSDS 10 -> 12, HEAT and HE 9.5 -> 10.5 (Virgil's reading of "slightly"); penetration, blast and range stay. Their names start with "Round 130" and hold
  APFSDS / HEAT, which the conquest crit rule reads (CritRule.TankGun).
- The turrets are the SEP v3's and shared with ten other tanks, so the KF51 gets copies: both main turrets with their two stations each, and its armour options point at the copies."""
NAME = 'DE KF51 Panther'
ROUNDS = ((1, 'APFSDS', 12.0, 12, 16), (2, 'HEAT', 10.5, 6, 16), (540, 'HE', 10.5, 6, 8))   # parent round, kind, damage, quantity, quantity before


def apply(t, g, ok, rec):
    U, W, A, T = (t[k] for k in ('Units', 'WeaponsJson', 'AmmunitionsJson', 'TurretsJson'))
    rows = lambda tab, **kw: sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])
    (uid,) = [i for i, u in U.items() if u and u['Name'] == NAME]
    before = {r['AmmunitionId']: r for r in rows('WeaponAmmunitionsJson', UnitId=uid, WeaponId=266)}
    ok({a: r['Quantity'] for a, r in before.items()} == {a: q for a, _, _, _, q in ROUNDS}, ('KF51 rounds before', before))
    ok((A[1]['PenetrationAtMinRange'], A[1]['PenetrationAtGroundRange'], A[1]['Damage'], A[2]['Damage'], A[540]['Damage']) == (575.0, 525.0, 10.0, 9.5, 9.5), 'M829A4, M830A1, M1147 before')
    ok(W[719]['HUDName'] == 'L/55A1 120mm' and not any(w and w['HUDName'] == 'Rh-130 L/52' for w in W.values()), 'L/55A1 row; new gun name')
    gun = g.add('WeaponsJson', W[719], {'Name': 'MainGun 130 KF51 Rh-130 L52 autoloader', 'HUDName': 'Rh-130 L/52', 'AutoLoaded': True, 'MagazineReloadTimeMin': 6.0, 'MagazineReloadTimeMax': 7.0})
    for order, (aid, kind, damage, n, _) in enumerate(ROUNDS):
        new = g.add('AmmunitionsJson', A[aid], {'Name': f'Round 130 Rh-130 {kind}', 'HUDName': f'130mm {kind}', 'Damage': damage})
        g.put('WeaponAmmunitionsJson', before[aid]['Id'], {'WeaponId': gun, 'AmmunitionId': new, 'Quantity': n, 'Order': order})
    # turrets: parents first, then the stations on them
    link = rows('TurretUnitsJson', UnitId=uid)
    new = {}
    for r in sorted(link, key=lambda r: T[r['TurretId']]['ParentTurretId'] or 0):
        old = r['TurretId']; parent = T[old]['ParentTurretId']
        ok(not parent or parent in new, ('KF51 station on a turret of its own', T[old]['Name']))
        new[old] = g.add('TurretsJson', T[old], {'ParentTurretId': new[parent]} if parent else {})
        for w in rows('TurretWeaponsJson', TurretId=old): g.add('TurretWeaponsJson', w, {'TurretId': new[old], 'WeaponId': gun if w['WeaponId'] == 266 else w['WeaponId']})
        g.put('TurretUnitsJson', r['Id'], {'TurretId': new[old]})
    opts = [o for m in rows('ModificationsJson', UnitId=uid) for o in rows('OptionsJson', ModificationId=m['Id'])]
    for o in opts:
        change = {k: new[v] for k, v in o.items() if k.startswith('Turret') and k.endswith('Id') and v}
        if change: g.put('OptionsJson', o['Id'], change)
    mine = {r['TurretId'] for r in rows('TurretUnitsJson', UnitId=uid)}
    ok(mine == set(new.values()) and all({r['UnitId'] for r in rows('TurretUnitsJson', TurretId=i)} == {uid} for i in mine), 'KF51: turrets of its own')
    ok(all(v in mine for m in rows('ModificationsJson', UnitId=uid) for o in rows('OptionsJson', ModificationId=m['Id']) for k, v in o.items() if k.startswith('Turret') and k.endswith('Id') and v), 'KF51: options use its own turrets')
    ok(sum(w['WeaponId'] == gun for i in mine for w in rows('TurretWeaponsJson', TurretId=i)) == 2 and not any(w['WeaponId'] == 266 for i in mine for w in rows('TurretWeaponsJson', TurretId=i)), 'KF51: the 130 mm gun on both main turrets')
    got = [(A[r['AmmunitionId']]['HUDName'], r['Quantity'], A[r['AmmunitionId']]['Damage'], A[r['AmmunitionId']]['PenetrationAtMinRange'], A[r['AmmunitionId']]['PenetrationAtGroundRange']) for r in sorted(rows('WeaponAmmunitionsJson', UnitId=uid, WeaponId=gun), key=lambda r: r['Order'])]
    ok(got == [('130mm APFSDS', 12, 12.0, 575.0, 525.0), ('130mm HEAT', 6, 10.5, 400.0, 400.0), ('130mm HE', 6, 10.5, 120.0, 120.0)], ('KF51 rounds', got))
    out = {'unit': uid, 'gun': gun, 'rounds': got, 'turrets': new, 'options': len(opts), 'cost': U[uid]['Cost']}
    rec['osama_kf51_1229'] = out
    return out
