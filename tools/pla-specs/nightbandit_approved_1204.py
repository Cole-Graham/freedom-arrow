"""NightxBandit patch recommendations, the rows Osama marked Approve (sheet 1SrGflnxo8rdmKt53cJjgAitwwaLI71R8sXlJEHrZ2tc, 'Recommendations';
Osama 4 Dec 2026 07:4x, thread 1573418243715113213: "apply all the approved items in this list from night bandit into the next dev build").
- Row 1  IL-76MD (281): ECM 0% -> 5%: its ability row moves from 'ECM Plane 00 Default' (44) to 'ECM Plane 05 Default' (53); the two rows differ
         only in ECMAccuracyMultiplier 1.0 -> 0.95 (25 flares unchanged).
- Row 3  BMPT Terminator (240): moved from Guard Tank Brigade (8) to Mechanized Infantry (15), same 4 cards.
- Row 13 BTR-90 Bakhcha-U turret option (1734): +15 -> +20.
- Row 18 MH-60M DAP (272) outer pylons: new 32x DAGR option = the inner 32x DAGR pods (turrets 488/726) on the outer slots (Turret4/5), +35,
         the price of the same inner option ("price accordingly").
- Row 19 MH-60M DAP outer pylons: new 8x JAGM option = the inner 4-rail JAGM pylon (turret 14) on both outer slots, +100, the price of the
         same inner option. Both new options reuse turrets, weapons and ammo rows the unit already has (no new turret/ammo rows).
- Row 22 Leopard 2A8 DM73 AP (602, used only by the Leopard 2A8): penetration at max range (700) 475 -> 500; close range 525 unchanged.
- Row 23 Leopard 2A8 (503): price +10, 235 -> 245 (the sheet's '260 -> 270' did not match the data; the +10 step is applied).
- Rows 30/31 (F-15E / F-15EX speed 900) were already queued (bb415a2b); not repeated here.
Adds two option rows, so it runs before the plb scope with the other row-adding sections."""


def apply(t, g, ok, rec):
    U, A, UA, SA, O, AM = (t[k] for k in ('Units', 'AbilitiesJson', 'UnitAbilitiesJson', 'SpecializationAvailabilitiesJson', 'OptionsJson', 'AmmunitionsJson'))
    out = {}
    # Row 1: IL-76MD 5% ECM
    ok(U[281]['HUDName'] == 'IL-76MD' and A[44]['Name'] == 'ECM Plane 00 Default' and A[53]['Name'] == 'ECM Plane 05 Default', 'IL-76 / ECM rows')
    ok({k for k in A[44] if A[44][k] != A[53].get(k)} == {'Id', 'Name', 'ECMAccuracyMultiplier'} and A[53]['ECMAccuracyMultiplier'] == 0.95, 'ECM 05 = ECM 00 with 0.95')
    (ua,) = [r for r in UA.values() if r and r['UnitId'] == 281]
    ok(ua['AbilityId'] == 44, ('IL-76 ability before', ua))
    g.put('UnitAbilitiesJson', ua['Id'], {'AbilityId': 53})
    out['IL-76MD'] = 'ECM 0% -> 5% (ability 44 -> 53, 25 flares)'
    # Row 3: BMPT to Mechanized
    ok(U[240]['HUDName'] == 'BMPT Terminator', 'BMPT unit')
    (sa,) = [r for r in SA.values() if r and r['UnitId'] == 240]
    ok(sa['SpecializationId'] == 8 and sa['MaxAvailabilityXp0'] == 4, ('BMPT availability before', sa))
    g.put('SpecializationAvailabilitiesJson', sa['Id'], {'SpecializationId': 15})
    out['BMPT Terminator'] = 'Guard Tank Brigade -> Mechanized Infantry, 4 cards'
    # Row 13: BTR-90 Bakhcha-U
    ok(O[1734]['UIName'] == 'Custom_Option_BakhchaU_turret' and O[1734]['Cost'] == 15 and not O[1734].get('ReplaceUnitId'), ('Bakhcha-U before', O[1734]['Cost']))
    g.put('OptionsJson', 1734, {'Cost': 20})
    out['BTR-90 Bakhcha-U'] = '+15 -> +20'
    # Rows 18/19: MH-60M DAP outer pylons
    outer = sorted([o for o in O.values() if o and o['ModificationId'] == 270], key=lambda o: o['Order'])
    ok([o['Id'] for o in outer] == [725, 726, 2094, 727, 2093] and U[272]['HUDName'] == 'MH-60M DAP', ('DAP outer before', [o['Id'] for o in outer]))
    ok((O[724]['Turret2Id'], O[724]['Turret3Id'], O[724]['Cost']) == (488, 726, 35) and (O[723]['Turret2Id'], O[723]['Turret3Id'], O[723]['Cost']) == (14, 14, 100), 'DAP inner DAGR/JAGM')
    ok((O[2094]['Turret4Id'], O[2094]['Turret5Id']) == (158, 727), 'outer 16x DAGR uses Turret4/5')
    ids = []
    for order, (ref, turrets, cost, name) in enumerate(((724, (488, 726), 35, 'OuterPylons MH60M DAP 32xDAGR'), (723, (14, 14), 100, 'OuterPylons MH60M DAP 8xJAGM')), start=5):
        ids.append(g.add('OptionsJson', O[2094], {'Name': name, 'UIName': O[ref]['UIName'], 'OptionPicture': O[ref]['OptionPicture'], 'Order': order,
                                                  'IsDefault': False, 'Cost': cost, 'Turret4Id': turrets[0], 'Turret5Id': turrets[1]}))
    after = [(o['UIName'], o['Cost']) for o in sorted([o for o in O.values() if o and o['ModificationId'] == 270], key=lambda o: o['Order'])]
    ok(after[-2:] == [('Custom_Option_32xDAGR', 35), ('Custom_Option_8xJAGM', 100)], ('DAP outer after', after))
    out['MH-60M DAP outer pylons'] = f'new 32x DAGR +35 and 8x JAGM +100 (options {ids})'
    # Row 22: Leopard 2A8 DM73 max-range penetration
    ok(AM[602]['Name'] == 'Round 120 Leo2A8 DM73 AP' and (AM[602]['PenetrationAtMinRange'], AM[602]['PenetrationAtGroundRange']) == (525.0, 475.0), 'DM73 before')
    ok({r['UnitId'] for r in t['WeaponAmmunitionsJson'].values() if r and r['AmmunitionId'] == 602} == {503}, 'DM73 used only by the Leopard 2A8')
    g.put('AmmunitionsJson', 602, {'PenetrationAtGroundRange': 500.0})
    out['Leopard 2A8 DM73 AP'] = 'penetration at 700 m 475 -> 500 (close 525)'
    # Row 23: Leopard 2A8 price
    ok(U[503]['HUDName'] == 'Leopard 2A8' and U[503]['Cost'] == 235 and U[503].get('OriginalCost', 0) == 0, ('Leopard 2A8 cost before', U[503]['Cost']))
    g.put('Units', 503, {'Cost': 245})
    out['Leopard 2A8'] = '235 -> 245'
    rec['nightbandit_approved_1204'] = out
    print('NIGHTBANDIT APPROVED', out)
