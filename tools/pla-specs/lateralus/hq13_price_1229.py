"""HQ-13 SHORAD 170 -> 145 points (Lateralus 29 Dec 2026 09:53 PST, thread 1577770382537134193: "HQ-13 SHORAD: 170 -> 145"). 170 is Osama's price of 27 Nov
(pla_light_brigade_hq13_sam_1127.py). One card without loadouts; no swap row points at it."""
HQ13 = 6008


def apply(t, g, ok, rec):
    U, O = t['Units'], t['OptionsJson']
    ok(U[HQ13]['HUDName'].strip() == 'HQ-13 SHORAD' and U[HQ13]['Cost'] == 170 and not U[HQ13].get('OriginalCost'), ('HQ-13 SHORAD price before', U[HQ13]['Cost']))
    ok(not any(o and o.get('ReplaceUnitId') == HQ13 for o in O.values()), 'no swap row points at the HQ-13 SHORAD')
    g.put('Units', HQ13, {'Cost': 145})
    ok(U[HQ13]['Cost'] == 145, 'HQ-13 SHORAD 145')
    rec['hq13_price_1229'] = {'HQ-13 SHORAD': '170 -> 145'}
    return rec['hq13_price_1229']
