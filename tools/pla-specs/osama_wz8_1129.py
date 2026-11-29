"""WZ-8 250 pts (Osama 29 Nov 2026 00:2x PST, thread 1567745029781454889: "WZ-8 to 250").
'PLA WZ-8' (1252, Light CAB card, no loadouts): Cost 300 -> 250. Runs at the end."""
WZ8 = 1252


def apply(t, g, ok, rec):
    U, O = t['Units'], t['OptionsJson']
    ok(U[WZ8]['HUDName'] == 'WZ-8' and U[WZ8]['Cost'] == 300 and not U[WZ8].get('OriginalCost'), ('WZ-8 1252 at 300', U[WZ8].get('Cost')))
    ok(not any(o and o.get('ReplaceUnitId') == WZ8 for o in O.values()), 'no loadout swaps to WZ-8')
    g.put('Units', WZ8, {'Cost': 250})
    rec['osama_wz8_1129'] = {'cost': [300, 250]}
    print('WZ-8', rec['osama_wz8_1129'])
