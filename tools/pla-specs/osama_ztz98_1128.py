"""ZTZ-98 (Osama 28 Nov 2026 15:3x PST, thread 1567745029781454889: "ztz-98 goes to Heavy CAB and 135 points 650 KE front/850HEAT, 350-400 on its ap").
'PLA ZTZ-98' (1309, a ZTZ-99 copy, pla_light_brigade_ztz98_1127.py):
- Card: PLA PLARF Rocket Conscript Force (19) -> Heavy CAB (18), same card count (4). The hidden test-spec card stays.
- Price 200 -> 135. Front armour (own row 2020264) KE 700 -> 650, HEAT stays 850. Sides, rear, top, HP unchanged.
- APFSDS: its own round, a copy of the ZTZ-99's ZPT-98 125 mm APFSDS (2011385, shared with the ZTZ-99, which keeps 500 / 450):
  penetration 500 / 450 -> 400 / 350 (min / max range, as the ZTZ-99G's 475 / 425). HE, HEAT, GP125 missile, MGs and LSDW unchanged.
add_round() runs in the plb scope (adds the round); apply() runs at the end, after every other price / armour section."""
Z98, ARMOR, AP, HEAVY, PLARF = 1309, 2020264, 2011385, 18, 19


def add_round(t, g, ok, rec):
    U, A, WA = t['Units'], t['AmmunitionsJson'], t['WeaponAmmunitionsJson']
    ok(U[Z98]['Name'] == 'PLA ZTZ-98' and A[AP]['HUDName'] == 'ZPT-98 125 mm APFSDS', 'ZTZ-98 1309, APFSDS 2011385')
    rows = [r for r in WA.values() if r and r['UnitId'] == Z98 and r['AmmunitionId'] == AP]
    ok(len(rows) == 1, ('one ZTZ-98 APFSDS row', [r['Id'] for r in rows]))
    na = g.add('AmmunitionsJson', A[AP], {'Name': 'PLA ZTZ-98 ZPT-98 125 mm APFSDS', 'PenetrationAtMinRange': 400.0, 'PenetrationAtGroundRange': 350.0})
    g.put('WeaponAmmunitionsJson', rows[0]['Id'], {'AmmunitionId': na})
    rec['osama_ztz98_1128_round'] = {'round': na, 'was': AP, 'pen_min_max': [[A[AP]['PenetrationAtMinRange'], A[AP]['PenetrationAtGroundRange']], [400.0, 350.0]]}


def apply(t, g, ok, rec):
    U, AR, UA, SA, S, A, WA = (t[k] for k in ('Units', 'ArmorsJson', 'UnitArmorsJson', 'SpecializationAvailabilitiesJson', 'SpecializationsJson', 'AmmunitionsJson', 'WeaponAmmunitionsJson'))
    u = U[Z98]; a = AR[ARMOR]
    ok(u['Cost'] == 200 and not u.get('OriginalCost'), ('ZTZ-98 200 pts before', u['Cost']))
    ok([r['UnitId'] for r in UA.values() if r and r['ArmorId'] == ARMOR] == [Z98] and (a['KinArmorFront'], a['HeatArmorFront']) == (700, 850), ('own armour row 700 / 850', a['KinArmorFront'], a['HeatArmorFront']))
    cards = sorted((r['Id'], r['SpecializationId'], r.get('MaxAvailabilityXp0')) for r in SA.values() if r and r['UnitId'] == Z98)
    ok(cards == [(2020407, 26, 4), (3000021, PLARF, 4)] and 'Heavy Combined Arms' in (S[HEAVY].get('UIName') or ''), ('cards before', cards, S[HEAVY].get('Name')))
    ok(not any(r and r['UnitId'] == Z98 and r['SpecializationId'] == HEAVY for r in SA.values()), 'no Heavy CAB card yet')
    g.put('Units', Z98, {'Cost': 135})
    g.put('ArmorsJson', ARMOR, {'KinArmorFront': 650})
    g.put('SpecializationAvailabilitiesJson', 3000021, {'SpecializationId': HEAVY})
    na = rec['osama_ztz98_1128_round']['round']
    aps = [A[r['AmmunitionId']] for r in WA.values() if r and r['UnitId'] == Z98 and A[r['AmmunitionId']]['HUDName'] == 'ZPT-98 125 mm APFSDS']
    ok(len(aps) == 1 and (aps[0]['PenetrationAtMinRange'], aps[0]['PenetrationAtGroundRange']) == (400.0, 350.0), 'ZTZ-98 APFSDS 400 / 350')
    ok((A[AP]['PenetrationAtMinRange'], A[AP]['PenetrationAtGroundRange']) == (500.0, 450.0), 'ZTZ-99 APFSDS unchanged 500 / 450')
    after = sorted((r['Id'], r['SpecializationId']) for r in SA.values() if r and r['UnitId'] == Z98)
    ok(after == [(2020407, 26), (3000021, HEAVY)], ('cards after', after))
    rec['osama_ztz98_1128'] = {'cost': [200, 135], 'front_ke_heat': [[700, 850], [AR[ARMOR]['KinArmorFront'], AR[ARMOR]['HeatArmorFront']]],
                               'card': [S[PLARF]['UIName'], S[HEAVY]['UIName']], **rec['osama_ztz98_1128_round']}
    print('ZTZ-98', rec['osama_ztz98_1128'])
