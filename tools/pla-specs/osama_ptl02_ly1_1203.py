"""Osama 3 Dec 2026 (thread 1567745029781454889):
- 21:5x "Ptl-02 should have 225-275mm penetration": PTL-02 100 mm rifled gun AP (ammo 2010793) 225 close / 175 at range -> 275 / 225.
- 21:5x "Let's increase the LY-1 rate of fire to 40 rof. This needs confirmation it's tested in dev before going live": LY-1 laser (weapon
  2019445, one shot per burst) TimeBetweenBursts 3.0 -> 1.5 s = card rate of fire 20 -> 40 a minute. Dev test before release (Osama)."""
AP, LY1 = 2010793, 2019445


def apply(t, g, ok, rec):
    A, W, TW, TU, U = t['AmmunitionsJson'], t['WeaponsJson'], t['TurretWeaponsJson'], t['TurretUnitsJson'], t['Units']
    a = A[AP]
    ok(a['HUDName'] == '100 mm rifled gun AP' and (a['PenetrationAtMinRange'], a['PenetrationAtGroundRange']) == (225.0, 175.0), ('PTL-02 AP before', a.get('HUDName'), a['PenetrationAtMinRange'], a['PenetrationAtGroundRange']))
    g.put('AmmunitionsJson', AP, {'PenetrationAtMinRange': 275.0, 'PenetrationAtGroundRange': 225.0})
    w = W[LY1]
    ok(w['HUDName'] == 'LY-1 laser' and w['ShotsPerBurstMax'] == 1 and w['TimeBetweenBurstsMin'] == w['TimeBetweenBurstsMax'] == 3.0, ('LY-1 weapon before', w))
    g.put('WeaponsJson', LY1, {'TimeBetweenBurstsMin': 1.5, 'TimeBetweenBurstsMax': 1.5})
    turrets = {x['TurretId'] for x in TW.values() if x and x['WeaponId'] == LY1}
    users = sorted({U[x['UnitId']]['HUDName'] for x in TU.values() if x and x['TurretId'] in turrets and x['UnitId'] in U and U[x['UnitId']]})
    ok(users and all('LY-1' in n for n in users), ('LY-1 weapon used only by LY-1 units', users))
    rec['osama_ptl02_ly1_1203'] = {'ptl02_ap': '225/175 -> 275/225', 'ly1_time_between_bursts': '3.0 -> 1.5 (rof 20 -> 40/min)', 'ly1_users': users}
    print('PTL-02 AP + LY-1 ROF 1203', rec['osama_ptl02_ly1_1203'])
