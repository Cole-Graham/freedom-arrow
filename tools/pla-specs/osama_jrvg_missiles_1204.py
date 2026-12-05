"""Osama 4 Dec 2026 15:1x PST (thread 1567745029781454889): "why doesnt the jrvg intercept missiles" ... "well we do want it to engage missiles
(not ballistic missiles)". JRVG-1 (unit 952) 76 mm proximity HE round 2009953: TargetType 63 (ground, helicopters, planes) -> 959 = 63 +
projectiles/rockets 128 + SEAD missiles 256 + cruise missiles 512, without ballistic missiles 1024 (C-RAM / Pantsir guns use 1983 = all four).
The ground-only HE round 2009951 is unchanged. Range against missiles stays the game default (no projectile range override).
Osama 4 Dec 16:5x: "lets make it 1000 speed" ... "this needs to test in editor before going live": the proximity round's MuzzleVelocity
640 -> 1000, the speed of every other gun that can engage SEAD missiles (C-RAM, Pantsir, Tunguska, Gepard, FK-2000, PGZ-09, Shilka), so it can
catch crossing and receding SEAD missiles (650-700). Editor test before live.
Osama 4 Dec 23:3x, option A ("A sounds good, lets try that"): the proximity round becomes air-only, TargetType 959 -> 920 (Helicopter 8 +
Aircraft 16 + Projectile 128 + SEADMissile 256 + CruiseMissile 512; enum TargetType in the 27085931 dump), dispersion 2.25 / 1.9 -> 0.1 / 0.1,
so its tight spread never applies to ground fire. The HE round 2009951 takes over ground: TargetType 36 (Vehicle 4 + Ship 32) -> 39
(+ Ground 1 for attack-ground, + Infantry 2); its own dispersion is unchanged."""
HE = 2009951
ROUND = 2009953


def apply(t, g, ok, rec):
    A, WA, W = t['AmmunitionsJson'], t['WeaponAmmunitionsJson'], t['WeaponsJson']
    a = A[ROUND]
    ok(a['HUDName'] == '76 mm HE (proximity)' and a['TargetType'] == 63, ('JRVG-1 proximity round before', a.get('HUDName'), a.get('TargetType')))
    weapons = sorted({W[x['WeaponId']]['HUDName'] for x in WA.values() if x and x['AmmunitionId'] == ROUND})
    ok(weapons == ['76 mm naval AA gun'], ('round used only by the JRVG-1 gun', weapons))
    ok(a['MuzzleVelocity'] == 640.0, ('JRVG-1 proximity round speed before', a.get('MuzzleVelocity')))
    ok(A[HE]['TargetType'] == 36 and {W[x['WeaponId']]['HUDName'] for x in WA.values() if x and x['AmmunitionId'] == HE} == {'76 mm naval AA gun'}, ('JRVG-1 HE round before', A[HE].get('TargetType')))
    g.put('AmmunitionsJson', ROUND, {'TargetType': 920, 'MuzzleVelocity': 1000.0, 'DispersionHorizontalRadius': 0.1, 'DispersionVerticalRadius': 0.1})
    g.put('AmmunitionsJson', HE, {'TargetType': 39})
    ok(A[ROUND]['TargetType'] & 1024 == 0 and A[ROUND]['TargetType'] & 896 == 896 and A[ROUND]['TargetType'] & 39 == 0, 'JRVG-1 proximity: air and missiles only, no ballistic')
    ok((A[ROUND]['TargetType'] | A[HE]['TargetType']) & 63 == 63, 'JRVG-1 still covers every ground and air type')
    rec['osama_jrvg_missiles_1204'] = {ROUND: 'TargetType 63 -> 959 (+rockets/missiles 128, SEAD 256, cruise 512; no ballistic 1024); MuzzleVelocity 640 -> 1000'}
    rec['osama_jrvg_missiles_1204'][ROUND] = 'TargetType 63 -> 920 (air + rockets/SEAD/cruise, no ground, no ballistic); MuzzleVelocity 640 -> 1000; dispersion 2.25/1.9 -> 0.1/0.1'
    rec['osama_jrvg_missiles_1204'][HE] = 'TargetType 36 -> 39 (+ attack-ground, + infantry)'
    print('JRVG MISSILES', rec['osama_jrvg_missiles_1204'])
