"""ROC cards hidden (Osama 20 Dec 2026 19:4x PST, thread 1567745029781454889): "hide Patriot Pac 3 and Himars" / "from the ROC spec".
The deck cards of 'ROC Patriot PAC-3 MSE' and 'ROC M142 HIMARS' leave the ROC specialization (the spec row and any transport rows on it), as
for the Kestrel ATGM Team and the Reserve Marine (osama_infantry_1220.py). The unit rows stay, so no ROC unit ID moves and the cards come back
by taking a name off HIDE. Only the ROC copies: the US Patriot PAC-3 MSE and M142 HIMARS are not touched. Runs last in the ROC scope."""
HIDE = ('ROC Patriot PAC-3 MSE', 'ROC M142 HIMARS')


def apply(t, g, ok, rec):
    U = t['Units']
    rows = lambda tab, **kw: sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])
    out = {}
    for n in HIDE:
        u = rec['roc']['cards'][n]['unit']; sas = rows('SpecializationAvailabilitiesJson', UnitId=u)
        ok(U[u]['Name'] == n and len(sas) == 1 and not U[u].get('IsUnitModification') and not rows('TransportAvailabilitiesJson', UnitId=u)
           and not [o for o in t['OptionsJson'].values() if o and o.get('ReplaceUnitId') == u], (n, 'before: one deck card, not a transport, no loadout swaps onto it', len(sas)))
        tas = rows('TransportAvailabilitiesJson', SpecializationAvailabilityId=sas[0]['Id'])
        for r in tas: g.remove('TransportAvailabilitiesJson', r['Id'])
        g.remove('SpecializationAvailabilitiesJson', sas[0]['Id'])
        ok(not rows('SpecializationAvailabilitiesJson', UnitId=u) and U[u]['Name'] == n, (n, 'no deck card; unit row kept'))
        out[n] = {'unit': u, 'hud': U[u]['HUDName'], 'spec': sas[0]['SpecializationId'], 'cards_before': sas[0]['MaxAvailabilityXp0'], 'transport_rows_removed': len(tas)}
        rec['roc']['cards'][n]['cards'] = 0
    rec['roc_osama_hide_1220'] = out
    return out
