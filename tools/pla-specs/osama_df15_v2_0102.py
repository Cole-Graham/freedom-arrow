"""A second DF-15 card with the old model beside today's, dev builds only. Osama 2 Jan 2027: "I want to use our old DF-15 model, can we look at that one in the dev build? v2"; his rule of 29 Dec 2026: "we can make it V2 so that we can compare"
(Virgil V1148, V1165 B). Every number is a copy of today's card. Whether it stays, replaces today's or goes is his word after he has seen it.
The model (m_df15) is one piece: its launcher does not rise. It waits until the newest native set has it."""
import osama_mars_1228
SOURCE, NAME, HUD, SPEC, CHINA = 'PLA Catalogue DF-15', 'PLA DF-15 v2', 'DF-15 v2', 19, 4


def apply(t, g, ok, rec, dev, have=None):
    import osama_looks_1230
    have = osama_looks_1230.native() if have is None else have
    if not dev: return 'dev builds only'
    if NAME not in have: return 'waits for the model of ' + NAME
    c = osama_mars_1228.clone(t, g, ok, SOURCE, NAME, HUD, SPEC); U = t['Units']; p = next(r for r in U.values() if r and (r.get('Name') or '').strip() == SOURCE)
    g.put('Units', c['unit'], {'CountryId': CHINA, 'ContentMembership': p.get('ContentMembership'), 'Description': p.get('Description')})
    ok(p['CountryId'] == CHINA and all(U[c['unit']][k] == v for k, v in p.items() if k not in ('Id', 'Name', 'HUDName', 'DisplayInArmory', 'OriginalName', 'OriginalCost')), (NAME, 'the same unit row as', SOURCE))
    rec['osama_df15_v2_0102'] = c; return c
