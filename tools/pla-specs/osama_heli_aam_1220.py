"""Z-10 family PL-7 and PL-5E timed as helicopter weapons (Osama 20 Dec 2026 20:5x PST, thread 1567745029781454889: "PL-7 on Z-10k reload
seems overly long too").
Cause: the same as lateralus_heli_aam_1213.py (Lateralus 13 Dec, PL-10 and PL-9). The PL-7 x1 and PL-5E x1 pylon weapons have the plane
timing, 12-13 s between shots and a 3 s magazine reload. Vanilla helicopter AAMs (AIM-9 x1 Helicopter 85, Stinger x2 Helicopter 354, R-73 x1
Heli 929) have 3-4 s and no magazine reload. These two rows were not in the 13 Dec fix.
Fix: both rows take the helicopter timing of that fix (2-3 s between shots, no magazine reload), the PL-9 heli row's values. Only the Z-10
family carries these two rows (planes have their own PL-5E and PL-7 rows), so the rows change in place.

PL-7 as the helicopter R-60 (Osama 21:0x PST, same thread: "I noticed their resupply time is 100 but it should probably be less?" / "it should
probably be a R-60 clone but does that missile exist on helos?"). It does: vanilla 'Missile AA R60 Heli' (399) on the Mi-24P Fantom, launcher
'AAM R60 x2 Helicopter' (252). The PL-7 round was a copy of the *plane* R-60 (165). It now takes the helicopter R-60's values, read from row
399: Acceleration 300, BurnTime 2, HighAltRange 750, MinimalRange 100, MuzzleVelocity 20, penetration 80, PreEgnitionRotationSpeed 0,
SupplyCost 100, ResupplyTime 10. Its launcher takes row 252's AimTime 1-2 s, HasPriorityOnChassis (the helicopter turns to the target, as
every vanilla helicopter AAM) and its 3-4 s between shots (Osama 21:1x: "just make it 3-4 seconds between shots"; the PL-5E keeps 2-3 s).
Kept: one missile a pylon, the PLA proximity fuse (balance_150 sets 10.5 after this step) and the names and icons. The PL-7 round has no plane user."""
ROWS = {2017065: 'PL-7', 2017058: 'PL-5E'}
HELIS = {913, 978, 1239, 1270}                           # Z-10K, Z-10, Air Force Z-10, Z-10U
PLANE = {'TimeBetweenBurstsMin': 12.0, 'TimeBetweenBurstsMax': 13.0, 'MagazineReloadTimeMin': 3.0, 'MagazineReloadTimeMax': 3.0}
HELI_TIME = {'TimeBetweenBurstsMin': 2.0, 'TimeBetweenBurstsMax': 3.0, 'MagazineReloadTimeMin': 0.0, 'MagazineReloadTimeMax': 0.0}
PL7_W, PL7_A, R60_PLANE, R60_HELI, R60_HELI_W = 2017065, 2017067, 165, 399, 252
ROUND = ('Acceleration', 'BurnTime', 'HighAltRange', 'MinimalRange', 'MuzzleVelocity', 'PenetrationAtMinRange', 'PenetrationAtGroundRange',
         'PreEgnitionRotationSpeed', 'SupplyCost', 'ResupplyTime')
LAUNCHER = ('AimTimeMin', 'AimTimeMax', 'HasPriorityOnChassis', 'TimeBetweenBurstsMin', 'TimeBetweenBurstsMax')
KEEP = {'Id', 'Name', 'HUDName', 'RadioFuseDistance'}


def apply(t, g, ok, rec):
    W = t['WeaponsJson']
    pl9 = [w for w in W.values() if w and w.get('Name') == 'PLA air PL-9 x1 heli']
    ok(len(pl9) == 1 and {k: pl9[0][k] for k in HELI_TIME} == HELI_TIME, ('PL-9 heli row has the helicopter timing', len(pl9)))
    out = {}
    for w, name in ROWS.items():
        users = {r['UnitId'] for r in t['WeaponAmmunitionsJson'].values() if r and r['WeaponId'] == w}
        ok(W[w]['HUDName'] == name and users and users <= HELIS, (w, name, 'Z-10 family only', sorted(users)))
        ok({k: W[w][k] for k in PLANE} == PLANE and W[w]['MagazineSize'] == 1, (w, name, 'before: plane timing', {k: W[w][k] for k in PLANE}))
        g.put('WeaponsJson', w, dict(HELI_TIME))
        ok({k: W[w][k] for k in HELI_TIME} == HELI_TIME, (w, name, 'helicopter timing'))
        out[name] = {'weapon': w, 'units': sorted(users)}
    # PL-7 round: the helicopter R-60
    A = t['AmmunitionsJson']
    a, plane, heli = A[PL7_A], A[R60_PLANE], A[R60_HELI]
    users = {r['UnitId'] for r in t['WeaponAmmunitionsJson'].values() if r and r['AmmunitionId'] == PL7_A}
    ok(a['HUDName'] == 'PL-7' and heli['Name'] == 'Missile AA R60 Heli' and users and users <= HELIS, ('PL-7 round on the Z-10 family only', sorted(users)))
    ok({k for k in set(a) | set(plane) if a.get(k) != plane.get(k)} <= KEEP, ('before: the PL-7 round is the plane R-60', sorted(k for k in a if a.get(k) != plane.get(k))))
    ok({k for k in set(plane) | set(heli) if plane.get(k) != heli.get(k)} - KEEP == set(ROUND), ('the helicopter R-60 differs from the plane R-60 in these fields only',
       sorted(k for k in plane if plane.get(k) != heli.get(k))))
    g.put('AmmunitionsJson', PL7_A, {k: heli[k] for k in ROUND})
    ok({k for k in set(a) | set(heli) if a.get(k) != heli.get(k)} <= KEEP, ('PL-7 round = helicopter R-60', sorted(k for k in set(a) | set(heli) if a.get(k) != heli.get(k))))
    hw = W[R60_HELI_W]
    ok(hw['Name'] == 'AAM R60 x2 Helicopter' and [hw[k] for k in LAUNCHER] == [1.0, 2.0, True, 3.0, 4.0], 'helicopter R-60 launcher row')
    g.put('WeaponsJson', PL7_W, {k: hw[k] for k in LAUNCHER})
    ok(all(W[PL7_W][k] == hw[k] for k in LAUNCHER) and W[PL7_W]['MagazineReloadTimeMin'] == W[PL7_W]['MagazineReloadTimeMax'] == 0.0 and W[PL7_W]['MagazineSize'] == 1,
       'PL-7 launcher: helicopter R-60 aim, hull turn and 3-4 s; no magazine reload, one missile a pylon')
    out['PL-7']['round'] = {k: heli[k] for k in ROUND}
    out['PL-7']['launcher'] = {k: hw[k] for k in LAUNCHER}
    rec['osama_heli_aam_1220'] = out
    return out
