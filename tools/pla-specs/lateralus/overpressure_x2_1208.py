"""Overpressure radius x2 for 0.9.12-dev.2 (Lateralus 8 Dec 2026 17:5x, thread 1568104480459722894: "I want to use a Squared curve shape, double the
overpressure radius, and 25% HEAT + 100% KE armor basis", from his Calculator settings on sheet 1oVtY7pU). Every round the overpressure rework
(overpressure_rework_1208.py, dev.1) sets doubles its OverpressureRadius, capped at the round's blast radius (HealthAOERadius). Not doubled:
B61-12 (304, nuclear, kept vanilla 175 in the rework) and Zubr A-22 (535, hands-off rule). Values are rounded to
the nearest 5 card metres (Lateralus 8 Dec 21:4x "use increments of 5 for the proposed blast values and OP values"). The curve stays squared and the armour basis is in
OverpressureBlend.cs. Every value is checked first."""
import overpressure_rework_1208 as rw
SKIP = {304, 535}


def apply(t, g, ok, rec):
    A = t['AmmunitionsJson']
    todo = dict(rw.OP)
    todo.update({i: v for i, v in rw.ROC.items() if i in A})
    done, capped = {}, {}
    for i, (name, _, dev1) in todo.items():
        if i in SKIP or not dev1: continue
        a = A[i]
        ok(a['HUDName'].strip() == name and a['OverpressureRadius'] == dev1, ('overpressure x2 before', i, name, a.get('OverpressureRadius'), dev1))
        new = min(round(dev1 * 2 * 2 / 5) * 2.5, a['HealthAOERadius'])   # x2, then nearest 5 card metres (2.5 stored; Lateralus 8 Dec 21:4x)
        if new < round(dev1 * 2 * 2 / 5) * 2.5: capped[i] = (name, dev1 * 2, new)
        g.put('AmmunitionsJson', i, {'OverpressureRadius': float(new)})
        done[i] = (dev1, new)
    ok(A[2018337]['OverpressureRadius'] == 15.0 and A[287]['OverpressureRadius'] == 60.0, '155 mm 30 m card, Mk84 120 m card')
    ok(A[304]['OverpressureRadius'] == 175 and A[2009953].get('OverpressureRadius') == 0, 'B61 and JRVG-1 unchanged')
    rec['overpressure_x2_1208'] = {'rounds': len(done), 'capped_at_blast': {str(k): v for k, v in capped.items()}}
    print('OVERPRESSURE X2', len(done), 'rounds; capped', capped)
