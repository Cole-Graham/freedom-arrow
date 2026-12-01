"""F-21 Super Tomcat (981): 2x AIM-120 AMRAAM option on the Inner Pylons (Lateralus 30 Nov 2026 22:4x PST, thread 1572962048705429598).
Built like the slot's 2x AIM-174 option (20302: inner pylons = Turret1Id/Turret2Id): both on the vanilla 'PylonTurret AMRAAM x1' (173, weapon 118
'AMRAAM', round 89), one missile per pylon. Price +30 (Lateralus 22:4x '30 points actually'; the vanilla F-16 Block 70 2x AIM-120 option 31139 is 35, its picture is reused). Order 2, not default.
New rows: the option, TurretUnits 981/173 (the unit lists every turret its options use) and the AMRAAM ammo row (981, 118, 89, 1)."""
F21, SLOT, AIM174_OPT, AMRAAM_TURRET, AMRAAM_W, AMRAAM_ROUND, PRICE_REF = 981, 2002002, 20302, 173, 118, 89, 31139


def apply(t, g, ok, rec):
    U, O, TU, TW, WA, T = (t[k] for k in ('Units', 'OptionsJson', 'TurretUnitsJson', 'TurretWeaponsJson', 'WeaponAmmunitionsJson', 'TurretsJson'))
    ok(U[F21]['HUDName'] == 'F-21 Super Tomcat' and t['ModificationsJson'][SLOT]['UnitId'] == F21 and t['ModificationsJson'][SLOT]['UIName'] == 'Custom_Slot_Inner_pylons', 'F-21 inner pylon slot')
    slot = sorted([o for o in O.values() if o and o['ModificationId'] == SLOT], key=lambda o: o['Order'])
    ok([(o['Id'], o['Order'], bool(o.get('IsDefault'))) for o in slot] == [(20301, 0, True), (20302, 1, False)], ('inner pylon options before', [(o['Id'], o['UIName']) for o in slot]))
    ref = O[AIM174_OPT]
    ok(ref['Turret1Id'] == ref['Turret2Id'] == 935 and not any(ref.get(f'Turret{i}Id') for i in (0, *range(3, 21))), 'AIM-174 option uses Turret1/2 only')
    ok(T[AMRAAM_TURRET]['Name'] == 'PylonTurret AMRAAM x1' and [r['WeaponId'] for r in TW.values() if r and r.get('TurretId') == AMRAAM_TURRET] == [AMRAAM_W], 'turret 173 = one AMRAAM')
    (wa_ref,) = [r for r in WA.values() if r and r['UnitId'] == 1290 and r['WeaponId'] == AMRAAM_W]   # KF-21: AMRAAM x1 pylon row
    ok((wa_ref['AmmunitionId'], wa_ref['Quantity']) == (AMRAAM_ROUND, 1), ('AMRAAM ammo row', wa_ref))
    ok(O[PRICE_REF]['UIName'] == '2x AIM-120 AMRAAM', 'picture reference 2x AIM-120')
    ok(not any(r for r in WA.values() if r and r['UnitId'] == F21 and r['WeaponId'] == AMRAAM_W), 'no AMRAAM 118 row on the F-21 yet')
    oid = g.add('OptionsJson', ref, {'Name': 'InnerPylons F21 2xAIM120', 'UIName': '2x AIM-120 AMRAAM', 'Order': 2, 'IsDefault': False, 'Cost': 30,
                                     'OptionPicture': O[PRICE_REF]['OptionPicture'], 'Turret1Id': AMRAAM_TURRET, 'Turret2Id': AMRAAM_TURRET})
    tu = next(r for r in TU.values() if r and r['UnitId'] == F21)
    if not any(r for r in TU.values() if r and r['UnitId'] == F21 and r['TurretId'] == AMRAAM_TURRET):g.add('TurretUnitsJson', tu, {'TurretId': AMRAAM_TURRET})
    g.add('WeaponAmmunitionsJson', wa_ref, {'UnitId': F21})
    after = [(o['Id'], o['UIName'], o['Cost']) for o in sorted([o for o in O.values() if o and o['ModificationId'] == SLOT], key=lambda o: o['Order'])]
    ok(len(after) == 3 and after[2][1:] == ('2x AIM-120 AMRAAM', 30), ('inner pylon options after', after))
    rec['f21_inner_amraam_1130'] = {'option': oid, 'slot_options': after}
    print('F-21 INNER AMRAAM 1130', after)
