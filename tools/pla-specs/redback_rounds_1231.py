"""Korea's AS21 Redback gets rounds. It came on 5 December as a model without weapons (new_models_test_1204.NO_AMMO) and became a card of the Marines on 30 December, still with 0 rounds for all three weapons. Virgil V829, 31 Dec 2026: the K21's
rows for the same three weapons (25 mm 105 + 345, machine gun 400, TOW-2 7). Price 65 instead of 60, as the K21 and the Puma with the same weapons (Virgil V832)."""
UNIT, LIKE = 'TEST KR AS21 Redback', 'K21 KNIFV'


def apply(t, g, ok, rec):
    U, WA = t['Units'], t['WeaponAmmunitionsJson']; by = {u['Name']: i for i, u in U.items() if u}; rows = lambda n: {(r['WeaponId'], r['AmmunitionId']): r for r in WA.values() if r and r['UnitId'] == by[n]}; a, b = rows(UNIT), rows(LIKE)
    ok(set(a) == set(b) and not any(r['Quantity'] for r in a.values()) and all(r['Quantity'] for r in b.values()), ('Redback: the weapons of the K21, no rounds', sorted(a), sorted(b)))
    for k, r in a.items(): g.put('WeaponAmmunitionsJson', r['Id'], {'Quantity': b[k]['Quantity']})
    ok(U[by[UNIT]]['Cost'] == 60 and U[by[LIKE]]['Cost'] == 65, 'Redback 60, K21 65'); g.put('Units', by[UNIT], {'Cost': 65})
    rec['redback_rounds_1231'] = {'unit': by[UNIT], 'cost': 65, 'rounds': {str(k): r['Quantity'] for k, r in rows(UNIT).items()}}; return rec['redback_rounds_1231']
