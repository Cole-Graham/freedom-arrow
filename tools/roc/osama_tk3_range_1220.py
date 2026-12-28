"""Tien Kung III (Osama 20 Dec 2026, thread 1567745029781454889).
19:51 PST: "Tien Kung III should have 2750m range like the S-300PM2 with the 48N6P-01 missiles".
20:2x PST: "it should get the increased burn time 4.9s, we should reprice it to 230."
The TK-III round (the ROC copy of the PAC-2 GEM+ with the PAC-3 round's seeker) takes the 48N6P-01's stored range, 1375 = 2,750 m on the card
(was 1300 = 2,600 m), at low and high altitude, and its BurnTime, 4.9 s (was 4.6). The values are read from the 48N6P-01 row, not typed.
28 Dec 2026 00:2x PST, same thread: "Tien Kung III should probably be 220": the price is 220 (230 from 20 to 28 Dec).
The unit costs 220 (was 190, Lateralus's 5 Dec AA price pass; 240 before that). Nothing else moves: seeker 50, MaxSpeed 800, Acceleration 300,
damage, radius and supply cost stay. Only the ROC round: the Patriot and S-300 rounds are not touched. The round's only users are the card
unit and its off-deck '<name> v2' copy (v2_cards_1204.py), which takes the same price.
Called from batch_0_9_5b.py after the range rework (Lateralus 3 Dec, which takes this round from 1175 to 1300 and checks the 1175), the AA
price pass and the 15 Dec burn-time block, so every row has its final value. ROC is dev only."""
UNIT, ROUND, LIKE = 'ROC Tien Kung III', 'ROC TK-III', 'Missile AA S300PM Long'
OLD = {'LowAltRange': 1300.0, 'HighAltRange': 1300.0, 'BurnTime': 4.6}
NEW = {'LowAltRange': 1375.0, 'HighAltRange': 1375.0, 'BurnTime': 4.9}
COST = (190, 220)


def apply(t, g, ok, rec):
    A, U = t['AmmunitionsJson'], t['Units']
    u = rec['roc']['cards'][UNIT]['unit']
    mine = [r for r in A.values() if r and r.get('Name') == ROUND]
    like = [r for r in A.values() if r and r.get('Name') == LIKE and r.get('HUDName') == '48N6P-01']
    ok(len(mine) == 1 and len(like) == 1, (ROUND, LIKE, 'one row each', len(mine), len(like)))
    a, s = mine[0]['Id'], like[0]
    users = sorted({r['UnitId'] for r in t['WeaponAmmunitionsJson'].values() if r and r.get('AmmunitionId') == a})
    ok(U[u]['Name'] == UNIT and u in users and all(U[i]['Name'] in (UNIT, UNIT + ' v2') for i in users), (ROUND, 'only the Tien Kung III and its v2 copy fire it', users))
    ok({k: A[a][k] for k in OLD} == OLD and {k: s[k] for k in NEW} == NEW, (ROUND, 'before: 1300 / 4.6 s; 48N6P-01 1375 / 4.9 s', {k: A[a][k] for k in OLD}, {k: s[k] for k in NEW}))
    ok((A[a]['MaxSpeed'], A[a]['Acceleration']) == (s['MaxSpeed'], s['Acceleration']) == (800, 300), (ROUND, 'same motor speed and acceleration as the 48N6P-01'))
    g.put('AmmunitionsJson', a, {k: s[k] for k in NEW})
    ok({k: A[a][k] for k in NEW} == NEW and A[a]['Seeker'] == 50, (ROUND, 'range 1375, burn 4.9 s, seeker kept'))
    for i in users:
        ok(U[i]['Cost'] == COST[0] and not U[i].get('OriginalCost'), (U[i]['Name'], 'before: 190', U[i]['Cost']))
        g.put('Units', i, {'Cost': COST[1]})
        ok(U[i]['Cost'] == COST[1], (U[i]['Name'], 'cost 220'))
    out = {'unit': u, 'users': users, 'ammo': a, 'like': s['Id'], 'range': [OLD['LowAltRange'], NEW['LowAltRange']], 'card_m': [OLD['LowAltRange'] * 2, NEW['LowAltRange'] * 2],
           'burn': [OLD['BurnTime'], NEW['BurnTime']], 'cost': list(COST)}
    rec['roc_osama_tk3_range_1220'] = out
    return out
