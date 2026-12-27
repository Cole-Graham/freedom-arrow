"""VU-T10: one smoke charge, 45 -> 50 points (Osama 27 Dec 2026 02:11: "9 yes we will add this, goes next patch though (increase its cost by 5)";
QQ list FA-153 "add one smoke round to the VU-T10"). The smoke is the default ability row of the Chinese tanks (one charge, 35 raw radius, 15 s)."""
VUT10, SMOKE, LIKE = 6010, 2000197, 'ZTQ-15'


def apply(t, g, ok, rec):
    U, A, UA = t['Units'], t['AbilitiesJson'], t['UnitAbilitiesJson']
    mine = lambda uid: [r for r in UA.values() if r and r['UnitId'] == uid]
    ok((U[VUT10]['Name'], U[VUT10]['Cost']) == ('PLA VU-T10', 45), ('VU-T10 card', U[VUT10]['Name'], U[VUT10]['Cost']))
    ok(not mine(VUT10), 'the VU-T10 has no ability yet')
    a = A[SMOKE]
    ok(a['IsDefault'] and a['IsSmoke'] and a['SmokeAmmunitionQuantity'] == 1 and not any(a.get(k) for k in ('IsAPS', 'IsLaserDesignator', 'IsResupplyAbility', 'IsRadar')),
       ('ability is one smoke charge and nothing else', a['Name']))
    tmpl = next(r for r in UA.values() if r and r['AbilityId'] == SMOKE and U[r['UnitId']]['HUDName'] == LIKE)
    with g.scope('plb'):   # reserved block of the later rows: no other row number moves
        g.add('UnitAbilitiesJson', tmpl, {'UnitId': VUT10, 'AbilityId': SMOKE})
    g.put('Units', VUT10, {'Cost': 50})
    ok([r['AbilityId'] for r in mine(VUT10)] == [SMOKE] and U[VUT10]['Cost'] == 50, 'VU-T10: one smoke charge, 50 points')
    rec['osama_vut10_smoke_1227'] = {'unit': VUT10, 'smoke charges': 1, 'cost': [45, 50]}
    return rec['osama_vut10_smoke_1227']
