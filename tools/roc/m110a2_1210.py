"""ROC M110A2 (Tim Gery 10 Dec 2026 01:5x PST, #roc): "Modify the M110A2: set the value to 170, range to 4000m, reload time to 24-30 seconds,
and aiming time to 20-24 seconds." Runs at the end of batch_0_9_5b.py inside g.scope("roc"), after the artillery passes that change round 481 by ID (range rework x5200/5500, overpressure x2), so the copy starts from the final 481.
- Price: Units.Cost 220 -> 170 (OriginalCost 0, its one option costs 0).
- Gun 'M201 203mm' (own ROC weapon, one turret): MagazineReloadTime 15-18 -> 24-30 s, AimTime 16-20 -> 20-24 s. Magazine 1, so the reload is the
  time between shots.
- Range 4,000 m = GroundRange 2000 raw (card m = raw x 2; was 2275 = 4,550 m). Round 481 is the vanilla 203 mm HE that other units can use, so
  the M110A2 gets its own copy and only its WeaponAmmunitions row moves to it."""
NAME, GUN, ROUND = 'ROC M110A2', 'M201 203mm', 481
COST, RANGE_RAW = 170, 2000.0
GUN_SET = {'MagazineReloadTimeMin': 24.0, 'MagazineReloadTimeMax': 30.0, 'AimTimeMin': 20.0, 'AimTimeMax': 24.0}


def apply(t, g, ok, rec):
    U, W, A, WA, TU, TW = (t[k] for k in ('Units', 'WeaponsJson', 'AmmunitionsJson', 'WeaponAmmunitionsJson', 'TurretUnitsJson', 'TurretWeaponsJson'))
    us = [i for i, u in U.items() if u and i >= 5000 and u.get('Name') == NAME]; ok(len(us) == 1, (NAME, us)); u = us[0]
    before = {'Cost': U[u]['Cost'], 'OriginalCost': U[u].get('OriginalCost')}
    ok(before == {'Cost': 220, 'OriginalCost': 0}, (NAME, 'price before', before))
    g.put('Units', u, {'Cost': COST})
    tids = {r['TurretId'] for r in TU.values() if r and r['UnitId'] == u}
    ws = {r['WeaponId'] for r in TW.values() if r and r['TurretId'] in tids and W[r['WeaponId']]['HUDName'].strip() == GUN}
    ok(len(ws) == 1, (NAME, GUN, ws)); w = ws.pop()
    users = {r['TurretId'] for r in TW.values() if r and r['WeaponId'] == w}
    ok(w >= 2900000 and users <= tids, (NAME, GUN, 'own ROC weapon on this card only', w, users))
    gun_before = {k: W[w][k] for k in GUN_SET}
    g.put('WeaponsJson', w, GUN_SET)
    rows = [r for r in WA.values() if r and r['UnitId'] == u and r['WeaponId'] == w]
    ok(len(rows) == 1 and rows[0]['AmmunitionId'] == ROUND and A[ROUND]['GroundRange'] == 2275.0, (NAME, 'one 203 mm round row', [(r['AmmunitionId'], r['Quantity']) for r in rows], A[ROUND]['GroundRange'], A[ROUND].get('HUDName')))
    shared = sorted({r['UnitId'] for r in WA.values() if r and r['AmmunitionId'] == ROUND and r['UnitId'] != u})
    own = g.add('AmmunitionsJson', A[ROUND], {'Name': (A[ROUND].get('Name') or '203mm HE') + ' (ROC M110A2)', 'GroundRange': RANGE_RAW})
    g.put('WeaponAmmunitionsJson', rows[0]['Id'], {'AmmunitionId': own})
    ok(U[u]['Cost'] == COST and all(W[w][k] == v for k, v in GUN_SET.items()) and A[own]['GroundRange'] == RANGE_RAW and A[ROUND]['GroundRange'] == 2275.0
       and WA[rows[0]['Id']]['AmmunitionId'] == own, (NAME, 'readback'))
    out = {'unit': u, 'cost': f"{before['Cost']} -> {COST}", 'gun': w, 'gun_before': gun_before, 'gun_after': GUN_SET,
           'round': f'{ROUND} -> own copy {own}', 'GroundRange': '2275 raw (4,550 m) -> 2000 raw (4,000 m)', 'round_481_other_users': shared,
           'verified': 'data only; not game tested'}
    rec['roc_m110a2_1210'] = out
    return out
