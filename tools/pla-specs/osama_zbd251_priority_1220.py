"""ZBD-251: the 40 mm gun stays the turret's main weapon (Osama 20 Dec 2026 20:5x PST, thread 1567745029781454889: "just found an issue where
the zbd-251 won't shoot its autocannon if the HE atgm is being fired").
Cause (read from game code 10 Dec, TargetUpdateSystem.TrySetAsActiveWeapon; not measured in a game): a turret has one active weapon, the one
with the lowest TurretWeapons.WeaponPriority that has a target. The other weapons on that turret are pulled onto its target and lose their own
target when their round cannot engage it. The ZBD-251 turret had the 40 mm CT, the HJ-16 and the ABZ-13 all at priority 0, so a missile with
a target could be the active weapon and hold the gun on a target past the gun's 1,200 m.
Vanilla IFVs with an autocannon and a command-guided ATGM on one turret always put the gun first: Bradley 25 mm 0 / TOW 2, BMD-2 30 mm 0 /
Konkurs 2, BMP-3 Epokha 57 mm 0 / Kornet 1 / Bulat 2, Kurganets-25 57 mm 0 / Kornet-M 2 / Bulat 3. The ZBD-251 follows the Kurganets:
40 mm 0, HJ-16 2, ABZ-13 3. Nothing else changes."""
UNIT, TURRET = 'PLA Catalogue ZBD-251', 2010736
WANT = {'40 mm CT': 0, 'HJ-16': 2, 'ABZ-13 anti-personnel': 3}


def apply(t, g, ok, rec):
    U, W, TW = t['Units'], t['WeaponsJson'], t['TurretWeaponsJson']
    users = sorted({r['UnitId'] for r in t['TurretUnitsJson'].values() if r and r['TurretId'] == TURRET})
    users += sorted({t['ModificationsJson'][o['ModificationId']]['UnitId'] for o in t['OptionsJson'].values()
                     if o and any(o.get(f'Turret{i}Id') == TURRET for i in range(21))} - set(users))
    ok(len(users) == 1 and U[users[0]]['Name'] == UNIT, (TURRET, 'only the ZBD-251 uses this turret', users))
    rows = sorted([r for r in TW.values() if r and r['TurretId'] == TURRET], key=lambda r: r['Order'])
    ok([(W[r['WeaponId']]['HUDName'], r['WeaponPriority']) for r in rows] == [(n, 0) for n in WANT], (UNIT, 'before: gun and both missiles at priority 0',
       [(W[r['WeaponId']]['HUDName'], r['WeaponPriority']) for r in rows]))
    for r in rows:
        if r['WeaponPriority'] != WANT[W[r['WeaponId']]['HUDName']]: g.put('TurretWeaponsJson', r['Id'], {'WeaponPriority': WANT[W[r['WeaponId']]['HUDName']]})
    got = {W[r['WeaponId']]['HUDName']: r['WeaponPriority'] for r in rows}
    ok(got == WANT, (UNIT, 'gun 0, HJ-16 2, ABZ-13 3', got))
    rec['osama_zbd251_priority_1220'] = {'unit': users[0], 'turret': TURRET, 'priority': got}
    return rec['osama_zbd251_priority_1220']
