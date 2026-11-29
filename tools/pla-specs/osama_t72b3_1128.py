"""T-72B3 140 points (Osama 28 Nov 2026 18:0x PST, thread 1567745029781454889: "T-72B3 to 140"). Unit 157 'T-72B3' 125 -> 140. Its variant slot
(T-72B3 +0, T-72B3M +25, T-72B3M obr. 16 +50) and engine slot are add-ons on the same card (no swap rows), so they follow: 140 / 165 / 190.
The separate T-72B3AM obr. 16 card (703, 165) is not changed. Put-only, at the end."""
T72B3 = 157


def apply(t, g, ok, rec):
    U, O = t['Units'], t['OptionsJson']
    u = U[T72B3]
    ok(u['HUDName'] == 'T-72B3' and u['Cost'] == 125 and not u.get('OriginalCost'), ('T-72B3 125 before', u['HUDName'], u['Cost']))
    ok(not any(o and o.get('ReplaceUnitId') == T72B3 for o in O.values()), 'no loadout swap rows to T-72B3')
    g.put('Units', T72B3, {'Cost': 140})
    rec['osama_t72b3_1128'] = {'unit': T72B3, 'cost': [125, 140]}
    print('T-72B3', rec['osama_t72b3_1128'])
