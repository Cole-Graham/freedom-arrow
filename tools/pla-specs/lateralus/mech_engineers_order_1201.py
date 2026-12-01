"""Mech. Engineers Multipurpose loadout (unit 146, option 3347): weapon list order M4A1, M590A1, SMAW-D (Lateralus 1 Dec 2026 13:5x PST,
thread 1568104480459722894, "Queue it up"). All four SquadWeapons rows were Order 0 (as vanilla). Order sets only the Arsenal card and HUD list
order, not which weapon fires (docs/engine/infantry-casualty-and-weapon-order.md). The M203 he did not list goes last."""
UNIT = 146
ORDER = {199: ('M4A1', 1), 200: ('M590A1', 2), 202: ('SMAW-D', 3), 201: ('M203', 4)}


def apply(t, g, ok, rec):
    SW, W, U = t['SquadWeaponsJson'], t['WeaponsJson'], t['Units']
    ok(U[UNIT]['HUDName'] == 'Mech. Engineers', ('unit', UNIT, U[UNIT]['HUDName']))
    rows = sorted(r['Id'] for r in SW.values() if r and r['UnitId'] == UNIT)
    ok(rows == sorted(ORDER), ('Mech. Engineers squad weapon rows', rows))
    for rid, (name, order) in ORDER.items():
        ok(W[SW[rid]['WeaponId']]['HUDName'] == name and SW[rid].get('Order') == 0, ('row before', rid, SW[rid].get('Order')))
        g.put('SquadWeaponsJson', rid, {'Order': order})
    rec['mech_engineers_order_1201'] = [n for n, _ in sorted(ORDER.values(), key=lambda x: x[1])]
    print('MECH ENGINEERS ORDER', rec['mech_engineers_order_1201'])
