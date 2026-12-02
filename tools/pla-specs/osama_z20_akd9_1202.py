"""Z-20 AKD-10 -> AKD-9 (Osama 2 Dec 2026 00:17 PST, thread 1567745029781454889: "Replace the AKD-10 on the Z-20 variants to all AKD-9 (semi active)").
Only the Z-20KA (914) and Z-20T (1245) carry the AKD-10 (Z-20, Z-20J, Z-20S carry no missiles); each has 8x (inner pylons) and 4x (outer pylons).
- Their 4 ammo rows: round 'PLA air AKD-10' (2017053) -> 'PLA air AKD-9' (2017071, semi-active laser, the Z-10 / Z-19 round). Same counts.
- Their 4 own launcher rows (used by no other unit): renamed AKD-9; firing = vanilla AH-64 laser 'ATGM Hellfire x4' (12): one missile per shot,
  1.5-2 s, one target at a time. (The air 'AKD-9 x4' launcher has the fixed-wing 24-32 s pause, so it is not used for a helicopter.)
- Loadout names '8x AKD-10' / '4x AKD-10' -> AKD-9. Prices unchanged (100 / 60).
Runs after osama_akd10_cm501_1201 (which gives every AKD-10 launcher the Longbow firing)."""
UNITS = {914: 'Z-20KA', 1245: 'Z-20T'}
AKD10, AKD9, HELLFIRE_LASER = 2017053, 2017071, 12
LAUNCHERS = (2017502, 2017521, 2017565, 2017584)
OPTIONS = (24563, 24568, 24572, 24577)
FIRE = ('MultiTargetTracking', 'IsHighAltDirectWeapon', 'IsLowAltDirectWeapon', 'TimeBetweenBurstsMin', 'TimeBetweenBurstsMax',
        'ShotsPerBurstMax', 'ShotsPerBurstMin', 'TimeBetweenShotsInBurst')


def apply(t, g, ok, rec):
    U, W, A, O, WA = t['Units'], t['WeaponsJson'], t['AmmunitionsJson'], t['OptionsJson'], t['WeaponAmmunitionsJson']
    ok([U[u]['HUDName'].strip() for u in UNITS] == list(UNITS.values()), 'Z-20KA 914, Z-20T 1245')
    ok(A[AKD10]['Name'] == 'PLA air AKD-10' and A[AKD9]['Name'] == 'PLA air AKD-9' and A[AKD9]['LaserGuided'] is True, 'AKD-10 / AKD-9 rounds')
    ok(W[HELLFIRE_LASER]['Name'] == 'ATGM Hellfire x4', 'vanilla AH-64 laser Hellfire launcher')
    z20 = [u for u in U.values() if u and 'Z-20' in (u['HUDName'] or '') and u['Id'] != 927]
    rows = [r for r in WA.values() if r and r['AmmunitionId'] == AKD10 and r['UnitId'] in {u['Id'] for u in z20}]
    ok(sorted((r['UnitId'], r['WeaponId'], r['Quantity']) for r in rows) == [(914, 2017502, 4), (914, 2017521, 2), (1245, 2017565, 4), (1245, 2017584, 2)],
       ('Z-20 AKD-10 ammo rows', rows))
    ok(all({r['UnitId'] for r in WA.values() if r and r['WeaponId'] == w} <= set(UNITS) for w in LAUNCHERS), 'launchers used only by the Z-20KA / Z-20T')
    for r in rows: g.put('WeaponAmmunitionsJson', r['Id'], {'AmmunitionId': AKD9})
    for w in LAUNCHERS:
        ok('AKD-10' in W[w]['Name'] and W[w]['HUDName'] == 'AKD-10', ('launcher', w))
        g.put('WeaponsJson', w, {**{k: W[HELLFIRE_LASER][k] for k in FIRE}, 'Name': W[w]['Name'].replace('AKD-10', 'AKD-9'), 'HUDName': 'AKD-9'})
    for o in OPTIONS:
        ok(O[o]['UIName'] in ('8x AKD-10', '4x AKD-10'), ('option', o, O[o]['UIName']))
        g.put('OptionsJson', o, {'UIName': O[o]['UIName'].replace('AKD-10', 'AKD-9')})
    left = [r['Id'] for r in WA.values() if r and r['UnitId'] in UNITS and r['AmmunitionId'] == AKD10]
    ok(not left and all(W[w]['HUDName'] == 'AKD-9' and W[w]['TimeBetweenBurstsMin'] == 1.5 and W[w]['ShotsPerBurstMax'] == 1 for w in LAUNCHERS)
       and [O[o]['UIName'] for o in OPTIONS] == ['8x AKD-9', '4x AKD-9', '8x AKD-9', '4x AKD-9'], ('Z-20 AKD-9 set', left))
    rec['osama_z20_akd9_1202'] = {'units': UNITS, 'ammo_rows': [r['Id'] for r in rows], 'launchers': LAUNCHERS, 'options': OPTIONS, 'fire_from': HELLFIRE_LASER}
    print('Z-20 AKD-9 1202', rec['osama_z20_akd9_1202'])
