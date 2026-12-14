"""ZBD-86G / ZBD-86 Recon HJ-73 option: no more spawn failure (Lateralus 13 Dec 2026 20:2x PST, thread 1568104480459722894: "yes proceed with the proposal").
0.9.13b 2v2 Jelgavas Pils (fight 10170127): Blitz-War's ZBD-86G failed its CombatSystem set-up at spawn (IndexOutOfRange in
UnitEcsBuilder.SetupWeaponComponents), had no TurretComponent, and the target search then threw every frame and froze his battle; when he left, the
unit froze his teammate the same way. R2 logs 12-14 Dec: this unit row ("PLA Catalogue Type 86 — original turret") is the only spawn failure (20x).
Cause (body-turret-weapon-points rule): the "HJ-73 Malyutka" option put turret 2019196 (Type 86 MG Order 0 + HJ-73 Order 1) on body slot 1, and the
native body (FA/PLA/cattype86originalturret) has one weapon point on slot 1, so the HJ-73 at index 1 is out of range. The default "No ATGM" option
(MG only on slot 1) is fine.
Fix: the HJ-73 option keeps the MG mount on slot 1 and puts the HJ-73 on its own BMP-1P launcher mount on slot 2 (turret 2018885, the slot-2 row both
units already have); "No ATGM" names the empty slot-2 turret (160). The HJ-73 moves to Order 0: a mount's weapon orders must run 0..n-1
(check_mount_weapons.py: a gap leaves a null and Turrets.CloneWithClonedWeaponsAndTurrets throws), so it fires from the launcher's first point.
Prices and ammunition are unchanged."""
UNITS = (1063, 1258)
MG_MOUNT, MG_HJ73, HJ73_MOUNT, EMPTY, HJ73 = 2010896, 2019196, 2018885, 160, 2010901


def apply(t, g, ok, rec):
    TU, TW, M, O = (t[k] for k in ('TurretUnitsJson', 'TurretWeaponsJson', 'ModificationsJson', 'OptionsJson'))
    rows = lambda tab, **kw: [r for r in sorted(t[tab].values(), key=lambda r: r['Id']) if r and all(r.get(k) == v for k, v in kw.items())]
    done = []
    for u in UNITS:
        slot2 = sorted(r['TurretId'] for r in rows('TurretUnitsJson', UnitId=u, Order=2))
        ok(slot2 == sorted([EMPTY, HJ73_MOUNT]), (u, 'slot 2 rows', slot2))
        mods = rows('ModificationsJson', UnitId=u)
        ok(len(mods) == 1, (u, 'one weapon-package slot', [m['Id'] for m in mods]))
        opts = rows('OptionsJson', ModificationId=mods[0]['Id'])
        by = {o['UIName']: o for o in opts}
        ok(set(by) == {'No ATGM', 'HJ-73 Malyutka'}, (u, 'options', list(by)))
        ok(by['HJ-73 Malyutka']['Turret1Id'] == MG_HJ73 and by['No ATGM']['Turret1Id'] == MG_MOUNT, (u, 'option slot-1 turrets'))
        g.put('OptionsJson', by['HJ-73 Malyutka']['Id'], {'Turret1Id': MG_MOUNT, 'Turret2Id': HJ73_MOUNT})
        g.put('OptionsJson', by['No ATGM']['Id'], {'Turret2Id': EMPTY})
        done.append((u, by['No ATGM']['Id'], by['HJ-73 Malyutka']['Id']))
    tw = rows('TurretWeaponsJson', TurretId=HJ73_MOUNT)
    ok([(r['WeaponId'], r['Order']) for r in tw] == [(HJ73, 1)], ('HJ-73 mount weapon', [(r['WeaponId'], r['Order']) for r in tw]))
    g.put('TurretWeaponsJson', tw[0]['Id'], {'Order': 0})
    rec['lateralus_zbd86_hj73_1213'] = {'units': done, 'hj73_mount': HJ73_MOUNT, 'hj73_order': 0}
    print('ZBD-86 HJ-73 slot fix 1213', rec['lateralus_zbd86_hj73_1213'])
