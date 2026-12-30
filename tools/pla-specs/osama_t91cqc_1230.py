"""T91 CQC: 0.75 damage a second (Osama 30 Dec 2026 03:33: "T91 CQC should be 0.75/s"; Virgil V454: the damage moves, the rate stays, as for the T91K1 and the T75 SFAW in tools/roc/rifle_damage_1209.py).
The gun fired the base game's round 143 (2.55 damage), shared with the Mk18 CQBR: 30 shots in 29 x 4.0 + 4.0 s = 0.25 a second, 0.6375 damage a second. It gets its own copy of that round with 3.0 damage; every carrier
keeps its rounds. The weapon row, the card's rate of fire, round 143 and the Mk18 stay."""
GUN, ROUND, OLD, DPS = 'ROC T91 CQC', 143, 2.55, .75


def apply(t, g, ok, rec, dev):
    if not dev: return {}   # a release build has no Taiwanese units
    W, A, U = t['WeaponsJson'], t['AmmunitionsJson'], t['Units']; (w,) = [x for x in W.values() if x and x['Name'] == GUN]; rows = [r for r in t['WeaponAmmunitionsJson'].values() if r and r['WeaponId'] == w['Id'] and r['UnitId'] in U and U[r['UnitId']]]
    rate = w['MagazineSize'] / ((w['MagazineSize'] - 1) * w['TimeBetweenBurstsMin'] + w['MagazineReloadTimeMin']); before = dict(w)
    ok(rows and {r['AmmunitionId'] for r in rows} == {ROUND} and A[ROUND]['Damage'] == OLD and abs(rate - .25) < 1e-6, (GUN, 'one shared round, 0.25 shots a second', rate, sorted({r['AmmunitionId'] for r in rows})))
    had = {r['UnitId']: r['Quantity'] for r in rows}; new = g.add('AmmunitionsJson', A[ROUND], {'Name': f'{GUN} 5.56x45mm', 'Damage': round(DPS / rate, 3)})
    for r in rows: g.put('WeaponAmmunitionsJson', r['Id'], {'AmmunitionId': new})
    ok(abs(rate * A[new]['Damage'] - DPS) < 1e-6 and A[ROUND]['Damage'] == OLD and w == before and {k for k in A[ROUND] if A[ROUND][k] != A[new][k]} == {'Id', 'Name', 'Damage'} and {r['UnitId']: r['Quantity'] for r in rows} == had, (GUN, '0.75 a second; the round but for its damage, the gun and the shared round as before'))
    rec['osama_t91cqc_1230'] = {'weapon': w['Id'], 'round': new, 'damage': [OLD, A[new]['Damage']], 'shots a second': rate, 'damage a second': round(rate * A[new]['Damage'], 4), 'was': round(rate * OLD, 4), 'carriers': {U[u]['HUDName']: q for u, q in had.items()}}
    return rec['osama_t91cqc_1230']
