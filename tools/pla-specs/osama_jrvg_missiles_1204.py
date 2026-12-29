"""Osama 4 Dec 2026 15:1x PST (thread 1567745029781454889): "why doesnt the jrvg intercept missiles" ... "well we do want it to engage missiles
(not ballistic missiles)". JRVG-1 (unit 952) 76 mm proximity HE round 2009953: TargetType 63 (ground, helicopters, planes) -> 959 = 63 +
projectiles/rockets 128 + SEAD missiles 256 + cruise missiles 512, without ballistic missiles 1024 (C-RAM / Pantsir guns use 1983 = all four).
The ground-only HE round 2009951 is unchanged. Range against missiles stays the game default (no projectile range override).
Osama 4 Dec 16:5x: "lets make it 1000 speed" ... "this needs to test in editor before going live": the proximity round's MuzzleVelocity
640 -> 1000, the speed of every other gun that can engage SEAD missiles (C-RAM, Pantsir, Tunguska, Gepard, FK-2000, PGZ-09, Shilka), so it can
catch crossing and receding SEAD missiles (650-700). Editor test before live.
Osama 5 Dec 00:2x-00:4x: option A (air-only proximity round, 2009951 takes infantry/attack-ground) is withdrawn: 2009951 is really an AP
round (KE, 180/120, 2.9 damage, no blast) despite its 'HE' name; "honestly its not really missing on the ground anyways". So target types stay
as in 0.9.10 (proximity 959, AP 36) and only the proximity round's dispersion goes 2.25 / 1.9 -> 0.1 / 0.1; with its 20 m blast that hardly
changes ground fire.
Osama 5 Dec 05:1x (dev.16 test: "only misses when the missile are really close ... the first couple missiles failed interception"):
"we want it as fast as the others. Pantsir at least. But keep the aim time": gun 2009947 VerticalRotationSpeed 25 -> 70 (Pantsir/Tunguska 2A38M;
C-RAM M61 115). Aim time 1.0 s unchanged."""
GUN = 2009947
HE = 2009951
ROUND = 2009953


def apply(t, g, ok, rec):
    A, WA, W = t['AmmunitionsJson'], t['WeaponAmmunitionsJson'], t['WeaponsJson']
    a = A[ROUND]
    ok(a['HUDName'] == '76 mm HE (proximity)' and a['TargetType'] == 63, ('JRVG-1 proximity round before', a.get('HUDName'), a.get('TargetType')))
    weapons = sorted({W[x['WeaponId']]['HUDName'] for x in WA.values() if x and x['AmmunitionId'] == ROUND})
    ok(weapons == ['76 mm naval AA gun'], ('round used only by the JRVG-1 gun', weapons))
    ok(a['MuzzleVelocity'] == 640.0, ('JRVG-1 proximity round speed before', a.get('MuzzleVelocity')))
    g.put('AmmunitionsJson', ROUND, {'TargetType': 959, 'MuzzleVelocity': 1000.0, 'DispersionHorizontalRadius': 0.1, 'DispersionVerticalRadius': 0.1})
    ok(A[ROUND]['TargetType'] & 1024 == 0 and A[ROUND]['TargetType'] & 896 == 896, 'JRVG-1 proximity: missiles yes, ballistic no')
    ok(A[HE]['TargetType'] == 36, ('JRVG-1 AP round unchanged', A[HE].get('TargetType')))
    ok(W[GUN]['HUDName'] == '76 mm naval AA gun' and W[GUN]['VerticalRotationSpeed'] == 25 and W[GUN]['AimTimeMin'] == W[GUN]['AimTimeMax'] == 1.0, ('JRVG-1 gun before', W[GUN].get('VerticalRotationSpeed')))
    ok({t['Units'][x['UnitId']]['Name'] for x in WA.values() if x and x['WeaponId'] == GUN} == {'PLA JRVG-1', 'IT OTOMATIC'}, 'JRVG-1 gun used only by the JRVG-1 and its Italian copy')
    g.put('WeaponsJson', GUN, {'VerticalRotationSpeed': 70})
    rec['osama_jrvg_missiles_1204'] = {GUN: 'VerticalRotationSpeed 25 -> 70 (aim 1.0 s kept)', ROUND: 'TargetType 63 -> 959 (+ rockets/SEAD/cruise, no ballistic); MuzzleVelocity 640 -> 1000; dispersion 2.25/1.9 -> 0.1/0.1'}
    print('JRVG MISSILES', rec['osama_jrvg_missiles_1204'])
