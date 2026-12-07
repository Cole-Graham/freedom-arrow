"""ZTZ-96B1 upgrade for the ZTZ-96B (Shawn1989 6 Dec 2026 16:1x PST, thread 1572407822849810463 "China cosmetic work": "Add ZTZ-96B1 into the game,
as an upgrade option for ZTZ-96B, only add the same APS as ZTZ-99B"; Osama 16:2x: "Ztz-96b1 upgrade costs 60 points for APS").
ZTZ-96B (905) had no option slots. New protection slot (copy of the ZTZ-99A's 2019383): 'None' (default) and 'GL-6 APS' +60, which adds the
ZTZ-99B's APS ability 82 (2 charges, 10 s) and renames the card ZTZ-96B1. Both options keep the 96B's main turret 2009100 and smoke 2000197; the
unit gets the ability rows the options need (Empty 4, APS 82), copied from the ZTZ-99A. FAModels swaps in the ZTZ-96B1 model on the APS option."""
U96, U99, SLOT99, NONE99, APS99, MAIN96 = 905, 904, 2019383, 31098, 31172, 2009100


def apply(t, g, ok, rec):
    U, M, O, UA, TU = (t[k] for k in ('Units', 'ModificationsJson', 'OptionsJson', 'UnitAbilitiesJson', 'TurretUnitsJson'))
    ok(U[U96]['Name'] == 'PLA ZTZ-96B' and not [m for m in M.values() if m and m['UnitId'] == U96], ('ZTZ-96B 905 without option slots', U[U96]['Name']))
    ok(O[APS99]['Ability2Id'] == 82 and O[NONE99]['Ability2Id'] == 4 and O[NONE99]['Ability1Id'] == 2000197, '99A None / GL-6 APS options')
    ok(any(r['TurretId'] == MAIN96 and r['Order'] == 0 for r in TU.values() if r and r['UnitId'] == U96), '96B main turret')
    have = {r['AbilityId'] for r in UA.values() if r and r['UnitId'] == U96}
    ok(have == {2000197}, ('96B abilities', have))
    with g.scope('plb'):
        for ab in (4, 82):
            src = next(r for r in UA.values() if r and r['UnitId'] == U99 and r['AbilityId'] == ab)
            g.add('UnitAbilitiesJson', src, {'UnitId': U96})
        slot = g.add('ModificationsJson', M[SLOT99], {'UnitId': U96, 'Name': 'PLA ZTZ-96B protection'})
        none = g.add('OptionsJson', O[NONE99], {'ModificationId': slot, 'Name': 'PLA ZTZ-96B No APS', 'Turret0Id': MAIN96})
        aps = g.add('OptionsJson', O[APS99], {'ModificationId': slot, 'Name': 'PLA ZTZ-96B GL-6 APS (ZTZ-96B1)', 'Order': 1, 'Cost': 60,
                                              'ReplaceUnitName': 'ZTZ-96B1', 'Turret0Id': MAIN96})
    ok(O[aps]['Ability2Id'] == 82 and O[aps]['Cost'] == 60 and O[none]['Cost'] == 0, 'ZTZ-96B1 option')
    rec['shawn_ztz96b1_1206'] = {'slot': slot, 'none': none, 'aps': aps, 'cost': 60}
    print('ZTZ-96B1', rec['shawn_ztz96b1_1206'])
