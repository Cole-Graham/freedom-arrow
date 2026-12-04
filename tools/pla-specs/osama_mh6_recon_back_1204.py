"""Osama 4 Dec 2026 07:0x PST (thread 1567745029781454889): "Bring back the little bird recon to sf".
MH-6 Little Bird Recon (unit 736) was hidden by recon_helis_us_1123 (Lateralus 23 Nov: "remove the MH-6 Little Bird Recon"); its old card was
Special Operations Forces row 2001069. Runs after test_specs_1123, before the first reserved scope (plb) seals live rows, and only re-uses its own old Id; live Ids come from a counter, so no new row Id moves: the old row comes back unchanged (same Id, so
saved decks that had it work again), DisplayInArmory True, and its US test spec row (test_specs_1123) is removed.
Unit, cost (35), optics and cargo 0 unchanged."""
UID, ROW, SOF = 736, 2001069, 13


def apply(t, g, ok, rec):
    U, S, SA = t['Units'], t['SpecializationsJson'], t['SpecializationAvailabilitiesJson']
    rows, links = rec['hidden_rows'][UID]
    test = [k for k, r in SA.items() if r and r['UnitId'] == UID]
    ok(len(test) == 1 and SA[test[0]]['SpecializationId'] == 27, ('MH-6 Recon only in the US test spec', test))
    ok(U[UID]['HUDName'] == 'MH-6 Little Bird Recon' and [r['Id'] for r in rows] == [ROW] and rows[0]['SpecializationId'] == SOF and not links
       and S[SOF]['Name'] == 'Special Operations Forces' and ROW not in SA, ('MH-6 Recon old SOF row', U[UID]['HUDName'], [r['Id'] for r in rows]))
    g.put('SpecializationAvailabilitiesJson', ROW, {k: v for k, v in rows[0].items() if k != 'Id'})
    g.put('Units', UID, {'DisplayInArmory': True})
    g.remove('SpecializationAvailabilitiesJson', test[0])
    ok([k for k, r in SA.items() if r and r['UnitId'] == UID] == [ROW] and SA[ROW]['UnitId'] == UID and SA[ROW]['SpecializationId'] == SOF and U[UID]['DisplayInArmory'] is True, 'MH-6 Recon back in SOF')
    rec['osama_mh6_recon_back_1204'] = {'unit': UID, 'row': ROW, 'cards': SA[ROW].get('MaxAvailabilityXp0'), 'cost': U[UID]['Cost']}
    print('MH-6 RECON BACK', rec['osama_mh6_recon_back_1204'])
