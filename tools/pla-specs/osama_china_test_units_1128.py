"""No China TEST units in any build (Osama 28 Nov 2026 21:5x PST, thread 1567745029781454889: "get rid of all the TEST units in china").
Dev builds kept them (lateralus/release_content_1128.py removes test cards only in a release or RC). Now, in every build, every China unit
(CountryId 4) whose card name has the word TEST or Test (the same rule as release_content_1128) loses its cards and the transport rows on or
to it, and is hidden in the Arsenal: the 10 "TEST 1L" one-layer copies (the PHL-03 result is now the real PHL-03 model) and the "Test ..."
infantry of the PLA Test spec. The unit rows stay (unreachable), so the IDs of every later row, and saved decks, do not move. Their one-layer
Arsenal models are no longer staged (model-rework-096/stage.py). Runs just before release_content_1128."""
import release_content_1128


def apply(t, g, ok, rec):
    U, SA, TA = t['Units'], t['SpecializationAvailabilitiesJson'], t['TransportAvailabilitiesJson']
    onelayer = {i for i, u in U.items() if u and str(u.get('Name') or '').endswith(' TEST 1L')}   # not on the list any more: they leave at the end of the batch (28 Dec)
    tests = sorted(onelayer | {i for i in release_content_1128.test_units(t) if U[i].get('CountryId') == 4})
    ok(len(onelayer) == 10, ('10 TEST 1L units', tests))
    cards = sorted(i for i, r in SA.items() if r and r['UnitId'] in tests)
    trs = sorted(i for i, r in TA.items() if r and (r.get('SpecializationAvailabilityId') in set(cards) or r.get('UnitId') in tests))
    shown = [(i, U[i]['HUDName']) for i in tests if U[i].get('DisplayInArmory')]
    for i in trs: g.remove('TransportAvailabilitiesJson', i)
    for i in cards: g.remove('SpecializationAvailabilitiesJson', i)
    for i, _ in shown: g.put('Units', i, {'DisplayInArmory': False})
    ok(not any(r and r['UnitId'] in tests for r in SA.values()) and not any(r and r.get('UnitId') in tests for r in TA.values()), 'no China test unit has a card or transport row')
    ok(not any(o and o.get('ReplaceUnitId') in tests for o in t['OptionsJson'].values()), 'no loadout swaps to a China test unit')
    rec['osama_china_test_units_1128'] = {'units': [(i, U[i]['HUDName']) for i in tests], 'cards_removed': len(cards), 'transport_rows_removed': len(trs), 'hidden': shown}
    print('CHINA TEST UNITS OUT', len(tests), 'units,', len(cards), 'cards,', len(trs), 'transport rows, hidden', [h for _, h in shown])
