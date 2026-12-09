"""122 mm and 107 mm rocket overpressure by explosive mass for 0.9.12-dev.3 (Lateralus 9 Dec 2026 00:3x, thread 1568104480459722894: "why do the
107mm Lynx rockets, 122m Grad/PHZ-11/PHL-11/PHL-81 rockets have such low OP? Come up with reasonable values for them" -> proposal -> "queue it").
The rework's "155 mm class or smaller: vanilla x 1.5" rule kept vanilla's small rocket ring (2 raw), so after the two artillery doublings they
had 20 card m against a 90 card m blast. Same cube-root rule as the large rounds (4.0 x kg^(1/3) raw, 155 mm = 6.6 kg anchor), then the
artillery x4, nearest 5 card m, capped at the blast radius:
- 122 mm rockets (Grad 9M22U type, ~6.4 kg, estimate): 30 raw = 60 card m (like 155 mm).
- 107 mm rockets (Type 63 type, ~1.3 kg, estimate): 17.5 raw = 35 card m.
Calculated, not tested in game. Runs after overpressure_arty_x2_1209.py."""
NEW = {66: ('122mm HE', 30.0), 2009397: (None, 30.0), 2010163: (None, 30.0), 2021360: (None, 17.5), 2021527: (None, 17.5)}


def apply(t, g, ok, rec):
    A = t['AmmunitionsJson']
    done = {}
    for i, (name, v) in NEW.items():
        a = A[i]
        ok(a['OverpressureRadius'] == 10.0 and (name is None or a['HUDName'].strip() == name), ('rocket OP before', i, a.get('HUDName'), a.get('OverpressureRadius')))
        new = min(v, a['HealthAOERadius'])
        g.put('AmmunitionsJson', i, {'OverpressureRadius': new})
        done[i] = (a.get('HUDName'), 10.0, new)
    rec['overpressure_rockets_1209'] = {str(k): v for k, v in done.items()}
    print('OVERPRESSURE ROCKETS', done)
