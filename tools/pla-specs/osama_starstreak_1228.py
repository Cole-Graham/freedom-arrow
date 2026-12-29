"""Osama 28 Dec 2026, 21:4x PST: "the infantry starstreak seems a little high range for a manpad..." (no number named; the numbers by Virgil, V241). The Starstreak Detachment on foot gets a round of its own with the
reach of the game's Stinger J, 1000 low and 500 high (2,000 and 1,000 m); speed, damage and seeker stay. The Stormer HVM keeps the old round, 1100 and 675."""
SQUAD, REACH = 'EU UK Starstreak', {'LowAltRange': 1000.0, 'HighAltRange': 500.0}


def apply(t, g, ok, rec):
    A = t['AmmunitionsJson']; rows = [r for r in t['WeaponAmmunitionsJson'].values() if r and t['Units'][r['UnitId']]['Name'] == SQUAD and A[r['AmmunitionId']]['HUDName'] == 'Starstreak HVM']
    ok(len(rows) == 1 and A[rows[0]['AmmunitionId']]['LowAltRange'] == 1100, (SQUAD, 'one Starstreak round')); old = rows[0]['AmmunitionId']
    j = [a for a in A.values() if a and a['LowAltRange'] == REACH['LowAltRange'] and a['HighAltRange'] == REACH['HighAltRange'] and 'Stinger' in a['HUDName']]; ok(j and A[old]['MaxSeekerDistance'] == j[0]['MaxSeekerDistance'], 'the reach and the seeker distance of a Stinger')
    new = g.add('AmmunitionsJson', A[old], {'Name': 'EU Starstreak HVM (on foot)', **REACH}); g.put('WeaponAmmunitionsJson', rows[0]['Id'], {'AmmunitionId': new})
    ok(all(t['Units'][r['UnitId']]['Name'] == 'TEST UK Stormer HVM' for r in t['WeaponAmmunitionsJson'].values() if r and r['AmmunitionId'] == old), 'the old round is the Stormer\'s alone')
    rec['osama_starstreak_1228'] = {'round': new, 'was': old, **REACH}; return rec['osama_starstreak_1228']
