"""Z-10K: no AKD-10 loadouts (Osama 3 Dec 2026 09:39 PST, thread 1572407822849810463 "China cosmetic work": "Let's remove it from the Z-10k since
they have other helos that can use it. Remove the akd-10 loadout"). The AKD-10 stays on the Z-10U, Z-19 and Z-21.
Weapon package slot 2017056 loses its three AKD-10 options: 'Heavy anti-armor (AKD-10)' (24493, +115, the default), 'Multirole (8x AKD-10,
14x FS-70A)' (24497, +105) and 'Multirole (8x AKD-10, 14x FS-90A)' (24498, +115). 'Heavy anti-armor (AKD-9)' (24494, +75) becomes the default.
The AKD-10 pylon's mount row on the Z-10K goes (the turret itself is shared with other units), and the Z-10K's AKD-10 ammo rows go when no
remaining Z-10K turret fires the weapon (same clean-up as osama_ztz98_protection_1202). Runs after every other Z-10K section."""
UNIT, MOD = 913, 2017056
DROP = {24493: 'Heavy anti-armor (AKD-10)', 24497: 'Multirole (8x AKD-10, 14x FS-70A)', 24498: 'Multirole (8x AKD-10, 14x FS-90A)'}
NEW_DEFAULT = 24494
TK = tuple(f'Turret{i}Id' for i in range(21))


def apply(t, g, ok, rec):
    U, O, M = t['Units'], t['OptionsJson'], t['ModificationsJson']
    TU, TW, WA, A = t['TurretUnitsJson'], t['TurretWeaponsJson'], t['WeaponAmmunitionsJson'], t['AmmunitionsJson']
    ok(U[UNIT]['Name'] == 'PLA Z-10K' and M[MOD]['UnitId'] == UNIT, 'Z-10K 913, weapon package 2017056')
    ok(all(O[o]['ModificationId'] == MOD and O[o]['UIName'] == n for o, n in DROP.items()), ('Z-10K AKD-10 options', {o: O[o]['UIName'] for o in DROP}))
    ok(O[NEW_DEFAULT]['UIName'] == 'Heavy anti-armor (AKD-9)' and O[NEW_DEFAULT]['ModificationId'] == MOD, 'AKD-9 option')
    turrets = {O[o].get(k) for o in DROP for k in TK if O[o].get(k)}
    for o in DROP: g.remove('OptionsJson', o)
    g.put('OptionsJson', NEW_DEFAULT, {'IsDefault': True})
    gone = {'turrets': [], 'ammo_rows': []}
    mods = {k for k, m in M.items() if m and m['UnitId'] == UNIT}
    used = {x.get(k) for x in O.values() if x and x['ModificationId'] in mods for k in TK}
    for turret in sorted(turrets - used):
        tu = [r for r in TU.values() if r and r['TurretId'] == turret]
        weapons = [r['WeaponId'] for r in TW.values() if r and r['TurretId'] == turret]
        for r in tu:
            if r['UnitId'] == UNIT: g.remove('TurretUnitsJson', r['Id'])
        if not any(r['UnitId'] != UNIT for r in tu):
            for r in [r for r in TW.values() if r and r['TurretId'] == turret]: g.remove('TurretWeaponsJson', r['Id'])
            if turret in t['TurretsJson']: g.remove('TurretsJson', turret)
        gone['turrets'].append(turret)
        still = {r['TurretId'] for r in TU.values() if r and r['UnitId'] == UNIT}
        for w in weapons:
            if not any(r and r['WeaponId'] == w and r['TurretId'] in still for r in TW.values()):
                for r in [r for r in WA.values() if r and r['UnitId'] == UNIT and r['WeaponId'] == w]: g.remove('WeaponAmmunitionsJson', r['Id']); gone['ammo_rows'].append(r['Id'])
    left = sorted((x['Id'], x['UIName'], x['Cost'], bool(x.get('IsDefault'))) for x in O.values() if x and x['ModificationId'] == MOD)
    ok(not any('AKD-10' in n for _, n, _, _ in left) and sum(d for *_, d in left) == 1 and (NEW_DEFAULT, 'Heavy anti-armor (AKD-9)', 75, True) in left, ('Z-10K options left', left))
    ok(not any(r and r['UnitId'] == UNIT and A[r['AmmunitionId']]['Name'] == 'PLA air AKD-10' for r in WA.values()), 'no AKD-10 rounds on the Z-10K')
    rec['osama_z10k_no_akd10_1203'] = {'removed': DROP, **gone, 'left': left}
    print('Z-10K AKD-10 removed', rec['osama_z10k_no_akd10_1203'])
