"""ROC Reserver (Tim Gery 13 Dec 2026 17:4x UTC #roc): "Adjusted the rate of fire for the Reserver's T65K2, resulting in a DPS of 0.3/s.
Adjusted the rate of fire for the Reserver's T75, resulting in a DPS of 1/s. Added 2 T85 grenade launchers to the Reserver. Changed the price to
45 points." T85 count (1 -> 3) and price (35 -> 45) are in roc.py. Rates here, damage unchanged: real rate = 60 x mag / ((mag - 1) x gap + reload)
(rifle_damage_1209.py), so gap = (60 x mag / rate - reload) / (mag - 1) with rate = DPS x 60 / damage.
T65K2: the Reserve squads get their own copy 'T65K2 (Reserve)' (the Reserve Scout keeps the shared ROC T65K2 at 0.25/s; Lateralus 'one name, one
set of stats'); same round (ROC T65K2 round, damage 1.0). T75 (Reserve) is already their own weapon (rifle_damage_1209.py). Reserve squads = the
Reserver card and its off-deck Kestrel swap unit. Runs after rifle_damage_1209.py, before death_order_1213.py."""
RESERVE = ('ROC Reserver', 'ROC Reserver Kestrel')
DPS = {'T65K2': 0.3, 'T75 (Reserve)': 1.0}


def apply(t, g, ok, rec):
    W, A, WA, U, SM, SW = (t[k] for k in ('WeaponsJson', 'AmmunitionsJson', 'WeaponAmmunitionsJson', 'Units', 'SquadMembersJson', 'SquadWeaponsJson'))
    rate = lambda w: 60 * w['MagazineSize'] / ((w['MagazineSize'] - 1) * w['TimeBetweenBurstsMin'] + w['MagazineReloadTimeMin'])
    hud = lambda w: W[w]['HUDName'].strip()
    units = [i for i, u in U.items() if u and u.get('Name') in RESERVE]
    ok(len(units) == 2, ('Reserve squads', units))
    out = {}
    for name, dps in DPS.items():
        old = {r['WeaponId'] for r in WA.values() if r and r['UnitId'] in units and hud(r['WeaponId']) == name}
        ok(len(old) == 1, ('Reserve squads share one', name, old))
        (ow,) = old
        rs = [r for r in WA.values() if r and r['UnitId'] in units and r['WeaponId'] == ow]
        aids = {r['AmmunitionId'] for r in rs}
        ok(len(aids) == 1, (name, 'one round', aids))
        dmg = A[aids.pop()]['Damage']
        w = W[ow]
        ok(w['TimeBetweenBurstsMin'] == w['TimeBetweenBurstsMax'] and w['MagazineReloadTimeMin'] == w['MagazineReloadTimeMax'], (name, 'fixed gap and reload'))
        gap = round((60 * w['MagazineSize'] / (dps * 60 / dmg) - w['MagazineReloadTimeMin']) / (w['MagazineSize'] - 1), 4)
        before, gap0 = round(rate(w) / 60 * dmg, 3), w['TimeBetweenBurstsMin']
        if name == 'T65K2':
            nw = g.add('WeaponsJson', w, {'Name': w['Name'] + ' (Reserve)', 'HUDName': 'T65K2 (Reserve)', 'TimeBetweenBurstsMin': gap, 'TimeBetweenBurstsMax': gap})
            for r in rs: g.put('WeaponAmmunitionsJson', r['Id'], {'WeaponId': nw})
            for r in SW.values():
                if r and r['UnitId'] in units and r['WeaponId'] == ow: g.put('SquadWeaponsJson', r['Id'], {'WeaponId': nw})
            n = 0
            for r in SM.values():
                if r and r['UnitId'] in units and r['PrimaryWeaponId'] == ow: g.put('SquadMembersJson', r['Id'], {'PrimaryWeaponId': nw}); n += 1
            left = sorted({r['UnitId'] for r in WA.values() if r and r['WeaponId'] == ow and r['UnitId'] >= 5000})
            ok(n == 6 * len(units) and left and not set(left) & set(units), ('T65K2 (Reserve): 6 a squad; other T65K2 squads keep the shared gun', n, left))
        else:
            nw = ow
            g.put('WeaponsJson', ow, {'TimeBetweenBurstsMin': gap, 'TimeBetweenBurstsMax': gap})
            left = []
        hx = A[[r for r in WA.values() if r and r['WeaponId'] == nw][0]['AmmunitionId']].get('HUDMultiplier') or 1
        ok(abs(rate(W[nw]) / 60 * dmg - dps) < 0.001, (name, 'DPS readback', rate(W[nw]), dmg))
        out[name] = {'weapon': f'{ow} -> {nw}', 'damage': dmg, 'gap': f'{gap0} -> {gap}', 'dps': f'{before} -> {dps}',
                     'card_rate': round(rate(W[nw]) * hx, 1), 'other_units': left}
    rec['roc_reserver_1213'] = out
    return out
