"""QQ bug-sheet fixes (Osama 2 Dec 2026 14:0x PST, thread 1573561286803980289: "FA-163 we want to do ... 124 (fix this in dev and next patch),
zbd-86 we keep but make it bmp-1 health and armor").
- ZBD-86 (FA-146): the three Type 86 armour rows (ZBD-86G 2010881, ZBD-86 Recon 2018410 / 2018425) get the BMP-1 base row's values
  (2000101 'Armor BMP1 Base': 10 HP, KE and HEAT 80 front / 40 sides / 30 rear / 30 top). Was 8-10 HP, 30/20/20/20.
- PL-15C (FA-043): 4,000 -> 4,500 m low and high altitude, the PL-15's range (2016398). It was shorter than the missile it improves on.
- J-5 / J-6W rockets (FA-124): the 57 / 90 mm pod weapons fired salvos of 19-20 from magazines of 3-8, so the card showed a salvo larger
  than the rockets carried. Salvo = magazine on all seven pod weapons (J-5, J-6W; the J-10B and J-10S share two 90 mm rows). Rocket
  counts, damage and timing between rockets unchanged.
- ZTZ-98 (FA-163): moved from the Armored Force (spec 18) to the Rocket Conscript Force (spec 19), same 4 cards. Keeps it out of the 99G's
  way and next to the older tanks and the ZBD-86 there."""
ZBD86_ARMOR, BMP1 = (2010881, 2018410, 2018425), 2000101
PL15C, PL15 = 2016390, 2016398
PODS = (2017821, 2017827, 2017830, 2016609, 2016613, 2017022, 2017843)
ZTZ98_ROW, ZTZ98, ARMORED, ROCKET = 3000021, 1309, 18, 19
FIELDS = [s + f for f in ('Front', 'Sides', 'Rear', 'Top') for s in ('KinArmor', 'HeatArmor')] + ['MaxHealthPoints']


def apply(t, g, ok, rec):
    A, Am, W, SA, U = t['ArmorsJson'], t['AmmunitionsJson'], t['WeaponsJson'], t['SpecializationAvailabilitiesJson'], t['Units']
    ok(A[BMP1]['Name'] == 'Armor BMP1 Base', 'BMP-1 base armour row')
    for a in ZBD86_ARMOR:
        ok('Type 86' in A[a]['Name'], (a, A[a]['Name']))
        g.put('ArmorsJson', a, {f: A[BMP1][f] for f in FIELDS})
    ok(Am[PL15C]['Name'] == 'PLA air PL-15C' and Am[PL15]['Name'] == 'PLA air PL-15', 'PL-15 rows')
    g.put('AmmunitionsJson', PL15C, {'LowAltRange': Am[PL15]['LowAltRange'], 'HighAltRange': Am[PL15]['HighAltRange']})
    for w in PODS:
        x = W[w]
        ok('rocket' in x['Name'] and x['ShotsPerBurstMin'] > x['MagazineSize'], (w, x['Name']))
        g.put('WeaponsJson', w, {'ShotsPerBurstMin': x['MagazineSize'], 'ShotsPerBurstMax': x['MagazineSize']})
    r = SA[ZTZ98_ROW]
    ok(r['UnitId'] == ZTZ98 and r['SpecializationId'] == ARMORED and U[ZTZ98]['HUDName'] == 'ZTZ-98', 'ZTZ-98 Armored Force row')
    g.put('SpecializationAvailabilitiesJson', ZTZ98_ROW, {'SpecializationId': ROCKET})
    ok(A[ZBD86_ARMOR[0]]['KinArmorFront'] == 80 and Am[PL15C]['LowAltRange'] == 4500 and W[PODS[0]]['ShotsPerBurstMax'] == 8
       and SA[ZTZ98_ROW]['SpecializationId'] == ROCKET, 'QQ fixes applied')
    rec['osama_qq_fixes_1202'] = {'zbd86_armor': list(ZBD86_ARMOR), 'pl15c': 4500, 'pods': list(PODS), 'ztz98_spec': ROCKET}
    print('QQ FIXES 1202', rec['osama_qq_fixes_1202'])
