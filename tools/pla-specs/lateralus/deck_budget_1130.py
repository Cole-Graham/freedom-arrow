"""Deck budget (Lateralus 30 Nov 2026 17:0x PST, thread 1568104480459722894): "increase the total deck budget from 10,000 -> 11,000 ... add +250
to each specialization to support, and +250 to infantry". A deck has two specializations, so +250 SUP and +250 INF on each spec give +1000,
which the country limit (CountriesJson.MaxPoints, 10000 for every playable country) must also allow. The extra INF slot is runtime
(SupportSlots.cs). Decks save only their specs, country and slots, not points, so saved decks get the new budget without being remade.
Playable specs only: shown in the hangar with points in their tabs (the preview specs have none; the hidden test specs keep 100000).
Corrected (Lateralus 1 Dec 2026 13:4x): "I only wanted to add 250 points TOTAL to each deck for support and infantry, which means adding
+125 to infantry and support in each spec and only increasing the budget to 10,500"."""
EXTRA = 125
OLD_MAX, NEW_MAX = 10000, 10500


def apply(t, g, ok, rec):
    S, C = t['SpecializationsJson'], t['CountriesJson']
    specs = sorted(i for i, s in S.items() if s and s.get('ShowInHangar') and (s.get('InfantryPoints') or 0) > 0 and (s.get('SupportPoints') or 0) > 0
                   and (s.get('InfantryPoints') or 0) < 100000)
    ok(len(specs) >= 18, ('playable specs with INF and SUP points', specs))
    for i in specs:
        g.put('SpecializationsJson', i, {'InfantryPoints': S[i]['InfantryPoints'] + EXTRA, 'SupportPoints': S[i]['SupportPoints'] + EXTRA})
    countries = sorted(i for i, c in C.items() if c and c.get('MaxPoints') == OLD_MAX)
    ok(countries and all(not C[i].get('Hidden') for i in countries), ('playable countries at 10000', countries))
    for i in countries:
        g.put('CountriesJson', i, {'MaxPoints': NEW_MAX})
    ok(all(S[i]['InfantryPoints'] % 125 == 0 and S[i]['SupportPoints'] % 125 == 0 for i in specs), 'spec points stay in steps of 125')
    rec['deck_budget_1130'] = {'specs': {S[i]['Name']: [S[i]['InfantryPoints'], S[i]['SupportPoints']] for i in specs},
                               'countries': {C[i]['Name']: C[i]['MaxPoints'] for i in countries}}
    print('DECK BUDGET', rec['deck_budget_1130'])
