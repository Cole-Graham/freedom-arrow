"""AIM-424 Malice for the F-35C (Osama 26 Dec 2026 21:43 PST, Virgil's channel: "for the f-35c so there's the aim malice the new missile. I wanted it to
be a r37 like missile but it goes the f-35c. How much should it be for each one? Can you add it to the game as a missile option? Also make a proper icon
of it ... if you have both bays selected with the malice you have total of two malice and two in 120").
The US Navy's long-range air-to-air missile, shown on 22 Aug 2026 (Navy fact file: 13.5 ft, 13.5 in body, 1,500 lb, "in excess of 250 nm", built by
Raytheon; for the F/A-18E/F, the F-35C and F/A-XX). The Navy's photo shows one in an F-35C bay with an AMRAAM on the bay door: one to a bay.
- Round: the R-37's numbers as they stand here (damage 19, reach 5500 = 11,000 m on the card, the reach of the AIM-174 and AIM-260 too), with the
  AIM-174's model and effects, the closest American shape in the game.
- Weapon and pylon: copies of the AIM-174's single-missile rows, so the timing is that of the AIM-174 and R-37.
- F-35C (741): one new option in each bay, "1x AIM-424 Malice". As every bay option of the F-35, it keeps the bay's own AMRAAM (mounts 3 and 4), so both
  bays give two Malice and two AMRAAM.
- Price 40 a bay: the S-70 Okhotnik's single R-37 in a bay is 40; pairs of R-37, AIM-174 and AIM-260 are 60 (30 each). The F-35C's two AMRAAM in a bay
  are 35.
- Pictures: FA_PLA_AIM424 on the weapon, FA_PLA_LOADOUT_AIM424 on the two options (tools/icons-src/make_aim424.py).
Rows from the 'plb' block, after every other row of it, so no number moves. Not fired in a game; the missile's model in the bay has not been looked at."""
F35C, R37, AIM174_ROUND, AIM174_WEAPON, AIM174_PYLON = 741, 312, 533, 679, 935
BAYS = {'Weapons F35A LeftBay': ('LeftBay F35A 1xAIM120', 'LeftBay F35C 1xAIM424', 'Turret1Id', 'Turret3Id'),
        'Weapons F35A RightPylon': ('RightBay F35A 1xAIM120', 'RightBay F35C 1xAIM424', 'Turret2Id', 'Turret4Id')}
HUD, UI, COST, AMRAAM_PYLON = 'AIM-424', '1x AIM-424 Malice', 40, 173
ICON, LOADOUT = 'FA_PLA_AIM424', 'FA_PLA_LOADOUT_AIM424'
SAME = ('Damage', 'StressDamage', 'TargetType', 'PenetrationAtMinRange', 'PenetrationAtGroundRange', 'MinimalRange', 'LowAltRange', 'HighAltRange', 'MaxSpeed',
        'Acceleration', 'Seeker', 'SeekerAngle', 'MaxSeekerDistance', 'BurnTime', 'RotationSpeed', 'LaunchMarginAngle', 'DispersionHorizontalRadius',
        'RadioFuseDistance', 'HealthAOERadius', 'SupplyCost', 'ResupplyTime')


