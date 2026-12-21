"""Z-10 family PL-7 and PL-5E timed as helicopter weapons (Osama 20 Dec 2026 20:5x PST, thread 1567745029781454889: "PL-7 on Z-10k reload
seems overly long too").
Cause: the same as lateralus_heli_aam_1213.py (Lateralus 13 Dec, PL-10 and PL-9). The PL-7 x1 and PL-5E x1 pylon weapons have the plane
timing, 12-13 s between shots and a 3 s magazine reload. Vanilla helicopter AAMs (AIM-9 x1 Helicopter 85, Stinger x2 Helicopter 354, R-73 x1
Heli 929) have 3-4 s and no magazine reload. These two rows were not in the 13 Dec fix.
Fix: both rows take the helicopter timing of that fix (2-3 s between shots, no magazine reload), the PL-9 heli row's values. Only the Z-10
family carries these two rows (planes have their own PL-5E and PL-7 rows), so the rows change in place."""
ROWS = {2017065: 'PL-7', 2017058: 'PL-5E'}
HELIS = {913, 978, 1239, 1270}                           # Z-10K, Z-10, Air Force Z-10, Z-10U
PLANE = {'TimeBetweenBurstsMin': 12.0, 'TimeBetweenBurstsMax': 13.0, 'MagazineReloadTimeMin': 3.0, 'MagazineReloadTimeMax': 3.0}
HELI_TIME = {'TimeBetweenBurstsMin': 2.0, 'TimeBetweenBurstsMax': 3.0, 'MagazineReloadTimeMin': 0.0, 'MagazineReloadTimeMax': 0.0}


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
    rec['osama_heli_aam_1220'] = out
    return out
