"""HJ-73D Team (China, unit 1168) 30 -> 35 points (Lateralus 29 Dec 2026 10:33 PST, thread 1580640410185764885: "HJ-73D Team: 30 -> 35"). The unit has no loadouts and no swap row points at it."""
TEAM = 1168


def apply(t, g, ok, rec):
    U, O, M = t['Units'], t['OptionsJson'], t['ModificationsJson']
    ok(U[TEAM]['Name'] == 'PLA HJ-73D Team' and U[TEAM]['HUDName'].strip() == 'HJ-73D Team' and U[TEAM]['Cost'] == 30 and not U[TEAM].get('OriginalCost'), ('HJ-73D Team price before', U[TEAM]['HUDName'], U[TEAM]['Cost']))
    ok(not any(m and m['UnitId'] == TEAM for m in M.values()) and not any(o and o.get('ReplaceUnitId') == TEAM for o in O.values()), 'HJ-73D Team: no loadouts, no swap row')
    g.put('Units', TEAM, {'Cost': 35})
    ok(U[TEAM]['Cost'] == 35, 'HJ-73D Team 35')
    rec['hj73d_team_price_1229'] = {'HJ-73D Team': '30 -> 35'}
    return rec['hj73d_team_price_1229']
