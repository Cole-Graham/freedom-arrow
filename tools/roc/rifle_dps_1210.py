"""T91K1 and T-112 DPS 0.45 -> 0.4 a second, rate of fire unchanged (Tim Gery 10 Dec 2026 09:5x #roc: "Without altering the rate of fire: Change
the DPS of the T91K1 to 0.4/s. Change the DPS of the T112 to 0.4/s."). As rifle_damage_1209.py: DPS = damage x real rate / 60, real rate =
60 x mag / ((mag - 1) x shot gap + reload). Only Damage on each gun's own ROC round (2900032 / 2900033, no other gun) changes.
T65K2 DPS 0.25 -> 0.2 a second, rate of fire unchanged (Tim Gery 11 Dec 2026 03:0x #roc: "Without changing the rate of fire, reduce the
damage of the T65K2 to 0.2/s"); same rule, its own ROC round."""
DPS = {'T91K1': 0.4, 'T-112': 0.4, 'T65K2': 0.2}


def apply(t, g, ok, rec):
    W, A, WA = t['WeaponsJson'], t['AmmunitionsJson'], t['WeaponAmmunitionsJson']
    rate = lambda w: 60 * w['MagazineSize'] / ((w['MagazineSize'] - 1) * w['TimeBetweenBurstsMin'] + w['MagazineReloadTimeMin'])
    out = {}
    for name, dps in DPS.items():
        ws = [w for w in W.values() if w and (w['HUDName'] or '').strip() == name]
        ok(len(ws) == 1, (name, 'one gun row', [w['Id'] for w in ws])); w = ws[0]
        am = {r['AmmunitionId'] for r in WA.values() if r and r['WeaponId'] == w['Id']}
        ok(len(am) == 1, (name, 'one round', am)); a = am.pop()
        ok(a >= 2900000 and {r['WeaponId'] for r in WA.values() if r and r['AmmunitionId'] == a} == {w['Id']}, (name, 'own ROC round', a))
        before = A[a]['Damage']; dmg = round(dps * 60 / rate(w), 3)
        g.put('AmmunitionsJson', a, {'Damage': dmg})
        ok(abs(rate(w) / 60 * A[a]['Damage'] - dps) < 0.001, (name, 'readback DPS', rate(w), A[a]['Damage']))
        out[name] = {'ammo': a, 'damage': (before, dmg), 'dps': (round(rate(w) / 60 * before, 3), round(rate(w) / 60 * dmg, 3)),
                     'card_rate': round(rate(w) * (A[a].get('HUDMultiplier') or 1), 2)}
    rec['roc_rifle_dps_1210'] = out
    return out
