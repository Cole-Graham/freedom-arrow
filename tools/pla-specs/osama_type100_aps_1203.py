"""Osama 3 Dec 2026 22:0x (thread 1567745029781454889): "APS for type 100 CSV is +60 (and the combo aps and ch901 increased to +120)".
ZBD-100 / Type 100 CSV loadouts (swap rows; base 160): GL-5 APS +40 -> +60 (card 200 -> 220), 9x CH-901 + GL-5 APS +100 -> +120
(260 -> 280); 40 mm CT +0 and 9x CH-901 +60 unchanged. Both the combat card (modification 2019904) and the transport card (2020833);
each swap row's Cost = base + option (audit_swap_prices.py)."""
CHANGES = {'40 mm CT + GL-5 APS': (40, 60), '9x CH-901 + GL-5 APS': (100, 120)}


def apply(t, g, ok, rec):
    O, U = t['OptionsJson'], t['Units']
    out = []
    for mod, base_unit in ((2019904, 1294), (2020833, 1416)):
        base = U[base_unit]['Cost']
        ok(base == 160, ('ZBD-100 base cost', base_unit, base))
        for oid, o in O.items():
            if not o or o['ModificationId'] != mod or o['UIName'] not in CHANGES: continue
            before, after = CHANGES[o['UIName']]
            ok(o['Cost'] == before and U[o['ReplaceUnitId']]['Cost'] == base + before, ('before', oid, o['UIName'], o['Cost'], U[o['ReplaceUnitId']]['Cost']))
            g.put('OptionsJson', oid, {'Cost': after})
            g.put('Units', o['ReplaceUnitId'], {'Cost': base + after})
            out.append(f"{o['Name']}: +{before} -> +{after}, unit {o['ReplaceUnitId']} {base + before} -> {base + after}")
    ok(len(out) == 4, ('4 loadouts changed', out))
    rec['osama_type100_aps_1203'] = out
    print('TYPE 100 APS 1203', out)
