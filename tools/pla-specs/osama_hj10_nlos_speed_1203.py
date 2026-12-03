"""HJ-10 NLOS flies at Javelin speed (Osama 3 Dec 2026 00:3x PST, thread 1567745029781454889: "The HJ-10 NLOS (all variants) should fly at
Javelin speed"). The NLOS round 2009623 (HJ-10, ZBL-191 HJ-10, ZSD-05 HJ-10 launchers) keeps its cruise guidance from nlos_cruise_1124
(Iskander-K copy, MaxSpeed 300) and its 20 s motor; only its top speed becomes the Javelin's (round 2000149, MaxSpeed 150 = 300 m/s on the card).
The 20 s burn keeps it at 150 to well past its GroundRange, so its reach is unchanged. The FNF round 2019706 already flies the Javelin motor;
the direct-fire HJ-10 rounds 2014656 (ZBD-251, ZRZ-100) and 2010725 (AFT-10) are not NLOS and are unchanged."""
NLOS, JAVELIN = 2009623, 2000149


def apply(t, g, ok, rec):
    A = t['AmmunitionsJson']
    ok(A[NLOS]['Name'] == 'PLA HJ-10 HJ-10 guided missile' and A[NLOS]['TrajectoryType'] == 200 and A[NLOS]['MaxSpeed'] == 300.0, ('HJ-10 NLOS round', A[NLOS]['MaxSpeed']))
    ok(A[JAVELIN]['Name'] == 'Missile AT Javelin' and A[JAVELIN]['MaxSpeed'] == 150.0, 'Javelin round 2000149')
    # reach at the new speed: accelerate to 150, hold until the burn ends, then coast (-0.13 Vmax/s, dies at 0.3 Vmax)
    a = A[NLOS]; v0, acc, burn, vmax = a['MuzzleVelocity'], a['Acceleration'], a['BurnTime'], A[JAVELIN]['MaxSpeed']
    t_up = (vmax - v0) / acc
    reach = (v0 + vmax) / 2 * t_up + vmax * (burn - t_up) + (vmax + 0.3 * vmax) / 2 * (0.7 / 0.13)
    ok(reach > 2 * a['GroundRange'], ('HJ-10 NLOS reach at 150 must cover its range', reach, a['GroundRange']))
    g.put('AmmunitionsJson', NLOS, {'MaxSpeed': A[JAVELIN]['MaxSpeed']})
    rec['osama_hj10_nlos_speed_1203'] = {'round': NLOS, 'MaxSpeed': '300 -> 150', 'reach': round(reach), 'GroundRange': a['GroundRange']}
    print('HJ-10 NLOS SPEED 1203', rec['osama_hj10_nlos_speed_1203'])
