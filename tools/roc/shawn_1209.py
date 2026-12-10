"""ROC changes from Shawn1989, 9 Dec 2026 (#roc, 17:3x PST). Runs inside g.scope('roc') after every other ROC row; no rows are added.

1. F-CK-1 A MLU loadouts: CAP 4x TC-1, 2x TC-2C (unchanged); SEAD 2x TC-1, 6x TC-2A (was 4); Standoff Strike 2x TC-1, 2x Wan Chien,
   4x TC-2A (was 2). The 2 new TC-2A go on the free pylons 5 and 6 (the CAP's AIM-9 pylons). Price: Shawn gave none, so each package
   takes the same donor price the TC-2A already uses (vanilla F-16CJ '2x AGM-88 HARM' option 882, 40 when ROC runs): SEAD 105 -> 145,
   Standoff 100 -> 140.
2. MICA EM (own round 2900005 and weapon 2900026, Mirage 2000-5 only):
   - Helicopters: TargetType 16 -> 24 (+ helicopter bit 8, as the AIM-9 / Magic II).
   - High and low altitude 6,000 m = 3000 raw (was 4000 raw, 8,000 m on the card).
   - Helicopters 2,500 m = 1250 raw in helicopter-range.json (HELI_AMMO; the batch adds it; HeliRange.cs reads it).
   - Shot reload -25%: TimeBetweenBursts 12-13 -> 9-9.75 s (the pylon-merge pause of a seeker round; the magazine is 1).
   - Maneuverability = AIM-9 data: RotationSpeed 90 -> 180 (plane AIM-9 59 and Magic II). LaunchMarginAngle (45, AIM-9 120) stays.
3. Kestrel ATGM (own round 2900001: ROC Marine AT, Kestrel ATGM Team): penetration 550 -> 650 mm; speed 600 m/s = MaxSpeed 142 -> 300 raw
   (card m/s = raw x 2); range 100-1,200 m = MinimalRange 50 (unchanged), GroundRange 500 -> 600. Acceleration 32 -> 75 so it reaches 300
   in its 4 s burn: with 32 it would never pass 133 and would fall below 0.3 x MaxSpeed at ~400 raw (docs/engine/missile-flight.md rule).
   Calculated reach with 75: ~1670 raw; 600 raw in ~3.9 s (was ~7.1 s).
4. SMAW Team card name -> 'Combined Arms Team' (HUDName; the internal Name 'ROC SMAW Team' stays, other ROC scripts key on it)."""
MLU, MIRAGE, SMAW = 'ROC F-CK-1 A MLU', 'ROC Mirage 2000-5', 'ROC SMAW Team'
TC2A_PYLON, HARM_PAIR = 2900047, 882
MICA_AMMO, MICA_WEAPON, KESTREL = 2900005, 2900026, 2900001
HELI_AMMO = {MICA_AMMO: 1250.0}
FIELDS = tuple(f'Turret{i}Id' for i in range(21))


