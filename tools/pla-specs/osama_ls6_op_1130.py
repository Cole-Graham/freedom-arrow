"""LS-6 250 kg guided bomb gets overpressure (Osama 30 Nov 2026, thread 1567745029781454889: "LS-6 is a pgm shouldn't it get overpressure? if not
small"). It had 0; every other guided bomb keeps its vanilla value. 5.0 = the GBU-54 (225 kg) it is sized like (damage 28 vs 26, AOE 50 vs 48)."""
AMMO, OP = 2018209, 5.0


def apply(t, g, ok, rec):
    A, WA, W = t['AmmunitionsJson'], t['WeaponAmmunitionsJson'], t['WeaponsJson']
    a = A[AMMO]
    ok(a['Name'] == 'PLA air LS-6 250kg' and a['OverpressureRadius'] == 0 and A[288]['OverpressureRadius'] == OP, ('LS-6 250 kg row', a['Name'], a['OverpressureRadius']))
    ws = sorted(W[r['WeaponId']]['Name'] for r in WA.values() if r and r['AmmunitionId'] == AMMO)
    ok(ws and all('LS-6' in n for n in ws), ('LS-6 250 kg round shared', ws))
    g.put('AmmunitionsJson', AMMO, {'OverpressureRadius': OP})
    rec['ls6_op_1130'] = {'ammo': AMMO, 'overpressure': [0.0, OP], 'weapons': ws}
    print('LS-6 250 kg overpressure 0 -> 5;', ws)