def apply(t, g, ok, rec):
    U, A, W, T, M, O = t['Units'], t['AmmunitionsJson'], t['WeaponsJson'], t['TurretsJson'], t['ModificationsJson'], t['OptionsJson']
    rows = lambda tab, **kw: [r for r in sorted(t[tab].values(), key=lambda r: r['Id']) if r and all(r.get(k) == v for k, v in kw.items())]
    ok(U[F35C]['HUDName'].strip() == 'F-35C' and A[R37]['HUDName'] == 'R-37' and A[AIM174_ROUND]['HUDName'] == 'AIM-174' and W[AIM174_WEAPON]['HUDName'] == 'AIM-174'
       and T[AIM174_PYLON]['Name'] == 'PylonTurret AIM174 x1' and [r['WeaponId'] for r in rows('TurretWeaponsJson', TurretId=AIM174_PYLON)] == [AIM174_WEAPON],
       'F-35C 741, R-37 round 312, AIM-174 round 533, weapon 679 on pylon 935')
    ok(A[R37]['LowAltRange'] == A[R37]['HighAltRange'] == 5500.0 and A[R37]['Damage'] == 19.0, ('R-37: damage 19, reach 5500', A[R37]['Damage'], A[R37]['LowAltRange']))
    ok(not any(r and HUD in str(r.get('HUDName')) for tab in (A, W) for r in tab.values()), 'no AIM-424 row yet')
    mods = {m['Name']: m for m in rows('ModificationsJson', UnitId=F35C)}
    ok(set(BAYS) <= set(mods), ('F-35C bay slots', sorted(mods)))
    with g.scope('plb'):   # reserved block of the live China and later rows: no other row number moves
        look = {k: A[AIM174_ROUND][k] for k in ('ModelFileName', 'FXPreset', 'AudioPreset', 'HUDIcon')}
        ammo = g.add('AmmunitionsJson', A[R37], {'Name': 'Missile A2A AIM424 Plane', 'HUDName': HUD, **look})
        weapon = g.add('WeaponsJson', W[AIM174_WEAPON], {'Name': 'AAM AIM424 x1 Plane', 'HUDName': HUD, 'HUDIcon': ICON})
        pylon = g.add('TurretsJson', T[AIM174_PYLON], {'Name': 'PylonTurret AIM424 x1'})
        g.add('TurretWeaponsJson', rows('TurretWeaponsJson', TurretId=AIM174_PYLON)[0], {'TurretId': pylon, 'WeaponId': weapon})
        g.add('TurretUnitsJson', rows('TurretUnitsJson', UnitId=F35C, TurretId=AMRAAM_PYLON)[0], {'TurretId': pylon})
        g.add('WeaponAmmunitionsJson', rows('WeaponAmmunitionsJson', WeaponId=AIM174_WEAPON)[0], {'UnitId': F35C, 'WeaponId': weapon, 'AmmunitionId': ammo, 'Order': 0, 'Quantity': 1})
        new = {}
        for slot, (like, name, main, fixed) in BAYS.items():
            opts = rows('OptionsJson', ModificationId=mods[slot]['Id'])
            src = [o for o in opts if o['Name'] == like]
            ok(len(src) == 1 and src[0][main] == src[0][fixed] == AMRAAM_PYLON and all(o[fixed] == AMRAAM_PYLON for o in opts),
               (slot, 'every option keeps the bay AMRAAM on', fixed))
            new[slot] = g.add('OptionsJson', src[0], {'Name': name, 'UIName': UI, 'Cost': COST, 'IsDefault': False, 'Order': max(o['Order'] for o in opts) + 1,
                                                      'OptionPicture': LOADOUT, main: pylon})
    ok(all(A[ammo][k] == A[R37][k] for k in SAME), 'the Malice round has the R-37 numbers')
    for slot, oid in new.items():
        o = O[oid]; main, fixed = BAYS[slot][2:]
        ok(o[main] == pylon and o[fixed] == AMRAAM_PYLON and o['Cost'] == COST and not o['IsDefault']
           and sum(1 for k, v in o.items() if k.startswith('Turret') and k.endswith('Id') and v) == 2, (slot, 'one Malice and the bay AMRAAM'))
    ok(len(rows('WeaponAmmunitionsJson', UnitId=F35C, WeaponId=weapon)) == 1 and len(rows('TurretUnitsJson', UnitId=F35C, TurretId=pylon)) == 1
       and [r['UnitId'] for r in rows('WeaponAmmunitionsJson', WeaponId=weapon)] == [F35C], 'only the F-35C carries it')
    rec['osama_malice_1226'] = {'unit': F35C, 'round': ammo, 'weapon': weapon, 'pylon': pylon, 'options': sorted(new.values()), 'cost_per_bay': COST,
                                'reach': A[ammo]['HighAltRange'], 'damage': A[ammo]['Damage']}
    return rec['osama_malice_1226']
