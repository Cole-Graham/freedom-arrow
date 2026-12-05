"""Osama 4 Dec 2026 15:1x PST (thread 1567745029781454889): "why doesnt the jrvg intercept missiles" ... "well we do want it to engage missiles
(not ballistic missiles)". JRVG-1 (unit 952) 76 mm proximity HE round 2009953: TargetType 63 (ground, helicopters, planes) -> 959 = 63 +
projectiles/rockets 128 + SEAD missiles 256 + cruise missiles 512, without ballistic missiles 1024 (C-RAM / Pantsir guns use 1983 = all four).
The ground-only HE round 2009951 is unchanged. Range against missiles stays the game default (no projectile range override).
Osama 4 Dec 16:5x: "lets make it 1000 speed" ... "this needs to test in editor before going live": the proximity round's MuzzleVelocity
640 -> 1000, the speed of every other gun that can engage SEAD missiles (C-RAM, Pantsir, Tunguska, Gepard, FK-2000, PGZ-09, Shilka), so it can
catch crossing and receding SEAD missiles (650-700). Editor test before live."""
ROUND = 2009953


def apply(t, g, ok, rec):
    A, WA, W = t['AmmunitionsJson'], t['WeaponAmmunitionsJson'], t['WeaponsJson']
    a = A[ROUND]
    ok(a['HUDName'] == '76 mm HE (proximity)' and a['TargetType'] == 63, ('JRVG-1 proximity round before', a.get('HUDName'), a.get('TargetType')))
    weapons = sorted({W[x['WeaponId']]['HUDName'] for x in WA.values() if x and x['AmmunitionId'] == ROUND})
    ok(weapons == ['76 mm naval AA gun'], ('round used only by the JRVG-1 gun', weapons))
    ok(a['MuzzleVelocity'] == 640.0, ('JRVG-1 proximity round speed before', a.get('MuzzleVelocity')))
    g.put('AmmunitionsJson', ROUND, {'TargetType': 959, 'MuzzleVelocity': 1000.0})
    ok(A[ROUND]['TargetType'] & 1024 == 0 and A[ROUND]['TargetType'] & 896 == 896, 'JRVG-1: missiles yes, ballistic no')
    rec['osama_jrvg_missiles_1204'] = {ROUND: 'TargetType 63 -> 959 (+rockets/missiles 128, SEAD 256, cruise 512; no ballistic 1024); MuzzleVelocity 640 -> 1000'}
    print('JRVG MISSILES', rec['osama_jrvg_missiles_1204'])
