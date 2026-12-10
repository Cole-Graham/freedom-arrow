"""ROC AA Team price 50, SF Section price 70 and in the Infantry tab (Tim Gery 10 Dec 2026 09:4x #roc: "Change the price of the ROC AA Team to 50.
Change the price of the SF Section to 70. Move the SF Section to the Infantry category."). OriginalCost is 0 on both, so Units.Cost is the
card price. Category = Units.CategoryType, read from the ROC Marine card (Infantry tab). Loadout swap rows of these cards (if any) move with the
base so their option price (swap - base) is unchanged."""
CARDS = {'ROC DMS Team': ('ROC AA Team', 50), 'ROC SF Section': ('SF Section', 70)}
INF_REF, MOVE = 'ROC Marine', 'ROC SF Section'


def apply(t, g, ok, rec):
    U, O = t['Units'], t['OptionsJson']
    out = {}
    for key, (hud, cost) in CARDS.items():
        uid = rec['roc']['cards'][key]['unit']; u = U[uid]
        ok(u['HUDName'].strip() == hud and not u.get('OriginalCost'), (key, 'card', u['HUDName'], u.get('OriginalCost')))
        was = u['Cost']; d = cost - was
        swaps = [o for o in O.values() if o and o.get('ReplaceUnitId') and t['ModificationsJson'][o['ModificationId']]['UnitId'] == uid]
        g.put('Units', uid, {'Cost': cost})
        moved = []
        for o in swaps:
            vu = o['ReplaceUnitId']
            if vu != uid and not U[vu].get('OriginalCost'):
                g.put('Units', vu, {'Cost': U[vu]['Cost'] + d}); moved.append((U[vu]['HUDName'], U[vu]['Cost']))
        ok(U[uid]['Cost'] == cost, (key, 'price readback'))
        out[key] = {'unit': uid, 'cost': (was, cost), 'swap_units': moved}
    sf = rec['roc']['cards'][MOVE]['unit']; inf = U[rec['roc']['cards'][INF_REF]['unit']]['CategoryType']
    before = U[sf]['CategoryType']
    g.put('Units', sf, {'CategoryType': inf})
    ok(U[sf]['CategoryType'] == inf, (MOVE, 'category readback'))
    out[MOVE]['category'] = (before, inf)
    rec['roc_aa_sf_1210'] = out
    return out
