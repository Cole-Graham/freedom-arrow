"""ROC Thunderbolt-2000 180mm HE damage 16 (Tim Gery 10 Dec 2026 02:0x PST, #roc): "The damage for the Thunder 2000's 180mm HE configuration has
been changed to 16." The '180mm HE' round of the MK30 180mm launcher is the card's own copy (roc.py VEH ammo_by_weapon), so it is set in place.
Runs at the end of batch_0_9_5b.py inside g.scope('roc'), after every pass that could change it, like m110a2_1210.py."""
NAME, GUN, ROUND, DAMAGE = 'ROC Thunderbolt-2000', 'MK30 180mm', '180mm HE', 16.0


def apply(t, g, ok, rec):
    U, W, A, WA = (t[k] for k in ('Units', 'WeaponsJson', 'AmmunitionsJson', 'WeaponAmmunitionsJson'))
    us = [i for i, u in U.items() if u and i >= 5000 and u.get('Name') == NAME]; ok(len(us) == 1, (NAME, us)); u = us[0]
    ids = {r['AmmunitionId'] for r in WA.values() if r and r['UnitId'] == u and W[r['WeaponId']]['HUDName'].strip() == GUN}
    ok(len(ids) == 1, (NAME, GUN, ids)); a = ids.pop()
    users = sorted({r['UnitId'] for r in WA.values() if r and r['AmmunitionId'] == a})
    ok(a >= 2900000 and A[a]['HUDName'].strip() == ROUND and users == [u], (NAME, ROUND, 'own ROC round on this card only', a, users))
    before = A[a]['Damage']
    g.put('AmmunitionsJson', a, {'Damage': DAMAGE})
    ok(A[a]['Damage'] == DAMAGE, (NAME, ROUND, 'damage readback'))
    out = {'unit': u, 'round': a, 'Damage': f'{before} -> {DAMAGE}', 'verified': 'data only; not game tested'}
    rec['roc_tb2000_he_1210'] = out
    return out
