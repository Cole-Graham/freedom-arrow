"""ROC rifle damage (Tim Gery 9 Dec 2026 13:xx PST, #roc): "Increase damage without altering the rate of fire
T91K1 0.45/s, T112 0.45/s, REPR-20 1/s, T112 DMR 1/s, T75SFAW 1.35/s".

DPS = damage x real rate / 60. The real rate is the card rate / the round's HUDMultiplier (docs/engine/infantry-ammo.md), and the card rates
are Tim's 9 Dec 12:0x values set in roc.py: T91K1 and T-112 45 (15/min, x3), REPR-20 and T112 DMR 17 (x1), T75 SFAW 87 (29/min, x3).
Each gun gets its own copy of the round it fires; the shared vanilla rows stay. Everything but Damage is the copied round's.
Runs inside g.scope('roc') after every other ROC row, so no earlier ROC ID moves."""

DPS = {'T91K1': 0.45, 'T-112': 0.45, 'REPR-20': 1.0, 'T112 DMR': 1.0, 'T75 SFAW': 1.35}


def apply(t, g, ok, rec):
    W, A, WA = t['WeaponsJson'], t['AmmunitionsJson'], t['WeaponAmmunitionsJson']
    rate = lambda w: 60 * w['MagazineSize'] / ((w['MagazineSize'] - 1) * w['TimeBetweenBurstsMin'] + w['MagazineReloadTimeMin'])
    out = {}
    for name, dps in DPS.items():
        ws = [w for w in W.values() if w and w['Id'] >= 2900000 and w.get('HUDName', '').strip() == name]
        ok(len(ws) == 1, ('ROC rifle damage: one ROC weapon', name, [w['Id'] for w in ws]))
        w = ws[0]
        rs = [r for r in WA.values() if r and r['WeaponId'] == w['Id']]
        src = {r['AmmunitionId'] for r in rs}
        ok(len(src) == 1 and all(i < 2900000 for i in src), ('ROC rifle damage: one shared round', name, src))
        a = A[src.pop()]
        dmg = round(dps * 60 / rate(w), 3)
        new = g.add('AmmunitionsJson', a, {'Name': f'ROC {name} {a["HUDName"].strip()}', 'Damage': dmg})
        for r in rs: g.put('WeaponAmmunitionsJson', r['Id'], {'AmmunitionId': new})
        hx = A[new].get('HUDMultiplier') or 1
        ok(abs(rate(w) / 60 * dmg - dps) < 0.001, ('ROC rifle damage: DPS', name, rate(w), dmg))
        out[name] = {'weapon': w['Id'], 'round': f"{a['Id']} -> {new}", 'damage': f"{a['Damage']} -> {dmg}", 'card_rate': round(rate(w) * hx, 2),
                     'dps': f"{round(rate(w) / 60 * a['Damage'], 3)} -> {round(rate(w) / 60 * dmg, 3)}", 'rows': len(rs)}
    rec['roc_rifle_damage_1209'] = out
    print('ROC RIFLE DAMAGE 1209', out)
    return out
