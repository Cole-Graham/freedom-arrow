"""ROC rifle damage (Tim Gery 9 Dec 2026 13:xx PST, #roc): "Increase damage without altering the rate of fire
T91K1 0.45/s, T112 0.45/s, REPR-20 1/s, T112 DMR 1/s, T75SFAW 1.35/s".

DPS = damage x real rate / 60. The real rate is the card rate / the round's HUDMultiplier (docs/engine/infantry-ammo.md), and the card rates
are Tim's 9 Dec 12:0x values set in roc.py: T91K1 and T-112 45 (15/min, x3), REPR-20 and T112 DMR 17 (x1), T75 SFAW 87 (29/min, x3).
Each gun gets its own copy of the round it fires; the shared vanilla rows stay. Everything but Damage is the copied round's.
Tim Gery 9 Dec 15:0x (#roc): "Adjusted T65K2 DPS to 0.25/s. Adjusted T75 DPS to 0.6/s (created a specific version for the Reserve unit)":
T65K2 by damage at its card rate, as above (every ROC T65K2 squad). The Reserve squads (Reserver and its off-deck Kestrel swap unit) get their
own copy of the ROC T75 weapon, shown as 'T75 (Reserve)' (one name, one set of stats), with its own round at 0.6 a second; every other ROC T75 squad keeps the shared T75.
Runs inside g.scope('roc') after every other ROC row, so no earlier ROC ID moves."""

DPS = {'T91K1': 0.45, 'T-112': 0.45, 'REPR-20': 1.0, 'T112 DMR': 1.0, 'T75 SFAW': 1.35, 'T65K2': 0.25}
RESERVE, RESERVE_T75 = ('ROC Reserver', 'ROC Reserver Kestrel'), 0.6


def apply(t, g, ok, rec):
    W, A, WA = t['WeaponsJson'], t['AmmunitionsJson'], t['WeaponAmmunitionsJson']
    rate = lambda w: 60 * w['MagazineSize'] / ((w['MagazineSize'] - 1) * w['TimeBetweenBurstsMin'] + w['MagazineReloadTimeMin'])
    out = {}
    for name, dps in DPS.items():
        ws = [w for w in W.values() if w and w.get('HUDName', '').strip() == name and any(r and r['WeaponId'] == w['Id'] and r['UnitId'] >= 5000 for r in WA.values())]
        ok(len(ws) == 1, ('ROC rifle damage: one weapon on ROC squads', name, [w['Id'] for w in ws]))
        w = ws[0]
        rs = [r for r in WA.values() if r and r['WeaponId'] == w['Id'] and r['UnitId'] >= 5000]   # ROC squads only, if the weapon row is shared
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
    out['T75 (Reserve)'] = reserve_t75(t, g, ok)
    rec['roc_rifle_damage_1209'] = out
    print('ROC RIFLE DAMAGE 1209', out)
    return out


def reserve_t75(t, g, ok):
    W, A, WA, U, SM, SW = (t[k] for k in ('WeaponsJson', 'AmmunitionsJson', 'WeaponAmmunitionsJson', 'Units', 'SquadMembersJson', 'SquadWeaponsJson'))
    rate = lambda w: 60 * w['MagazineSize'] / ((w['MagazineSize'] - 1) * w['TimeBetweenBurstsMin'] + w['MagazineReloadTimeMin'])
    units = [i for i, u in U.items() if u and u.get('Name') in RESERVE]
    ok(len(units) == len(RESERVE), ('Reserve squads', units))
    old = {r['WeaponId'] for r in WA.values() if r and r['UnitId'] in units and W[r['WeaponId']]['HUDName'].strip() == 'T75'}
    ok(len(old) == 1, ('Reserve squads share one T75', old))
    (ow,) = old
    nw = g.add('WeaponsJson', W[ow], {'Name': W[ow]['Name'] + ' (Reserve)', 'HUDName': 'T75 (Reserve)'})   # own name: Lateralus 'one name, one set of stats'
    rs = [r for r in WA.values() if r and r['UnitId'] in units and r['WeaponId'] == ow]
    src = {r['AmmunitionId'] for r in rs}
    ok(len(src) == 1, ('Reserve T75 one round', src))
    a = A[src.pop()]
    dmg = round(RESERVE_T75 * 60 / rate(W[nw]), 3)
    na = g.add('AmmunitionsJson', a, {'Name': 'ROC T75 (Reserve) ' + a['HUDName'].strip(), 'Damage': dmg})
    for r in rs: g.put('WeaponAmmunitionsJson', r['Id'], {'WeaponId': nw, 'AmmunitionId': na})
    for r in SW.values():
        if r and r['UnitId'] in units and r['WeaponId'] == ow: g.put('SquadWeaponsJson', r['Id'], {'WeaponId': nw})
    n = 0
    for r in SM.values():
        if r and r['UnitId'] in units:
            for k in ('PrimaryWeaponId', 'SpecialWeaponId'):
                if r.get(k) == ow: g.put('SquadMembersJson', r['Id'], {k: nw}); n += 1
    left = [r['UnitId'] for r in WA.values() if r and r['WeaponId'] == ow and r['UnitId'] >= 5000]
    ok(n == 3 * len(units) and left and not set(left) & set(units) and abs(rate(W[nw]) / 60 * dmg - RESERVE_T75) < 0.001,
       ('Reserve T75 own weapon, 3 gunners a squad, 0.6 a second; other T75 squads keep the shared gun', n, sorted(set(left)), dmg))
    return {'weapon': f'{ow} -> {nw}', 'round': f"{a['Id']} -> {na}", 'damage': f"{a['Damage']} -> {dmg}",
            'dps': f"{round(rate(W[ow]) / 60 * a['Damage'], 3)} -> {round(rate(W[nw]) / 60 * dmg, 3)}", 'gunners': n, 'other_t75_units': sorted(set(left))}
