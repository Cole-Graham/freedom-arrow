"""Weapons Squad (USA) 95 -> 85 points (Lateralus 29 Dec 2026 10:20 PST, thread 1568104480459722894: "Weapons Squad: 95 -> 85"). The Chinese Weapons Squad (1199, 60 points) is another card and stays."""
SQUAD, CHINA = 66, 1199


def apply(t, g, ok, rec):
    U, O, M = t['Units'], t['OptionsJson'], t['ModificationsJson']
    ok(U[SQUAD]['HUDName'].strip() == 'Weapons Squad' and U[SQUAD]['CountryId'] == 2 and U[SQUAD]['Cost'] == 95 and not U[SQUAD].get('OriginalCost'), ('Weapons Squad price before', U[SQUAD]['Cost']))
    ok(not any(o and o.get('ReplaceUnitId') == SQUAD for o in O.values()) and not any(m and m['UnitId'] == SQUAD for m in M.values()), 'Weapons Squad: one card, no loadouts, no swap row')
    g.put('Units', SQUAD, {'Cost': 85})
    ok(U[SQUAD]['Cost'] == 85 and U[CHINA]['Cost'] == 60, 'Weapons Squad 85, the Chinese one 60 as before')
    rec['weapons_squad_price_1229'] = {'Weapons Squad': '95 -> 85'}
    return rec['weapons_squad_price_1229']
