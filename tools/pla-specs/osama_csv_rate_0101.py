"""Type 100 CSV: its 40 mm fires half as fast again, HE stays at 3 damage a second, AP goes from 1.94 to 2.2 (Osama 1 Jan 2027 16:14, Virgil V1004: "I want the Type 100 CSV to shoot 50% faster but maintain the same HE dps (or bump it to 3 dps) and the AP dps goes to
2.2 dps, you'll need to calculate the damage and rof"). Time between shots in a burst 0.65 -> 0.425 s, between bursts 1.65 -> 1.08 s: 0.9998 -> 1.4985 shots a second by rof() of lynx_spaag_dps_1124.py, the card's own way. HE 3.0 -> 2.0, APFSDS 1.94 -> 1.47 a shot. Nothing else.
- All eight CSV cards share the weapon 2019882 and the rounds 2019883 and 2019884: changed in place. The ZBD-251 and the Lynx CS/VP17 had the same rows; he did not name them, so they get copies with the old numbers.
- The KF41 Lynx follows the CSV in every number (29 Dec, osama_kf41_1229.py): the same in its own rows.
HQ-7B, in apply_hq7b: road speed 70 -> 100, reverse 15 -> 35 km/h (Osama 1 Jan 2027 16:21: "hq-7B needs 100 speed forward and 35 reverse"). Off the road it stays at 35."""
from lynx_spaag_dps_1124 import rof
GUN, AP, HE, KEEP = 2019882, 2019883, 2019884, ('PLA Catalogue ZBD-251', 'PLA Lynx CS/VP17 Rapid-Fire Gun')
TIMES = {'TimeBetweenShotsInBurst': 0.425, 'TimeBetweenBurstsMin': 1.08, 'TimeBetweenBurstsMax': 1.08}


def apply(t, g, ok, rec):
    U, W, A, WA, TW, TU = (t[k] for k in ('Units', 'WeaponsJson', 'AmmunitionsJson', 'WeaponAmmunitionsJson', 'TurretWeaponsJson', 'TurretUnitsJson')); out = {}
    card = lambda w, a: round(rof(W[w], True) * A[a]['Damage'], 3); units = lambda w: sorted({r['UnitId'] for r in WA.values() if r and r['WeaponId'] == w})
    before = [round(rof(W[GUN], True), 4), card(GUN, HE), card(GUN, AP)]; ok(before == [0.9998, 2.999, 1.94], ('CSV gun before', before))
    other = [i for i in units(GUN) if U[i]['Name'] in KEEP]; csv = [i for i in units(GUN) if i not in other]; ok(len(other) == 2 and len(csv) == 8 and all(U[i]['HUDName'] == 'Type 100 CSV' for i in csv), ('who has the gun', csv, other))
    gun = g.add('WeaponsJson', W[GUN], {'Name': 'PLA 40 mm CT ZBD-251 and CS/VP17'}); new = {AP: g.add('AmmunitionsJson', A[AP], {'Name': A[AP]['Name'] + ' ZBD-251'}), HE: g.add('AmmunitionsJson', A[HE], {'Name': A[HE]['Name'] + ' ZBD-251'})}
    for r in [r for r in WA.values() if r and r['UnitId'] in other and r['WeaponId'] == GUN]: g.put('WeaponAmmunitionsJson', r['Id'], {'WeaponId': gun, 'AmmunitionId': new[r['AmmunitionId']]})
    for r in [r for r in TW.values() if r and r['WeaponId'] == GUN]:
        who = {x['UnitId'] for x in TU.values() if x and x['TurretId'] == r['TurretId']}; ok(not (who & set(other)) or who <= set(other), ('a turret of their own', r['TurretId'], who))
        if who & set(other): g.put('TurretWeaponsJson', r['Id'], {'WeaponId': gun})
    kf = [i for i, u in U.items() if u and u['Name'] == 'DE KF41 Lynx']; rows = [(GUN, AP, HE)]
    if kf:
        k = [r for r in WA.values() if r and r['UnitId'] == kf[0]]; (w,) = {r['WeaponId'] for r in k if W[r['WeaponId']]['HUDName'] == 'Wotan 35 mm'}; k = [r for r in k if r['WeaponId'] == w]; (a,) = [r['AmmunitionId'] for r in k if A[r['AmmunitionId']]['Damage'] == 1.94]; (h,) = [r['AmmunitionId'] for r in k if A[r['AmmunitionId']]['Damage'] == 3.0]; ok(units(w) == kf, 'the KF41 has rows of its own'); rows.append((w, a, h))
    for w, a, h in rows:
        g.put('WeaponsJson', w, dict(TIMES)); g.put('AmmunitionsJson', h, {'Damage': 2.0}); g.put('AmmunitionsJson', a, {'Damage': 1.47})
        ok(abs(rof(W[w], True) / before[0] - 1.5) < .002 and abs(card(w, h) - 3) < .01 and abs(card(w, a) - 2.2) < .01, ('after', rof(W[w], True), card(w, h), card(w, a))); out[W[w]['HUDName'] + ' ' + U[units(w)[0]]['HUDName']] = {'before': before, 'after': [round(rof(W[w], True), 4), card(w, h), card(w, a)], 'units': units(w)}
    ok([round(rof(W[gun], True), 4), card(gun, new[HE]), card(gun, new[AP])] == before, 'ZBD-251 and CS/VP17 as before'); out['kept'] = {'weapon': gun, 'rounds': list(new.values()), 'units': other}
    return out


def apply_hq7b(t, g, ok, rec):
    U, M, UP = t['Units'], t['MobilityJson'], t['UnitPropulsionsJson']; (u,) = [i for i, x in U.items() if x and x['Name'] == 'PLA HQ-7B']; (m,) = [r['MobilityId'] for r in UP.values() if r and r['UnitId'] == u]
    ok({r['UnitId'] for r in UP.values() if r and r['MobilityId'] == m} == {u} and (M[m]['MaxSpeedRoad'], M[m]['MaxSpeedReverse']) == (70.0, 15.0), ('HQ-7B speed before', M[m]['MaxSpeedRoad'], M[m]['MaxSpeedReverse']))
    g.put('MobilityJson', m, {'MaxSpeedRoad': 100.0, 'MaxSpeedReverse': 35.0}); return {'road': 100, 'reverse': 35, 'off the road': M[m]['MaxCrossCountrySpeed']}
