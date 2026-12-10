"""F-CK-1 A MLU "CAS" package: 2x TC-1, 2x Qingyun FAE (Tim Gery 10 Dec 2026 10:2x #roc: "Added a new weapon loadout for the F-CK-1 A MLU: CAS
2x Qingyun FAE (Similar to the ODAB-500 but with a 200m blast radius and 70 damage points; classified as a high-drag bomb) 2x TC-1"; 10:2x
"F-CK-1 A MLU Weapon Configuration Modification CAS 2x Qingyun FAE (Damage: 80) 2x TC-2C 2x TC-1").
- Qingyun FAE = ROC copies of the game's ODAB-500 single-bomb weapon (479) and round (323): Damage 75 -> 80, blast (HealthAOERadius and
  StressAOERadius) 75 -> 100 raw (card 150 -> 200 m), TrajectoryType 400 -> 410, the high-drag type of the Mk82 Snakeye and FAB-ShL.
  Thermobaric effect, penetration, Ignore Cover 0.5 and icon stay the ODAB-500's.
- Pylon: a ROC copy of the ODAB-500 x1 pylon (649) carrying the Qingyun FAE, on pylons 1/2 (the outer TC-2A spots of SEAD); TC-2C on 3/4 as in CAP; TC-1 on the wingtips 7/8.
- Price 120, provisional: TC-1 pair 25 (SEAD 145 = 25 + 3 TC-2A pairs at 40) + TC-2C pair 25 (CAP 75 = 2 TC-1 pairs + 25) + 70, the game's
  Su-34 / Su-24M2 2x ODAB-500 option."""
UNIT, LABEL, COST = 'ROC F-CK-1 A MLU', 'CAS: 2x TC-1, 2x TC-2C, 2x Qingyun FAE', 120
ODAB_W, ODAB_A, ODAB_PYLON, ODAB_OPT = 479, 323, 649, 1152
TC1_TIP, STANDOFF_UI = 2900002, 'Standoff Strike'
DAMAGE = 80.0
FIELDS = tuple(f'Turret{i}Id' for i in range(21))


def apply(t, g, ok, rec):
    U, A, W, O, M, WA, TW, TU, T = (t[k] for k in ('Units', 'AmmunitionsJson', 'WeaponsJson', 'OptionsJson', 'ModificationsJson',
                                                   'WeaponAmmunitionsJson', 'TurretWeaponsJson', 'TurretUnitsJson', 'TurretsJson'))
    rows = lambda tab, **kw: sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])
    u = next(i for i, x in U.items() if x and x.get('Name') == UNIT)
    ok(W[ODAB_W]['HUDName'] == 'ODAB-500' and W[ODAB_W]['MagazineSize'] == 1 and A[ODAB_A]['HUDName'] == 'ODAB-500'
       and (A[ODAB_A]['Damage'], A[ODAB_A]['HealthAOERadius'], A[ODAB_A]['TrajectoryType']) == (75.0, 75.0, 400)
       and [r['WeaponId'] for r in rows('TurretWeaponsJson', TurretId=ODAB_PYLON)] == [ODAB_W] and O[ODAB_OPT]['Cost'] == 70,
       'ODAB-500 donors (weapon 479, round 323, pylon 649, option 1152)')
    pk = {o['UIName'].split(':')[0]: o for m in rows('ModificationsJson', UnitId=u, Type=3) for o in rows('OptionsJson', ModificationId=m['Id'])}
    ok(sorted(pk) == ['CAP', 'SEAD', STANDOFF_UI], ('F-CK-1 A MLU packages before', sorted(pk)))
    na = g.add('AmmunitionsJson', A[ODAB_A], {'Name': 'ROC Bomb 500kg Qingyun FAE', 'HUDName': 'Qingyun FAE', 'Damage': DAMAGE,
                                               'HealthAOERadius': 100.0, 'StressAOERadius': 100.0, 'TrajectoryType': 410})
    nw = g.add('WeaponsJson', W[ODAB_W], {'Name': 'ROC Bomb Qingyun FAE x1', 'HUDName': 'Qingyun FAE'})
    nt = g.add('TurretsJson', T[ODAB_PYLON], {'Name': 'ROC aircraft Qingyun FAE pylon'})
    g.add('TurretWeaponsJson', rows('TurretWeaponsJson', TurretId=ODAB_PYLON)[0], {'TurretId': nt, 'WeaponId': nw})
    tu = rows('TurretUnitsJson', UnitId=u, TurretId=pk[STANDOFF_UI]['Turret3Id'])   # the Wan Chien pylon's registration row
    ok(len(tu) == 1, ('Wan Chien pylon registration to copy', tu))
    g.add('TurretUnitsJson', tu[0], {'TurretId': nt})
    tc1 = rows('WeaponAmmunitionsJson', UnitId=u, WeaponId=W[[r for r in rows('TurretWeaponsJson', TurretId=TC1_TIP)][0]['WeaponId']]['Id'])
    ok(len(tc1) == 1, ('TC-1 ammo row to copy', tc1))
    g.add('WeaponAmmunitionsJson', tc1[0], {'WeaponId': nw, 'AmmunitionId': na, 'Quantity': 1})
    base = pk[STANDOFF_UI]
    fields = {f: 0 for f in FIELDS if base.get(f)}
    tc2c = pk['CAP']['Turret3Id']
    ok([W[r['WeaponId']]['HUDName'] for r in rows('TurretWeaponsJson', TurretId=tc2c)] == ['TC-2C'] and pk['CAP']['Turret4Id'] == tc2c, ('CAP TC-2C pylon 3/4', tc2c))
    fields.update({'Turret1Id': nt, 'Turret2Id': nt, 'Turret3Id': tc2c, 'Turret4Id': tc2c, 'Turret7Id': TC1_TIP, 'Turret8Id': TC1_TIP})
    no = g.add('OptionsJson', base, {**fields, 'UIName': LABEL, 'Name': 'ROC F-CK-1 A MLU CAS', 'Cost': COST,
                                     'Order': max(o['Order'] for o in pk.values()) + 1, 'OptionPicture': O[ODAB_OPT]['OptionPicture']})
    # read back through turret -> weapon -> ammunition, as shawn_1209.py
    c = {}
    for f in FIELDS:
        tid = O[no].get(f)
        if not tid: continue
        ok(rows('TurretUnitsJson', UnitId=u, TurretId=tid), ('CAS turret registered', f, tid))
        for tw in rows('TurretWeaponsJson', TurretId=tid):
            (wa,) = rows('WeaponAmmunitionsJson', UnitId=u, WeaponId=tw['WeaponId'])
            c[W[tw['WeaponId']]['HUDName']] = c.get(W[tw['WeaponId']]['HUDName'], 0) + wa['Quantity']
    a = A[na]
    ok(c == {'TC-1': 2, 'TC-2C': 2, 'Qingyun FAE': 2} and O[no]['Cost'] == COST
       and (a['Damage'], a['HealthAOERadius'], a['StressAOERadius'], a['TrajectoryType']) == (DAMAGE, 100.0, 100.0, 410)
       and {r['UnitId'] for r in WA.values() if r and r['AmmunitionId'] == na} == {u}, ('F-CK-1 A MLU CAS readback', c, O[no]['Cost']))
    out = {'option': no, 'loadout': c, 'cost': COST, 'weapon': nw, 'ammo': na, 'pylon': nt,
           'bomb': {k: a[k] for k in ('Damage', 'HealthAOERadius', 'StressAOERadius', 'TrajectoryType', 'IgnoreCover', 'PenetrationAtMinRange')}}
    rec['roc_fck1_cas_1210'] = out
    return out
