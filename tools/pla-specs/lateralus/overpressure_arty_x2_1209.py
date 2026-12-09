"""Artillery overpressure ring x2 again, plus the 10% HEAT basis in OverpressureBlend.cs, for 0.9.12-dev.3 (Lateralus 9 Dec 2026 00:2x, thread
1568104480459722894: "Lets go with option B", i.e. "10% basis plus the artillery ring doubled again to 60 m"; he finds bombs good in dev.2 but
artillery too weak against high-HEAT, low-KE vehicles such as the Stryker SRAT). The 89 rework rounds of the proposal sheet's artillery group
(howitzers, mortars, MLRS) double their dev.2 OverpressureRadius (155 mm 30 -> 60 card m), nearest 5 card metres, capped at the blast radius
(HealthAOERadius). Zubr A-22 (535) is skipped (hands-off rule). Bombs, cruise missiles and the other HE rounds keep their dev.2 rings.
Calculated with the sheet model (155 mm vs Stryker SRAT side: 25 m 0.6 -> 2.3 HP); not tested in game."""
import overpressure_rework_1208 as rw
ART = [4, 6, 15, 37, 64, 66, 67, 71, 133, 134, 174, 183, 190, 191, 214, 228, 229, 236, 261, 281, 347, 348, 404, 405, 409, 410, 412, 415, 416, 417, 418, 421, 422, 423, 424, 426, 430, 443, 446, 467, 481, 489, 503, 535, 558, 565, 605, 607, 610, 611, 613, 623, 624, 625, 718, 910, 928, 930, 932, 934, 2009397, 2009463, 2009545, 2009577, 2010163, 2010413, 2010439, 2010465, 2010479, 2010491, 2010505, 2010519, 2010533, 2010547, 2017442, 2017460, 2018337, 2018338, 2018339, 2018750, 2018751, 2018752, 2018965, 2020596, 2020598, 2021360, 2021523, 2021525, 2021527]
SKIP = {535}


def apply(t, g, ok, rec):
    A = t['AmmunitionsJson']
    done, capped = {}, {}
    for i in ART:
        if i in SKIP: continue
        name, _, dev1 = rw.OP[i]
        a = A[i]
        dev2 = min(round(dev1 * 2 * 2 / 5) * 2.5, a['HealthAOERadius'])
        ok(a['HUDName'].strip() == name and a['OverpressureRadius'] == dev2, ('artillery x2 before', i, name, a.get('OverpressureRadius'), dev2))
        want = round(dev2 * 2 * 2 / 5) * 2.5
        new = min(want, a['HealthAOERadius'])
        if new < want: capped[i] = (name, want, new)
        g.put('AmmunitionsJson', i, {'OverpressureRadius': float(new)})
        done[i] = (dev2, new)
    ok(A[261]['OverpressureRadius'] == 30.0, '155 mm HE 60 m card')
    rec['overpressure_arty_x2_1209'] = {'rounds': len(done), 'capped_at_blast': {str(k): v for k, v in capped.items()}}
    print('OVERPRESSURE ARTY X2', len(done), 'rounds; capped', capped)
