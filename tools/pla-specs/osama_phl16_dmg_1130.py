"""PHL-16 300 mm BRE3 rocket damage 33 -> 38 (Osama 30 Nov 2026, thread 1567745029781454889: "PHL-16 damage to 38").
The BRE3 round (2017442) was 48 -> 33 in 0.9.4 (china_balance_094.py); the 370 mm BRE6/BRE8 round (2010439) stays 48.
The BRE3 round is fired only by the PHL-16 '10x BRE3 300 mm' weapon (checked)."""
AMMO, WEAPON = 2017442, 2017445


def apply(t, g, ok, rec):
    A, WA = t['AmmunitionsJson'], t['WeaponAmmunitionsJson']
    ok(A[AMMO]['Damage'] == 33.0 and A[2010439]['Damage'] == 48.0, ('PHL-16 rounds', A[AMMO]['Damage'], A[2010439]['Damage']))
    ok({r['WeaponId'] for r in WA.values() if r and r['AmmunitionId'] == AMMO} == {WEAPON}, 'BRE3 round shared')
    g.put('AmmunitionsJson', AMMO, {'Damage': 38.0})
    rec['phl16_dmg_1130'] = {'ammo': AMMO, 'damage': [33.0, 38.0]}
    print('PHL-16 BRE3 300 mm damage 33 -> 38')
