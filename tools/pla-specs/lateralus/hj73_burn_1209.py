"""HJ-73 / HJ-73D motor burn 4 -> 9.5 s (Lateralus 9 Dec 2026 15:4x PST, thread Lateralus3: "HJ-73D doesn't seem to have enough fuel/burn time to
reach its max range" -> "queue it" on the 9.5 s proposal).
Motor (MaxSpeed 100, Acceleration 30, MuzzleVelocity 5) unchanged. Game rule (docs/engine/missile-flight.md): burn, then coast -0.13 x MaxSpeed/s,
dead at 0.3 x MaxSpeed after the burn. Burn 4 s: reach ~601 stored (ZBD-03 / ZLC-2000 range 800 = 75%). Burn 9.5 s: ~1151 (1.44 x 800; vanilla
ATGM median 1.47). Calculated, not measured in a game. Every row named HJ-73 / HJ-73D (7 rows in 0.9.12-dev.4)."""
BURN = 9.5


def apply(t, g, ok, rec):
    A = t['AmmunitionsJson']
    rows = {i: a for i, a in A.items() if a and str(a.get('HUDName', '')).startswith(('HJ-73 ', 'HJ-73D '))}
    ok(len(rows) == 7 and all(a.get('MaxSpeed') == 100 and a.get('BurnTime') == 4 for a in rows.values()),
       ('HJ-73 rows with the 4 s motor', {i: (a.get('HUDName'), a.get('MaxSpeed'), a.get('BurnTime')) for i, a in rows.items()}))
    for i in rows:
        g.put('AmmunitionsJson', i, {'BurnTime': BURN})
    rec['hj73_burn_1209'] = {i: [a.get('HUDName'), a.get('GroundRange'), 4, BURN] for i, a in sorted(rows.items())}
    return rec['hj73_burn_1209']
