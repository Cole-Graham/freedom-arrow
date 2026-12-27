"""M72A7 LAW (round 2001500, 66mm HEDP): StressDamage 132 -> 33 against every target (Lateralus 26 Dec 2026 19:06 PST, thread 1568104480459722894:
"Change it to 33 against infantry and vehicles"). 132 is the value of the anti-tank M72 HEAT (592), which cannot target infantry; 33 is the
M72A10's (130). The stress radius (13, the same on both) stays. Carried by Reserve Marines and Scouts only."""
M72A7, HE, OLD, NEW = 2001500, 130, 132.0, 33.0


def apply(t, g, ok, rec):
    A = t['AmmunitionsJson']
    ok(A[M72A7]['HUDName'] == '66mm HEDP' and A[M72A7]['StressDamage'] == OLD, ('M72A7 round at 132', A[M72A7]['HUDName'], A[M72A7]['StressDamage']))
    ok(A[HE]['StressDamage'] == NEW and A[HE]['StressAOERadius'] == A[M72A7]['StressAOERadius'], 'M72A10 stress 33, same radius')
    g.put('AmmunitionsJson', M72A7, {'StressDamage': NEW})
    ok(A[M72A7]['StressDamage'] == NEW, 'M72A7 stress 33')
    rec['m72a7_stress_1226'] = {'round': M72A7, 'stress': [OLD, NEW]}
    return rec['m72a7_stress_1226']
