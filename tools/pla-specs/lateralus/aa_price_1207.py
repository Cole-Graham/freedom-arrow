"""Ground anti-air prices, second pass (Lateralus 7 Dec 2026, thread 1568104480459722894: "HHQ-10 price 220 -> 175 / PGZ-95 price 130 -> 110 /
PGZ-88 price 70 -> 60 / PGZ-09 price 90 -> 80 / Centurion C-RAM 85 -> 90 / ZSU-23 Biryusa loadout +0 -> +15 / 2K22 Tunguska-M: Price 175 -> 150,
M1 Loadout +25 -> +50, Pantsir-SV loadout +75 -> +100 / queue it for rc.5"). Runs after aa_price_1205.py. No swap row points at these units and
no other unit carries their names (checked 7 Dec). Every value is checked first."""
UNITS = {
    1273: (220, 175), 1052: (130, 110), 1051: (70, 60), 909: (90, 80), 250: (85, 90), 233: (175, 150)}   # unit id: (old Cost, new Cost)
OPTIONS = {
    519: (0, 15), 547: (25, 50), 548: (75, 100)}   # option id: (old Cost, new Cost); 519 Shilka Biryusa radar, 547 Tunguska-M1, 548 Pantsir-SV


def apply(t, g, ok, rec):
    U, O = t['Units'], t['OptionsJson']
    for k, (old, new) in UNITS.items():
        ok(U[k]['Cost'] == old and not U[k].get('OriginalCost'), ('AA price before', k, U[k].get('HUDName'), U[k]['Cost'], U[k].get('OriginalCost')))
        g.put('Units', k, {'Cost': new})
    for k, (old, new) in OPTIONS.items():
        ok(O[k]['Cost'] == old, ('AA option before', k, O[k].get('Name'), O[k]['Cost']))
        g.put('OptionsJson', k, {'Cost': new})
    ids = set(UNITS) | {221}
    ok(not any(o and o.get('ReplaceUnitId') in ids for o in O.values()), 'no swap row points at a repriced unit')
    ok(U[233]['Cost'] + O[547]['Cost'] == 200 and U[233]['Cost'] + O[548]['Cost'] == 250, 'Tunguska-M1 loadout 200, Pantsir-SV loadout 250')
    ok(U[221]['Cost'] + O[519]['Cost'] == 60, 'Shilka Biryusa loadout 60')
    rec['aa_price_1207'] = {'units': len(UNITS), 'options': len(OPTIONS)}
    print('AA PRICE 1207', rec['aa_price_1207'])
