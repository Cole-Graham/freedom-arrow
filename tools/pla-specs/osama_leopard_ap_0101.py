"""Armour-piercing rounds of the Leopards (Osama 1 Jan 2027 16:11, Virgil V1003 2: "leopard 2a7 gets dm63 and its only 475-525mm penetration, leopard 2a8 should get 500-550 penetration"). The larger number is close up, the smaller at full range.
- Leopard 2A8, the public one (503, Baltic spec) and the German one (7235): DM73, row 602, 525 falling to 500 -> 550 falling to 500. This overrules row 22 of the NightxBandit sheet (4 Dec) for the 2A8.
- Leopard 2A7, the German one (1406, dev builds) and the base game's (481, no card): DM63A1, row 575, 550 falling to 500 -> 525 falling to 475.
- The Challenger 3 (7003, dev builds) fired the same row 575. He did not name it, so it gets a copy with the numbers it had."""
DM73, DM63, CH3 = 602, 575, 7003


def apply(t, g, ok, rec):
    U, A, WA = t['Units'], t['AmmunitionsJson'], t['WeaponAmmunitionsJson']; pen = lambda i: (A[i]['PenetrationAtMinRange'], A[i]['PenetrationAtGroundRange']); users = lambda i: {r['UnitId'] for r in WA.values() if r and r['AmmunitionId'] == i}
    ok(pen(DM73) == (525.0, 500.0) and pen(DM63) == (550.0, 500.0), ('Leopard rounds before', pen(DM73), pen(DM63)))
    ok({U[i]['HUDName'] for i in users(DM73)} == {'Leopard 2A8'} and {U[i]['HUDName'] for i in users(DM63)} <= {'Leopard 2A7', 'Challenger 3'}, ('who fires them', users(DM73), users(DM63)))
    out = {'DM73': [list(pen(DM73)), [550.0, 500.0]], 'DM63A1': [list(pen(DM63)), [525.0, 475.0]]}
    rows = [r for r in WA.values() if r and r['AmmunitionId'] == DM63 and U[r['UnitId']]['HUDName'] == 'Challenger 3']
    if rows:
        own = g.add('AmmunitionsJson', A[DM63], {'Name': 'Round 120 L55A1 DM63A1 AP Challenger 3'})
        for r in rows: g.put('WeaponAmmunitionsJson', r['Id'], {'AmmunitionId': own})
        out['Challenger 3 own row'] = [own, list(pen(own))]
    g.put('AmmunitionsJson', DM73, {'PenetrationAtMinRange': 550.0}); g.put('AmmunitionsJson', DM63, {'PenetrationAtMinRange': 525.0, 'PenetrationAtGroundRange': 475.0})
    ok({U[i]['HUDName'] for i in users(DM63)} == {'Leopard 2A7'} and pen(DM73) == (550.0, 500.0) and pen(DM63) == (525.0, 475.0), 'Leopard rounds after')
    return out
