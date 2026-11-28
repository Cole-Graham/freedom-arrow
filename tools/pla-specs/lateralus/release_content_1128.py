"""Test units never ship in a release or a release candidate (Lateralus 28 Nov 2026 14:2x PST, thread 1572962048705429598: "yes test units should
never be in any release builds or RC builds"). A test unit is a unit whose card name has the word TEST or Test ("TEST 1L ZTZ-99A",
"Test HJ-12E Team"). In a release (0.9.8, 0.9.8b) or release candidate (0.9.8-rc.1) its cards and the transport rows on them are removed, and
so are transport rows that offer it, so no deck can take it; the unit rows stay, as for the FK-3000 (nothing reachable uses them). Dev and test
builds keep them. package.py leaves the test units' Arsenal models out of a release or RC model build, and its release check refuses either."""
import re
import roc_hook

TEST_NAME = re.compile(r'\bTEST\b|\bTest\b')


def test_units(t):
    return {i for i, u in t['Units'].items() if u and TEST_NAME.search(str(u.get('HUDName') or ''))}


def apply(t, g, ok, rec, version):
    tests = test_units(t)
    SA, TA = t['SpecializationAvailabilitiesJson'], t['TransportAvailabilitiesJson']
    cards = sorted(i for i, r in SA.items() if r and r['UnitId'] in tests)
    if roc_hook.dev_version(version):
        rec['release_content_1128'] = {'version': version, 'test_units': len(tests), 'cards_kept': len(cards)}
        print('TEST UNITS kept in a dev build:', len(tests), 'units,', len(cards), 'cards')
        return
    gone = set(cards)
    trs = sorted(i for i, r in TA.items() if r and (r.get('SpecializationAvailabilityId') in gone or r.get('UnitId') in tests))
    for i in trs: g.remove('TransportAvailabilitiesJson', i)
    for i in cards: g.remove('SpecializationAvailabilitiesJson', i)
    ok(not any(r and r['UnitId'] in tests for r in SA.values()), 'release/RC: no test unit has a card')
    ok(not any(r and r.get('UnitId') in tests for r in TA.values()), 'release/RC: no test unit is offered as a transport')
    rec['release_content_1128'] = {'version': version, 'test_units': sorted(tests), 'removed_cards': cards, 'removed_transport_rows': trs}
    print('TEST UNITS out of release/RC', version, ':', len(cards), 'cards,', len(trs), 'transport rows')
