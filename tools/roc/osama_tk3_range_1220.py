"""Tien Kung III range (Osama 20 Dec 2026 19:51 PST, thread 1567745029781454889): "Tien Kung III should have 2750m range like the S-300PM2
with the 48N6P-01 missiles".
The TK-III round (the ROC copy of the PAC-2 GEM+ with the PAC-3 round's seeker) takes the 48N6P-01's stored range, 1375 = 2,750 m on the card
(was 1300 = 2,600 m), at low and high altitude. The value is read from the 48N6P-01 row, not typed. Nothing else moves: seeker 50, motor
(800 / 300 / 4.6 s), damage, radius, supply cost and price stay. Only the ROC round: the Patriot and S-300 rounds are not touched. The round's
only users are the card unit and its off-deck '<name> v2' copy (v2_cards_1204.py).
Called from batch_0_9_5b.py after the range rework (Lateralus 3 Dec, which takes this round from 1175 to 1300 and checks the 1175) and after
the 15 Dec burn-time block, so both rows have their final values. ROC is dev only."""
UNIT, ROUND, LIKE, OLD = 'ROC Tien Kung III', 'ROC TK-III', 'Missile AA S300PM Long', 1300.0
KEYS = ('LowAltRange', 'HighAltRange')


def apply(t, g, ok, rec):
    A, U = t['AmmunitionsJson'], t['Units']
    u = rec['roc']['cards'][UNIT]['unit']
    mine = [r for r in A.values() if r and r.get('Name') == ROUND]
    like = [r for r in A.values() if r and r.get('Name') == LIKE and r.get('HUDName') == '48N6P-01']
    ok(len(mine) == 1 and len(like) == 1, (ROUND, LIKE, 'one row each', len(mine), len(like)))
    a, s = mine[0]['Id'], like[0]
    users = sorted({r['UnitId'] for r in t['WeaponAmmunitionsJson'].values() if r and r.get('AmmunitionId') == a})
    ok(U[u]['Name'] == UNIT and u in users and all(U[i]['Name'] in (UNIT, UNIT + ' v2') for i in users), (ROUND, 'only the Tien Kung III and its v2 copy fire it', users))
    ok(all(A[a][k] == OLD for k in KEYS) and all(s[k] == 1375.0 for k in KEYS), (ROUND, 'before: 1300; 48N6P-01 1375', [A[a][k] for k in KEYS], [s[k] for k in KEYS]))
    g.put('AmmunitionsJson', a, {k: s[k] for k in KEYS})
    ok(all(A[a][k] == s[k] for k in KEYS) and A[a]['Seeker'] == 50 and A[a]['BurnTime'] == 4.6, (ROUND, 'range 1375, seeker and motor kept'))
    out = {'unit': u, 'users': users, 'ammo': a, 'like': s['Id'], 'range': [OLD, s[KEYS[0]]], 'card_m': [OLD * 2, s[KEYS[0]] * 2]}
    rec['roc_osama_tk3_range_1220'] = out
    return out
