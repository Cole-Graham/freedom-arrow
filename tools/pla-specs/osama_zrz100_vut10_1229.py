"""ZRZ-100: HJ-16 range 1,800 -> 1,600 m (Osama 29 Dec 2026 22:07 PST: "ZRZ-100 HJ-16 should be 1600 m I don't kno why it's 1800"). VU-T10: 50 -> 55 points (22:0x: "VU-T10 we can
shift to 55 pts").
Why it was 1,800 m: its HJ-16 is the missile of the ZBD-251, round 2014656, which was made as an HJ-10 and only got the name HJ-16 (zrz100_1123.py). The ZBD-251 keeps it, so the ZRZ-100
gets a copy with the range of the other HJ-16 rounds (800 raw). Every other number stays: damage 13, penetration 90, blast, speed."""
ZRZ, VUT10, LAUNCHER, ROUND, RANGE = 1410, 6010, 2014655, 2014656, 800.0


def apply(t, g, ok, rec):
    U, A, WA = t['Units'], t['AmmunitionsJson'], t['WeaponAmmunitionsJson']
    use = lambda: {r['UnitId']: r for r in WA.values() if r and r['WeaponId'] == LAUNCHER}
    ok((U[ZRZ]['Name'], A[ROUND]['HUDName'], A[ROUND]['GroundRange']) == ('PLA ZRZ-100', 'HJ-16', 900.0) and use()[ZRZ]['AmmunitionId'] == ROUND, 'ZRZ-100 HJ-16 before')
    ok({A[i]['GroundRange'] for i in (2018804, 2019312)} == {RANGE}, 'range of the other HJ-16')
    with g.scope('plb'):   # reserved block of the live China rows: no other row number moves
        new = g.add('AmmunitionsJson', A[ROUND], {'Name': 'PLA ZRZ-100 HJ-16', 'GroundRange': RANGE})
    g.put('WeaponAmmunitionsJson', use()[ZRZ]['Id'], {'AmmunitionId': new})
    ok((U[VUT10]['Name'], U[VUT10]['Cost']) == ('PLA VU-T10', 50), 'VU-T10 before'); g.put('Units', VUT10, {'Cost': 55})
    ok(A[use()[ZRZ]['AmmunitionId']]['GroundRange'] == RANGE and A[ROUND]['GroundRange'] == 900.0 and all(r['AmmunitionId'] == ROUND for u, r in use().items() if u != ZRZ) and U[VUT10]['Cost'] == 55, 'ZRZ-100 and VU-T10 after')
    out = {'zrz100_round': new, 'range_m': int(RANGE * 2), 'vut10_cost': 55, 'unchanged': sorted(U[u]['HUDName'] for u in use() if u != ZRZ)}
    rec['osama_zrz100_vut10_1229'] = out
    return out
