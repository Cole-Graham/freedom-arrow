"""DF-17/ZF and LRHW Dark Eagle: burn time 8 s -> 6 s (Lateralus 20 Dec 2026 21:5x PST, thread Lateralus2: "lower the Dark Eagle and DF-17 burn
time from 8s -> 6s").
The two ground-launched hypersonic rounds (ballistic type 300, MaxSpeed 1200, Acceleration 300). Nothing else changes: speed, acceleration,
range, damage and the 15 regular ballistic rounds (800 / 100 / 8 s) stay.
Calculated, not measured: 1200 / 300 = 4 s to top speed, so the motor still burns 2 s past it. The dev.24 shot log read the Dark Eagle's path
speed at 644-673, about 1000 one second later and 1175-1184 two seconds later, which fits 300 per second."""
ROUNDS = {2010351: 'DF-17', 2020150: 'CHGB'}   # ammo id -> start of HUDName
BEFORE, AFTER = 8.0, 6.0


def apply(t, g, ok, rec):
    A = t['AmmunitionsJson']
    for aid, name in ROUNDS.items():
        r = A[aid]
        ok(str(r['HUDName']).startswith(name) and r['TrajectoryType'] == 300 and r['MaxSpeed'] == 1200 and r['Acceleration'] == 300,
           (aid, 'the ground-launched hypersonic round', r['HUDName'], r['TrajectoryType'], r['MaxSpeed'], r['Acceleration']))
        ok(r['BurnTime'] == BEFORE, (aid, 'burn time before', r['BurnTime']))
        g.put('AmmunitionsJson', aid, {'BurnTime': AFTER})
        ok(A[aid]['BurnTime'] == AFTER, (aid, 'burn time after', A[aid]['BurnTime']))
    others = sorted(a['Id'] for a in A.values() if a and a.get('TrajectoryType') == 300 and a['Id'] not in ROUNDS and a.get('BurnTime') != BEFORE)
    ok(not others, ('regular ballistic rounds keep 8 s', others))
    rec['hypersonic_burn_1220'] = {'rounds': sorted(ROUNDS), 'burn_time': AFTER}
    return rec['hypersonic_burn_1220']
