"""J-50 ECM 45% -> 50% (Osama 9 Dec 2026 00:3x PST, thread 1567745029781454889: "J-50 should be 50% ecm").
The J-50 (unit 944) shared ability 2001399 'ECM Plane 20 + Laser Default FA 0.55' with 14 other stealth jets, so its own UnitAbilities row is
relinked to the existing 2019221 'ECM Plane 20 + Laser Default FA 0.5' (the J-36's row; it differs only in ECMAccuracyMultiplier). No new rows."""
J50, OLD, NEW = 944, 2001399, 2019221


def apply(t, g, ok, rec):
    U, A, UA = t['Units'], t['AbilitiesJson'], t['UnitAbilitiesJson']
    ok(U[J50]['HUDName'] == 'J-50', ('J-50 unit', U[J50].get('HUDName')))
    ok(A[OLD]['ECMAccuracyMultiplier'] == 0.55 and A[NEW]['ECMAccuracyMultiplier'] == 0.5, 'ECM rows 0.55 / 0.5')
    ok({k for k in A[OLD] if A[OLD][k] != A[NEW].get(k)} <= {'Id', 'Name', 'ECMAccuracyMultiplier'}, 'rows differ only in ECM')
    rows = [r for r in UA.values() if r and r['UnitId'] == J50 and r['AbilityId'] == OLD]
    ok(len(rows) == 1, ('J-50 ECM ability rows', rows))
    g.put('UnitAbilitiesJson', rows[0]['Id'], {'AbilityId': NEW})
    rec['osama_j50_ecm_1209'] = {'unit': J50, 'ability': f'{OLD} -> {NEW}', 'ecm': '45% -> 50%'}
    print('J-50 ECM', rec['osama_j50_ecm_1209'])