def apply(t, g, ok, rec):
    U, A, W, O, M, WA = (t[k] for k in ('Units', 'AmmunitionsJson', 'WeaponsJson', 'OptionsJson', 'ModificationsJson', 'WeaponAmmunitionsJson'))
    uid = lambda n: next(i for i, u in U.items() if u and u.get('Name') == n)
    out = {}

    # 1. F-CK-1 A MLU.
    u = uid(MLU)
    pk = {o['UIName'].split(':')[0]: o for m in M.values() if m and m['UnitId'] == u and m['Type'] == 3
          for o in O.values() if o and o['ModificationId'] == m['Id']}
    ok(sorted(pk) == ['CAP', 'SEAD', 'Standoff Strike'] and O[HARM_PAIR]['UIName'] == '2x AGM-88 HARM' and O[HARM_PAIR]['Cost'] == 40,
       ('F-CK-1 A MLU packages and HARM price donor', sorted(pk), O[HARM_PAIR]['Cost']))
    inv = lambda o: {f: o[f] for f in FIELDS if o.get(f)}
    ok(not O[pk['SEAD']['Id']].get('Turret5Id') and not O[pk['SEAD']['Id']].get('Turret6Id') and pk['SEAD']['Cost'] == 105
       and not pk['Standoff Strike'].get('Turret5Id') and not pk['Standoff Strike'].get('Turret6Id') and pk['Standoff Strike']['Cost'] == 100,
       ('F-CK-1 A MLU pylons 5/6 free on SEAD and Standoff Strike', inv(pk['SEAD']), inv(pk['Standoff Strike'])))
    for name, ui in (('SEAD', 'SEAD: 2x TC-1, 6x TC-2A'), ('Standoff Strike', 'Standoff Strike: 2x TC-1, 2x Wan Chien, 4x TC-2A')):
        o = pk[name]
        g.put('OptionsJson', o['Id'], {'Turret5Id': TC2A_PYLON, 'Turret6Id': TC2A_PYLON, 'UIName': ui, 'Cost': o['Cost'] + O[HARM_PAIR]['Cost']})
    # Read back through turret -> weapon -> ammunition.
    TW, TU = t['TurretWeaponsJson'], t['TurretUnitsJson']
    got = {}
    for name, o in pk.items():
        o = O[o['Id']]; c = {}
        for f, tid in inv(o).items():
            ok(any(r and r['UnitId'] == u and r['TurretId'] == tid for r in TU.values()), ('MLU option turret registered', name, tid))
            for tw in (r for r in TW.values() if r and r['TurretId'] == tid):
                (wa,) = [r for r in WA.values() if r and r['UnitId'] == u and r['WeaponId'] == tw['WeaponId']]
                c[W[tw['WeaponId']]['HUDName']] = c.get(W[tw['WeaponId']]['HUDName'], 0) + wa['Quantity']
        got[name] = (c, o['Cost'])
    ok(got == {'CAP': ({'TC-2C': 2, 'TC-1': 4}, 75), 'SEAD': ({'TC-2A': 6, 'TC-1': 2}, 145),
               'Standoff Strike': ({'TC-2A': 4, 'Wan Chien': 2, 'TC-1': 2}, 140)}, ('F-CK-1 A MLU = Shawn 9 Dec', got))
    out['fck1_mlu'] = got

    # 2. MICA EM.
    a, w = A[MICA_AMMO], W[MICA_WEAPON]
    users = {r['UnitId'] for r in WA.values() if r and (r['AmmunitionId'] == MICA_AMMO or r['WeaponId'] == MICA_WEAPON)}
    ok(a['HUDName'] == 'MICA EM' and w['HUDName'] == 'MICA EM' and users == {uid(MIRAGE)}, ('MICA EM rows are the Mirage 2000-5 own rows', users))
    before = {k: a[k] for k in ('TargetType', 'LowAltRange', 'HighAltRange', 'RotationSpeed')} | {k: w[k] for k in ('TimeBetweenBurstsMin', 'TimeBetweenBurstsMax')}
    ok(before == {'TargetType': 16, 'LowAltRange': 4000.0, 'HighAltRange': 4000.0, 'RotationSpeed': 90.0, 'TimeBetweenBurstsMin': 12.0, 'TimeBetweenBurstsMax': 13.0}
       and A[59]['HUDName'] == 'AIM-9' and A[59]['RotationSpeed'] == 180.0 and A[59]['TargetType'] & 8, ('MICA EM before / AIM-9 donor', before))
    g.put('AmmunitionsJson', MICA_AMMO, {'TargetType': a['TargetType'] | 8, 'LowAltRange': 3000.0, 'HighAltRange': 3000.0, 'RotationSpeed': A[59]['RotationSpeed']})
    g.put('WeaponsJson', MICA_WEAPON, {'TimeBetweenBurstsMin': w['TimeBetweenBurstsMin'] * 0.75, 'TimeBetweenBurstsMax': w['TimeBetweenBurstsMax'] * 0.75})
    after = {k: A[MICA_AMMO][k] for k in ('TargetType', 'LowAltRange', 'HighAltRange', 'RotationSpeed')} | {k: W[MICA_WEAPON][k] for k in ('TimeBetweenBurstsMin', 'TimeBetweenBurstsMax')}
    ok(after == {'TargetType': 24, 'LowAltRange': 3000.0, 'HighAltRange': 3000.0, 'RotationSpeed': 180.0, 'TimeBetweenBurstsMin': 9.0, 'TimeBetweenBurstsMax': 9.75},
       ('MICA EM after', after))
    out['mica_em'] = {'before': before, 'after': after, 'helicopter_range_raw': HELI_AMMO[MICA_AMMO]}

    # 3. Kestrel ATGM.
    k = A[KESTREL]
    kb = {f: k[f] for f in ('PenetrationAtMinRange', 'PenetrationAtGroundRange', 'MaxSpeed', 'Acceleration', 'MinimalRange', 'GroundRange', 'BurnTime', 'MuzzleVelocity')}
    ok(k['HUDName'] == 'Kestrel ATGM' and kb == {'PenetrationAtMinRange': 550.0, 'PenetrationAtGroundRange': 550.0, 'MaxSpeed': 142.0, 'Acceleration': 32.0,
                                                'MinimalRange': 50.0, 'GroundRange': 500.0, 'BurnTime': 4.0, 'MuzzleVelocity': 5.0}
       and not k['LowAltRange'] and not k['HighAltRange'], ('Kestrel ATGM before', kb))
    g.put('AmmunitionsJson', KESTREL, {'PenetrationAtMinRange': 650.0, 'PenetrationAtGroundRange': 650.0, 'MaxSpeed': 300.0, 'Acceleration': 75.0, 'GroundRange': 600.0})
    ka = {f: A[KESTREL][f] for f in kb}
    ok(ka['MuzzleVelocity'] + ka['Acceleration'] * ka['BurnTime'] >= ka['MaxSpeed'], ('Kestrel ATGM reaches MaxSpeed in its burn', ka))
    out['kestrel_atgm'] = {'before': kb, 'after': ka, 'users': sorted({U[r['UnitId']]['Name'] for r in WA.values() if r and r['AmmunitionId'] == KESTREL})}

    # 4. SMAW Team -> Combined Arms Team.
    s = uid(SMAW)
    ok(U[s]['HUDName'] == 'SMAW Team', ('SMAW Team card name', U[s]['HUDName']))
    g.put('Units', s, {'HUDName': 'Combined Arms Team'})
    ok(U[s]['HUDName'] == 'Combined Arms Team' and U[s]['Name'] == SMAW, 'Combined Arms Team card name')
    out['rename'] = {s: ['SMAW Team', 'Combined Arms Team']}

    rec['roc_shawn_1209'] = {'source': 'Shawn1989 9 Dec 2026 #roc', **out, 'heli_ammo': {str(k): v for k, v in HELI_AMMO.items()},
                             'pricing': 'F-CK-1 A MLU +40 per added TC-2A pair (HARM donor 882), provisional', 'verified': 'data only; not game tested'}
    return out
