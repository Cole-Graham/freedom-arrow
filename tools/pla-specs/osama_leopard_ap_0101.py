"""Armour-piercing rounds of the Leopards (Osama 1 Jan 2027 16:11, Virgil V1003 2: "leopard 2a7 gets dm63 and its only 475-525mm penetration, leopard 2a8 should get 500-550 penetration"). The larger number is close up, the smaller at full range.
- Leopard 2A8, the public one (503, Baltic spec) and the German one (7235): DM73, row 602, 525 falling to 500 -> 550 falling to 500. This overrules row 22 of the NightxBandit sheet (4 Dec) for the 2A8.
- Leopard 2A7, the German one (1406): a row of its own, "DM63", 525 falling to 475.
- Challenger 3 (7003, dev builds): a row of its own, "DM63A1", 550 falling to 500 as before. 16:37: "Challenger 3 gets the DM63A1 which is unique to the Challenger 3 and it's 500-550" (Virgil V1010 4). No other card shows that name.
- Row 575 is the base game's and stays as it is; only the base game's own Leopard 2A7 (481) has it, which has no card."""
DM73, DM63, CH3, LEO = 602, 575, 7003, 1406


def apply(t, g, ok, rec):
    U, A, WA = t['Units'], t['AmmunitionsJson'], t['WeaponAmmunitionsJson']; pen = lambda i: (A[i]['PenetrationAtMinRange'], A[i]['PenetrationAtGroundRange']); users = lambda i: {r['UnitId'] for r in WA.values() if r and r['AmmunitionId'] == i}; was = dict(A[DM63])
    ok(pen(DM73) == (525.0, 500.0) and pen(DM63) == (550.0, 500.0), ('Leopard rounds before', pen(DM73), pen(DM63)))
    ok({U[i]['HUDName'] for i in users(DM73)} == {'Leopard 2A8'} and {U[i]['HUDName'] for i in users(DM63)} <= {'Leopard 2A7', 'Challenger 3'}, ('who fires them', users(DM73), users(DM63)))
    g.put('AmmunitionsJson', DM73, {'PenetrationAtMinRange': 550.0}); out = {'DM73': pen(DM73)}
    for unit, hud, fields in ((CH3, 'DM63A1 APFSDS', {'Name': 'Round 120 L55A1 DM63A1 AP Challenger 3'}), (LEO, 'DM63 APFSDS', {'Name': 'Round 120 L55A1 DM63 AP Leopard 2A7', 'PenetrationAtMinRange': 525.0, 'PenetrationAtGroundRange': 475.0})):
        rows = [r for r in WA.values() if r and r['AmmunitionId'] == DM63 and r['UnitId'] == unit]
        if not rows: continue
        own = g.add('AmmunitionsJson', A[DM63], {**fields, 'HUDName': hud})
        for r in rows: g.put('WeaponAmmunitionsJson', r['Id'], {'AmmunitionId': own})
        out[U[unit]['HUDName']] = [own, hud, pen(own)]
    cards = {r['UnitId'] for r in t['SpecializationAvailabilitiesJson'].values() if r}; named = {u for i, a in A.items() if a and 'DM63A1' in (a['HUDName'] or '') for u in users(i)}
    ok(named & cards <= {CH3} and A[DM63] == was and users(DM63) <= {481} and 481 not in cards and pen(DM73) == (550.0, 500.0), ('DM63A1 on the Challenger 3 only', named & cards, users(DM63)))
    return out
