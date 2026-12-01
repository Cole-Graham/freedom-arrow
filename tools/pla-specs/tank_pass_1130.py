"""Tank pass, 30 Nov 2026 (Osama 15:00 PST, thread 1567745029781454889). Armour values are the raw game values (same scale as penetration);
"front" = KinArmorFront / HeatArmorFront, "side" = KinArmorSides / HeatArmorSides. Each armour row edited here belongs to that unit only (checked).
Card price = Units.Cost plus the default loadout option's cost (the M60A1's only option costs 10, so its Cost is 70 for an 80-point card).
T-72B3AM obr. 16: the default loadout becomes the Arena version (Arena APS, ability 14) and the card costs 235. The old Arena option (20016) is
kept, now identical and free, so saved decks that hold it stay valid (removing an option row can make the game repair and resave decks)."""
ARMOR = {  # armour row: (unit that must be its only user, fields)
    2000549: (602, {'KinArmorFront': 300, 'HeatArmorFront': 300, 'KinArmorSides': 80, 'HeatArmorSides': 100}),   # T-62M default
    2000552: (615, {'KinArmorFront': 500, 'HeatArmorFront': 400}),                                               # T-72A default
    2010839: (1061, {'KinArmorFront': 300, 'HeatArmorFront': 300}),                                              # ZTZ-80
    2019333: (1272, {'KinArmorFront': 400, 'HeatArmorFront': 450}),                                              # WZ1224
    2000470: (157, {'HeatArmorSides': 700}),                                                                     # T-72B3M obr. 16 (ERA)
    2000455: (14, {'KinArmorFront': 400, 'HeatArmorFront': 500}),                                                # M60A1
    2001818: (983, {'KinArmorFront': 500, 'HeatArmorFront': 700}),                                               # XM30
    2009657: (938, {'KinArmorFront': 60, 'HeatArmorFront': 60}),                                                 # ZTL-11
}
COST = {615: 85, 1296: 75, 1061: 65, 9: 110, 1272: 95, 14: 70, 230: 30, 453: 80, 24: 70, 938: 75, 1080: 110, 703: 235}
NAMES = {602: 'T-62M', 615: 'T-72A', 1296: 'ZTZ-59D', 1061: 'ZTZ-80', 9: 'T-72B', 1272: 'WZ1224', 157: 'T-72B3', 14: 'M60A1', 230: 'PT-76',
         450: 'BMOP Toros', 983: 'XM30', 453: 'M10 Booker M35', 720: 'M10 Booker XM913', 24: 'Stryker MGS', 938: 'ZTL-11', 1080: 'ZTL-191',
         703: 'T-72B3AM obr. 16'}
OPTION_COST = {629: 20, 630: 35, 1917: 10, 625: 25}   # T-72B3M, T-72B3M obr. 16, BMOP Rapira, T-72B K-5 ERA (Osama 30 Nov: 'T-72B1 to 110 points but K-5 kit is only +25')
ARENA = 14


def apply(t, g, ok, rec):
    U, AR, UA, O, SA = t['Units'], t['ArmorsJson'], t['UnitArmorsJson'], t['OptionsJson'], t['SpecializationAvailabilitiesJson']
    for uid, n in NAMES.items(): ok(U[uid]['HUDName'].strip() == n, ('unit', uid, U[uid]['HUDName'], n))
    users = {}
    for r in UA.values():
        if r: users.setdefault(r['ArmorId'], set()).add(r['UnitId'])
    before = {}
    for aid, (uid, f) in ARMOR.items():
        ok(users.get(aid) == {uid}, ('armour row shared', aid, users.get(aid)))
        before[aid] = {k: AR[aid][k] for k in f}; g.put('ArmorsJson', aid, f)
    for uid, c in COST.items(): before[f'cost {uid}'] = U[uid]['Cost']; g.put('Units', uid, {'Cost': c})
    for oid, c in OPTION_COST.items(): before[f'option {oid}'] = O[oid].get('Cost'); g.put('OptionsJson', oid, {'Cost': c})
    ok(O[625]['ModificationId'] == 238 and O[625]['UIName'] == 'Custom_Option_K5_ERA', ('T-72B K-5 option', O[625]))
    ok(O[1904].get('IsDefault') and O[1904]['Cost'] == 10, ('M60A1 option', O[1904]))
    # T-72B3AM obr. 16: Arena default and only real choice
    a, b = O[3323], O[20016]
    ok(a['ModificationId'] == b['ModificationId'] == 806 and b.get('Ability1Id') == ARENA and not a.get('Ability1Id'), ('T-72B3AM options', a, b))
    g.put('OptionsJson', 3323, {'Ability1Id': ARENA, 'UIName': b['UIName'], 'ReplaceUnitName': b['ReplaceUnitName'], 'OptionPicture': b['OptionPicture']})
    g.put('OptionsJson', 20016, {'Cost': 0})
    for uid in (453, 720):   # "Both booker availability to 4 units each": already 4
        ok([r['MaxAvailabilityXp0'] for r in SA.values() if r and r['UnitId'] == uid] == [4], ('Booker availability', uid))
    rec['tank_pass_1130'] = {'before': before, 'armor': {k: v[1] for k, v in ARMOR.items()}, 'cost': COST, 'option_cost': OPTION_COST}
    print('TANK PASS 1130', len(ARMOR), 'armour rows,', len(COST), 'prices,', len(OPTION_COST), 'option prices, T-72B3AM Arena default')
