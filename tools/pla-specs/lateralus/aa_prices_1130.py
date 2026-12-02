"""Prices (Lateralus 30 Nov 2026 18:5x PST, thread 1572962048705429598, "queue it up"): BARS FS 60 -> 90, Rangers Stinger 75 -> 100 -> 90 (Lateralus 30 Nov 20:1x),
Stinger team 70 -> 40 -> 45 -> 50 (Lateralus 1 Dec 12:5x, 21:1x, 'queue it up'); BARS Kornet 75 -> 90 (23:0x, for dev.7). Card price = Units.Cost (no loadout costs on these cards; Rangers Stinger's one loadout 1852 swaps to itself, +0).
'Stinger team' is two cards: 69 at 70 (this one, the price named) and 440 at 65 (unchanged)."""
COST = {612: ('BARS FS', 60, 90), 73: ('Rangers Stinger', 75, 90), 69: ('Stinger team', 70, 50),
        721: ('BARS Kornet', 75, 90)}   # Lateralus 30 Nov 23:0x, for dev.7


def apply(t, g, ok, rec):
    U, O, M = t['Units'], t['OptionsJson'], t['ModificationsJson']
    for uid, (name, old, new) in COST.items():
        ok(U[uid]['HUDName'].strip() == name and U[uid]['Cost'] == old, ('price before', uid, U[uid]['HUDName'], U[uid]['Cost']))
        ok(all(o.get('Cost', 0) == 0 for o in O.values() if o and M.get(o['ModificationId'], {}).get('UnitId') == uid), ('no priced options', uid))
        ok(not any(o.get('ReplaceUnitId') == uid and M.get(o['ModificationId'], {}).get('UnitId') != uid for o in O.values() if o), ('not a swap row', uid))
        g.put('Units', uid, {'Cost': new})
    ok(U[440]['HUDName'].strip() == 'Stinger team' and U[440]['Cost'] == 65, 'second Stinger team card unchanged')
    rec['aa_prices_1130'] = {n: [o, c] for n, o, c in COST.values()}
    print('AA PRICES 1130', rec['aa_prices_1130'])
