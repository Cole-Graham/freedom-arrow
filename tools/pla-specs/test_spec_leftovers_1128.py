"""'Test: Hidden Units' heading in the Arsenal (Osama 28 Nov 2026 17:5x, thread 1567745029781454889: "remove this test: hidden units"). The China
hidden-units test spec (26) ships hidden; the Arsenal still shows its heading when a unit with a spec-26 card is shown. In 0.9.8-dev.12 two units
came back to the Arsenal with their old spec-26 test card left in place: ZSL-92B (1079) and ZTZ-98 (1309). A unit with a real card loses its
leftover test card (ZTZ-98); a unit with only a test card is hidden again (ZSL-92B: the ZSL-92's weapons-package loadout since 27 Nov). Any shown unit is checked, so a later return does not bring the heading back. Runs at the end."""
TEST_SPECS = (26, 27, 28)


def apply(t, g, ok, rec):
    U, SA, TA = t['Units'], t['SpecializationAvailabilitiesJson'], t['TransportAvailabilitiesJson']
    test = [r for r in SA.values() if r and r['SpecializationId'] in TEST_SPECS and U.get(r['UnitId']) and U[r['UnitId']].get('DisplayInArmory', True) is not False]
    names = sorted({(r['UnitId'], U[r['UnitId']].get('HUDName')) for r in test})
    ok({u for u, _ in names} >= {1079, 1309}, ('ZSL-92B and ZTZ-98 found', names))
    removed, hidden = [], []
    for r in test:
        if any(x and x['UnitId'] == r['UnitId'] and x['SpecializationId'] not in TEST_SPECS for x in SA.values()):
            # a real card exists: the leftover test card goes (with its transport rows)
            for k, ta in list(TA.items()):
                if ta and ta.get('SpecializationAvailabilityId') == r['Id']: g.remove('TransportAvailabilitiesJson', k)
            g.remove('SpecializationAvailabilitiesJson', r['Id']); removed.append([r['Id'], r['UnitId'], U[r['UnitId']].get('HUDName')])
        elif r['UnitId'] not in [h[0] for h in hidden]:
            # only a test card: the unit is meant to be hidden (ZSL-92B = the ZSL-92's weapons-package loadout since 27 Nov)
            g.put('Units', r['UnitId'], {'DisplayInArmory': False}); hidden.append([r['UnitId'], U[r['UnitId']].get('HUDName')])
    ok(not [r for r in SA.values() if r and r['SpecializationId'] in TEST_SPECS and U.get(r['UnitId']) and U[r['UnitId']].get('DisplayInArmory', True) is not False], 'no shown unit in a test spec')
    rec['test_spec_leftovers_1128'] = {'test_cards_removed': removed, 'hidden_again': hidden}
    print('TEST SPEC LEFTOVERS', rec['test_spec_leftovers_1128'])
