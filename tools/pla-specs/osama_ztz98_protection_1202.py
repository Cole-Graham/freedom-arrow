"""ZTZ-98: the LSDW and JD-3 jammer options removed (Osama 2 Dec 2026 00:2x PST, thread 1572407822849810463: "ztz-98 (also remove jammer and lsdw
options on this)"). Protection slot 3000006 keeps only 'No protection' (turret 2011382, no laser or ECM ability). The LSDW option's own turret goes
with the ZTZ-98's mount row (the turret itself is shared with other units), and its weapon ammo rows on the ZTZ-98 go when no remaining ZTZ-98 turret
fires the weapon. Runs after every other ZTZ-98 section."""
UNIT, MOD, LSDW, JAMMER = 1309, 3000006, 29020, 29021


def apply(t, g, ok, rec):
    U, O, M = t['Units'], t['OptionsJson'], t['ModificationsJson']
    TU, TW, WA = t['TurretUnitsJson'], t['TurretWeaponsJson'], t['WeaponAmmunitionsJson']
    ok(U[UNIT]['Name'] == 'PLA ZTZ-98' and M[MOD]['UnitId'] == UNIT, 'ZTZ-98 1309, protection slot 3000006')
    before = sorted((x['Id'], x['UIName'], x['Cost']) for x in O.values() if x and x['ModificationId'] == MOD)
    ok(before == [(29019, 'Custom_Option_None', 0), (LSDW, 'LSDW', 60), (JAMMER, 'JD-3 jammer', 20)], ('ZTZ-98 protection options before', before))
    turrets = {O[o].get(k) for o in (LSDW, JAMMER) for k in ('Turret0Id', 'Turret1Id', 'Turret2Id') if O[o].get(k)}
    g.remove('OptionsJson', LSDW); g.remove('OptionsJson', JAMMER)
    gone = {'turrets': [], 'ammo_rows': []}
    mods = {k for k, m in M.items() if m and m['UnitId'] == UNIT}
    used = {x.get(k) for x in O.values() if x and x['ModificationId'] in mods for k in ('Turret0Id', 'Turret1Id', 'Turret2Id')}
    for turret in sorted(turrets - used):   # this unit's mount row for a turret none of its options picks any more
        tu = [r for r in TU.values() if r and r['TurretId'] == turret]
        weapons = [r['WeaponId'] for r in TW.values() if r and r['TurretId'] == turret]
        for r in tu:
            if r['UnitId'] == UNIT: g.remove('TurretUnitsJson', r['Id'])
        if not any(r['UnitId'] != UNIT for r in tu):   # the turret is the ZTZ-98's alone
            for r in [r for r in TW.values() if r and r['TurretId'] == turret]: g.remove('TurretWeaponsJson', r['Id'])
            if turret in t['TurretsJson']: g.remove('TurretsJson', turret)
        gone['turrets'].append(turret)
        still = {r['TurretId'] for r in TU.values() if r and r['UnitId'] == UNIT}
        for w in weapons:
            if not any(r and r['WeaponId'] == w and r['TurretId'] in still for r in TW.values()):
                for r in [r for r in WA.values() if r and r['UnitId'] == UNIT and r['WeaponId'] == w]: g.remove('WeaponAmmunitionsJson', r['Id']); gone['ammo_rows'].append(r['Id'])
    left = sorted((x['Id'], x['UIName'], x['Cost']) for x in O.values() if x and x['ModificationId'] == MOD)
    ok(left == [(29019, 'Custom_Option_None', 0)], ('ZTZ-98 protection left', left))
    rec['osama_ztz98_protection_1202'] = {'removed': [[LSDW, 'LSDW', 60], [JAMMER, 'JD-3 jammer', 20]], **gone, 'left': left}
    print('ZTZ-98 LSDW / jammer removed', rec['osama_ztz98_protection_1202'])
