"""T91K1 and T-112 range 600 m (Tim Gery 10 Dec 2026 09:4x #roc: "Change the range of the T91K1 to 600m. Change the range of the T112 to 600m.").
Card range = round GroundRange raw x 2: 250 -> 300 on each gun's own ROC round copy (rifle_damage_1209.py), used by no other gun."""
GUNS = ('T91K1', 'T-112')
RANGE = 300.0


def apply(t, g, ok, rec):
    A, W, WA = t['AmmunitionsJson'], t['WeaponsJson'], t['WeaponAmmunitionsJson']
    out = {}
    for n in GUNS:
        ws = [w['Id'] for w in W.values() if w and (w['HUDName'] or '').strip() == n]
        ok(len(ws) == 1, (n, 'one gun row', ws)); wid = ws[0]
        am = {r['AmmunitionId'] for r in WA.values() if r and r['WeaponId'] == wid}
        ok(len(am) == 1, (n, 'one round', am)); a = am.pop()
        guns = {r['WeaponId'] for r in WA.values() if r and r['AmmunitionId'] == a}
        ok(a >= 2900000 and guns == {wid}, (n, 'own ROC round', a, guns))
        before = A[a]['GroundRange']
        g.put('AmmunitionsJson', a, {'GroundRange': RANGE})
        ok(A[a]['GroundRange'] == RANGE, (n, 'readback range'))
        out[n] = {'ammo': a, 'GroundRange': (before, RANGE), 'card_m': (before * 2, RANGE * 2)}
    rec['roc_rifle_range_1210'] = out
    return out
