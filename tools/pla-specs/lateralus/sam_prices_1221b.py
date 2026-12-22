"""SAM prices, HQ-22 and HQ-9C missiles, and 2 interceptions per burst for the radar guns (Lateralus 21 Dec 2026 17:3x PST, thread
1572962048705429598). Prices are base price (Units.Cost) and option price (OptionsJson.Cost), old -> new; every old value is checked first.
- HQ-22 missile (ammo 3000001, both loadouts): burn time 4.5 -> 4 s, acceleration 300 -> 400.
- HQ-9C missile (ammo 2019953, HQ-9B 8x HQ-9C loadout): burn time 3.5 -> 4 s.
- IRIS-T SLM: the US unit (545) and the German test copy (7013) both, so they stay the same.
- "All intercept-capable radar guns with interceptions/burst 1": the SPAAG-list guns whose card shows 1 (BurstDamageRow: missile HP 5,
  2 hits per missile, 3 shots per burst). Shots per burst 3 -> 4 gives 2. Rate of fire and ammo are unchanged.
  M61 20mm 261 (M163 PIVADS, K263 Vulcan, Gepard), AZP-23 309 (ZSU-23-4), PGZ-04A 2009555, PGZ-04 2010639, PGZ-88 2010659.
  Not changed: the JRVG-1 76 mm (one shot per burst, the card shows no line for it).
Not tested in game."""
import math
UNITS = {1048: ('HQ-16', 130, 150), 1047: ('HQ-12', 100, 120), 6000: ('HQ-22', 95, 110), 911: ('HQ-9B', 255, 200),
         1046: ('HQ-11', 130, 150), 545: ('IRIS-T SLM', 85, 100), 7013: ('IRIS-T SLM', 85, 100)}
OPTIONS = {613: (251, 'MainTurret Patriot PAC3 x16', 50, 40), 29003: (6000, 'PLA HQ-22 4x', 55, 40),
           31190: (1233, 'PLA HQ-9A 4x', 65, 45), 31185: (911, 'PLA HQ-9 4x HQ-9B', 0, 40)}
AMMO = {3000001: ('HQ-22 missile', {'BurnTime': (4.5, 4.0), 'Acceleration': (300.0, 400.0)}),
        2019953: ('HQ-9C missile', {'BurnTime': (3.5, 4.0)})}
GUNS = {261: 'M61 20mm', 309: 'AZP-23', 2009555: 'Four 25 mm AA guns', 2010639: 'Four 25 mm AA guns', 2010659: 'Twin 37 mm AA guns'}
BURST, MISSILE_HP = (3, 4), 5.0


def apply(t, g, ok, rec):
    U, O, A, W, WA = t['Units'], t['OptionsJson'], t['AmmunitionsJson'], t['WeaponsJson'], t['WeaponAmmunitionsJson']
    for i, (name, old, new) in UNITS.items():
        ok(U[i]['HUDName'].strip() == name and U[i]['Cost'] == old, (i, name, 'base price before', U[i]['HUDName'], U[i]['Cost']))
        g.put('Units', i, {'Cost': new});ok(U[i]['Cost'] == new, (i, 'base price after'))
    for i, (unit, name, old, new) in OPTIONS.items():
        mod = t['ModificationsJson'][O[i]['ModificationId']]
        ok(mod['UnitId'] == unit and O[i]['Name'] == name and O[i]['Cost'] == old and not O[i].get('ReplaceUnitId'), (i, name, 'option before', O[i]['Cost']))
        g.put('OptionsJson', i, {'Cost': new});ok(O[i]['Cost'] == new, (i, 'option after'))
    for i, (name, fields) in AMMO.items():
        ok(A[i]['HUDName'] == name and all(A[i][f] == v[0] for f, v in fields.items()), (i, name, 'missile before', {f: A[i][f] for f in fields}))
        g.put('AmmunitionsJson', i, {f: v[1] for f, v in fields.items()});ok(all(A[i][f] == v[1] for f, v in fields.items()), (i, 'missile after'))
    for i, name in GUNS.items():
        w = W[i];ok(w['HUDName'].strip() == name and w['ShotsPerBurstMin'] == w['ShotsPerBurstMax'] == BURST[0], (i, name, 'burst before', w['ShotsPerBurstMin'], w['ShotsPerBurstMax']))
        g.put('WeaponsJson', i, {'ShotsPerBurstMin': BURST[1], 'ShotsPerBurstMax': BURST[1]})
        for r in WA.values():
            if r and r.get('WeaponId') == i:
                d = A[r['AmmunitionId']]['Damage'];per = max(1, math.ceil(MISSILE_HP / d - 1e-4))
                ok(BURST[0] // per == 1 and BURST[1] // per == 2, (i, 'interceptions per burst 1 -> 2', r['AmmunitionId'], d))
    rec['sam_prices_1221b'] = {'units': {i: v[2] for i, v in UNITS.items()}, 'options': {i: v[3] for i, v in OPTIONS.items()},
                               'ammo': {i: {f: v[1] for f, v in fs.items()} for i, (n, fs) in AMMO.items()}, 'guns_burst': {i: BURST[1] for i in GUNS}}
    return rec['sam_prices_1221b']
