"""Flying Tigers 60 pts (Osama 28 Nov 2026 22:2x PST, thread 1567745029781454889: "Flying tigers 60 pts").
'PLA Beijing Swords 蓝剑' (1187), shown as Flying Tigers, Light CAB card (spec 70), no loadout rows: 55 -> 60. Runs at the end."""
FT = 1187


def apply(t, g, ok, rec):
    U, O, M = t['Units'], t['OptionsJson'], t['ModificationsJson']
    ok(U[FT]['HUDName'] == 'Flying Tigers' and U[FT]['Cost'] == 55 and not U[FT].get('OriginalCost'), ('Flying Tigers 1187 at 55', U[FT].get('Cost')))
    ok(not any(o and o.get('ReplaceUnitId') == FT for o in O.values()) and not any(m and m.get('UnitId') == FT for m in M.values()), 'no loadout rows')
    g.put('Units', FT, {'Cost': 60})
    rec['osama_flying_tigers_1128'] = {'cost': [55, 60]}
    print('FLYING TIGERS', rec['osama_flying_tigers_1128'])
