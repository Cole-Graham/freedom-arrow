"""JRVG-1 76 mm: AP round out, HE penetration 60 -> 100 (Osama 9 Dec 2026 19:3x-20:0x PST, thread 1567745029781454889: "remove the AP round and
give its he ammo more penetration it should be able to kill light skin Vehicles pretty fast", "Ok 100 is a good starting place for now").
Real 76 mm naval guns carry HE / prefragmented / SAP, no kinetic AP. The AP row (2009951, 20 rounds, mislabelled 'HE') is unlinked from the gun;
the proximity HE (2009953, 128 rounds) goes to penetration 100 (HEAT-type check, as every HE). Calculated, not tested in a game."""
GUN, AP, HE = 2009947, 2009951, 2009953


def apply(t, g, ok, rec):
    A, WA = t['AmmunitionsJson'], t['WeaponAmmunitionsJson']
    ok(A[HE]['PenetrationAtMinRange'] == 60 and A[HE]['PenetrationAtGroundRange'] == 60 and A[HE]['ArmorTargeted'] == 2, ('JRVG HE', A[HE]))
    ok(A[AP]['ArmorTargeted'] == 1, ('JRVG AP is kinetic', A[AP].get('ArmorTargeted')))
    ap = [r for r in WA.values() if r and r.get('AmmunitionId') == AP]
    he = [r for r in WA.values() if r and r.get('AmmunitionId') == HE]
    ok(ap and all(r['WeaponId'] == GUN for r in ap) and len(he) == len(ap), ('JRVG ammo rows', ap, he))
    for r in ap: g.remove('WeaponAmmunitionsJson', r['Id'])
    g.put('AmmunitionsJson', HE, {'PenetrationAtMinRange': 100.0, 'PenetrationAtGroundRange': 100.0})
    ok(not [r for r in WA.values() if r and r.get('AmmunitionId') == AP], 'AP unlinked')
    out = {'ap_rows_removed': [r['Id'] for r in ap], 'units': sorted({r.get('UnitId') for r in ap}), 'he_pen': '60 -> 100'}
    rec['osama_jrvg_he_1209'] = out
    return out
