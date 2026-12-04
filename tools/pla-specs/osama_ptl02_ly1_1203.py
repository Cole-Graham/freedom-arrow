"""Osama 3 Dec 2026 (thread 1567745029781454889):
- 21:5x "Ptl-02 should have 225-275mm penetration": PTL-02 100 mm rifled gun AP (ammo 2010793) 225 close / 175 at range -> 275 / 225.
- 21:5x "Let's increase the LY-1 rate of fire to 40 rof. This needs confirmation it's tested in dev before going live": LY-1 laser (weapon
  2019445, one shot per burst) TimeBetweenBursts 3.0 -> 1.5 s = card rate of fire 20 -> 40 a minute. Dev test before release (Osama).
- 4 Dec 00:4x-01:2x ("I want the LY-1 to be able to shoot down 2 missiles in a SEAD salvo", keep the 0.5 s aim time, "We do NOT want
  it stopping all sead missiles", "apply it as 3 seconds to reload. What should stress and damage be to be approximately what we have
  now?"): a 2-pulse salvo, TimeBetweenBursts 0.75 s, MagazineSize 250 -> 2, MagazineReloadTime 5-8 -> 3 s. Calculated: it stops one SEAD
  pair (2 missiles), sometimes 3 of 4. Sustained fire is 2 pulses per 3.75-4.25 s = 28-32 a minute (live: 20). The pulse (round 2019446,
  LY-1 only) Damage 5 -> 6.5 and StressDamage 80 -> 105: Osama 01:3x "I think we should aim for 200 dps" (damage a minute; the
  40-a-minute level, 40 x 5): 28-32 pulses a minute give 183-208 damage and 2960-3360 stress a minute (live 100 and 1600). A pulse still
  kills a missile (1 HP)."""
AP, LY1, LY1_ROUND = 2010793, 2019445, 2019446


def apply(t, g, ok, rec):
    A, W, TW, TU, U = t['AmmunitionsJson'], t['WeaponsJson'], t['TurretWeaponsJson'], t['TurretUnitsJson'], t['Units']
    a = A[AP]
    ok(a['HUDName'] == '100 mm rifled gun AP' and (a['PenetrationAtMinRange'], a['PenetrationAtGroundRange']) == (225.0, 175.0), ('PTL-02 AP before', a.get('HUDName'), a['PenetrationAtMinRange'], a['PenetrationAtGroundRange']))
    g.put('AmmunitionsJson', AP, {'PenetrationAtMinRange': 275.0, 'PenetrationAtGroundRange': 225.0})
    w = W[LY1]
    ok(w['HUDName'] == 'LY-1 laser' and w['ShotsPerBurstMax'] == 1 and w['TimeBetweenBurstsMin'] == w['TimeBetweenBurstsMax'] == 3.0 and w['MagazineSize'] == 250 and (w['MagazineReloadTimeMin'], w['MagazineReloadTimeMax']) == (5.0, 8.0) and w['AimTimeMin'] == w['AimTimeMax'] == 0.5, ('LY-1 weapon before', w))
    g.put('WeaponsJson', LY1, {'TimeBetweenBurstsMin': 0.75, 'TimeBetweenBurstsMax': 0.75, 'MagazineSize': 2, 'MagazineReloadTimeMin': 3.0, 'MagazineReloadTimeMax': 3.0})
    r = A[LY1_ROUND]
    ok(r['HUDName'] == 'LY-1 laser pulse' and (r['Damage'], r['StressDamage']) == (5.0, 80.0), ('LY-1 pulse before', r['Damage'], r['StressDamage']))
    ok(sorted({x['WeaponId'] for x in t['WeaponAmmunitionsJson'].values() if x and x['AmmunitionId'] == LY1_ROUND}) == [LY1], 'LY-1 pulse used by the LY-1 weapon only')
    g.put('AmmunitionsJson', LY1_ROUND, {'Damage': 6.5, 'StressDamage': 105.0})
    turrets = {x['TurretId'] for x in TW.values() if x and x['WeaponId'] == LY1}
    users = sorted({U[x['UnitId']]['HUDName'] for x in TU.values() if x and x['TurretId'] in turrets and x['UnitId'] in U and U[x['UnitId']]})
    ok(users and all('LY-1' in n for n in users), ('LY-1 weapon used only by LY-1 units', users))
    rec['osama_ptl02_ly1_1203'] = {'ptl02_ap': '225/175 -> 275/225', 'ly1_salvo': 'magazine 250 -> 2, 0.75 s between pulses, reload 5-8 -> 3 s (sustained 20 -> 28-32/min)', 'ly1_pulse': 'damage 5 -> 6.5, stress 80 -> 105 (about 200 damage a minute)', 'ly1_users': users}
    print('PTL-02 AP + LY-1 ROF 1203', rec['osama_ptl02_ly1_1203'])
