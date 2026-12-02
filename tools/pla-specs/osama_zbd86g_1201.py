"""ZBD-86G (Osama 1 Dec 2026 20:2x PST: "ZBD-86 doesn't show up in armory. IT should be 30 points without the atgm. With it it's 40 pts. It should be
renamed ZBD-86G and should have an autocannon not a 73mm grom").
The ZBD-86 transport (1063; offered to 7 Rocket Force infantry cards by pla_light_brigade_zbd86_1126.py) was DisplayInArmory False.
- Shown in the Arsenal, HUD name 'ZBD-86G', 20 -> 30 pts.
- Main gun: a copy of its mount-0 turret carrying the ZSL-92 family 30 mm autocannon (2011271, 38 AP + 88 HE as on the ZSL-92) instead of the
  73 mm low-pressure gun; the 73 mm ammo rows go.
- HJ-73 becomes optional: the ZBD-86 Recon (1258) layout is copied (No ATGM +0 default / HJ-73 Malyutka +10 on slot 1, turret rows 2018885,
  160, 2019196); the fixed HJ-73 mount (2010902) goes. 30 / 40 pts.
The 3D model still shows the Type 86 turret. Runs inside the plb block (new rows)."""
ZBD, RECON, GUN73, MOUNT0, MOUNT_HJ, AC30, ZSL92 = 1063, 1258, 2010887, 2010888, 2010902, 2011271, 1232


def apply(t, g, ok, rec):
    U, TU, TW, WA, M, O, T = (t[k] for k in ('Units', 'TurretUnitsJson', 'TurretWeaponsJson', 'WeaponAmmunitionsJson', 'ModificationsJson', 'OptionsJson',
                                              'TurretsJson'))
    rows = lambda tab, **kw: [r for r in sorted(t[tab].values(), key=lambda r: r['Id']) if r and all(r.get(k) == v for k, v in kw.items())]
    ok(U[ZBD]['HUDName'] == 'ZBD-86' and U[ZBD]['Cost'] == 20 and U[ZBD]['DisplayInArmory'] is False, ('ZBD-86 1063', U[ZBD]['HUDName'], U[ZBD]['Cost']))
    ok(sorted(r['TurretId'] for r in rows('TurretUnitsJson', UnitId=ZBD)) == sorted([MOUNT0, 2010896, MOUNT_HJ]), 'ZBD-86 turrets: 73 mm, MG, HJ-73')
    ok(not rows('ModificationsJson', UnitId=ZBD), 'ZBD-86 has no loadout slot yet')
    ok([W['WeaponId'] for W in rows('TurretWeaponsJson', TurretId=MOUNT0)] == [GUN73], 'mount 0 = 73 mm gun only')
    ac = rows('WeaponAmmunitionsJson', UnitId=ZSL92, WeaponId=AC30)
    ok(len(ac) == 2 and [r['Quantity'] for r in ac] == [38, 88], ('ZSL-92 30 mm ammo', [r['Quantity'] for r in ac]))
    # main gun: new turret = mount 0 with the 30 mm autocannon
    nt = g.add('TurretsJson', T[MOUNT0], {'Name': 'PLA ZBD-86G 30 mm autocannon mount'})
    tw = rows('TurretWeaponsJson', TurretId=MOUNT0)[0]
    g.add('TurretWeaponsJson', tw, {'TurretId': nt, 'WeaponId': AC30})
    tu0 = rows('TurretUnitsJson', UnitId=ZBD, TurretId=MOUNT0)[0]
    g.put('TurretUnitsJson', tu0['Id'], {'TurretId': nt})
    for r in rows('WeaponAmmunitionsJson', UnitId=ZBD, WeaponId=GUN73): g.remove('WeaponAmmunitionsJson', r['Id'])
    for r in ac: g.add('WeaponAmmunitionsJson', r, {'UnitId': ZBD})
    # HJ-73 optional, as on the ZBD-86 Recon
    g.remove('TurretUnitsJson', rows('TurretUnitsJson', UnitId=ZBD, TurretId=MOUNT_HJ)[0]['Id'])
    have = {r['TurretId'] for r in rows('TurretUnitsJson', UnitId=ZBD)}
    for r in rows('TurretUnitsJson', UnitId=RECON):
        if r['TurretId'] not in have and r['TurretId'] != MOUNT0: g.add('TurretUnitsJson', r, {'UnitId': ZBD}); have.add(r['TurretId'])
    rm = rows('ModificationsJson', UnitId=RECON)
    ok(len(rm) == 1, 'ZBD-86 Recon weapon package slot')
    nm = g.add('ModificationsJson', rm[0], {'UnitId': ZBD})
    for o in rows('OptionsJson', ModificationId=rm[0]['Id']): g.add('OptionsJson', o, {'ModificationId': nm})
    g.put('Units', ZBD, {'HUDName': 'ZBD-86G', 'Cost': 30, 'DisplayInArmory': True})
    opts = rows('OptionsJson', ModificationId=nm)
    ok([(o['UIName'], o['Cost'], bool(o['IsDefault'])) for o in opts] == [('No ATGM', 0, True), ('HJ-73 Malyutka', 10, False)], ('ZBD-86G options', opts))
    ok(sorted(r['TurretId'] for r in rows('TurretUnitsJson', UnitId=ZBD)) == sorted([nt, 2010896, 2018885, 160, 2019196]), 'ZBD-86G turret rows')
    ok(sorted(r['WeaponId'] for r in rows('WeaponAmmunitionsJson', UnitId=ZBD)) == sorted([AC30, AC30, 2010895, 2010901]), 'ZBD-86G ammo rows')
    rec['osama_zbd86g_1201'] = {'unit': ZBD, 'hud': 'ZBD-86G', 'cost': 30, 'turret': nt, 'options': [(o['Id'], o['UIName'], o['Cost']) for o in opts]}
    print('ZBD-86G 1201', rec['osama_zbd86g_1201'])
