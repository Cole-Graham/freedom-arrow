"""Type 100 CSV base price 145 -> 160 (Osama 28 Nov 2026 16:0x PST, thread 1567745029781454889: "Type 100 CSV to base price 160 (forgot to
increase price after some buffs)"). Both base rows: 1294 (PLA ZBD-100) and its transport copy 1416 (focolate fix: own loadout rows). Loadout
option prices stay (APS +40, CH-901 +60, CH-901 + APS +100); the swap rows follow, base + option (audit_swap_prices): 185 -> 200, 205 -> 220,
245 -> 260. Put-only, at the end."""
BASES = {1294: {31357: 1414, 31358: 1295, 31359: 1415}, 1416: {31361: 1417, 31362: 1418, 31363: 1419}}


def apply(t, g, ok, rec):
    U, O = t['Units'], t['OptionsJson']
    out = {}
    for base, swaps in BASES.items():
        ok('Type 100 CSV' in U[base]['HUDName'] and U[base]['Cost'] == 145 and not U[base].get('OriginalCost'), (base, U[base]['HUDName'], U[base]['Cost']))
        g.put('Units', base, {'Cost': 160})
        for opt, row in swaps.items():
            ok(O[opt]['ReplaceUnitId'] == row and U[row]['Cost'] == 145 + O[opt]['Cost'], (opt, row, U[row]['Cost'], O[opt]['Cost']))
            g.put('Units', row, {'Cost': 160 + O[opt]['Cost']})
            out[U[row]['Name']] = [145 + O[opt]['Cost'], U[row]['Cost']]
        out[U[base]['Name']] = [145, 160]
    rec['osama_type100_price_1128'] = out
    print('TYPE 100 PRICE', out)
