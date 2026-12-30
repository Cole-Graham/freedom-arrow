"""No test specs in a release or release candidate (Osama 29 Nov 2026 00:3x PST, thread 1567745029781454889, building 0.9.8-rc.2: "as a release
candidate, this means no roc", "and no test vehicles or test specs or units").
lateralus/release_content_1128.py removes the cards of test-NAMED units in a release / RC. The test specs also hold units without "Test" in their
name: 'PLA Test' (22: uniform / helmet comparison squads, Rifle Squad, flight deck crew, QJY-201) and the hidden 'PLA / US / RU Test Hidden'
specs (26-28, switched on only by test-spec.json). In a release or RC every card of a spec whose Name has the word Test, and the transport rows on
those cards, are removed, so nothing in a test spec can be put in a deck. Runs just before release_content_1128.
Since 30 Dec 2026 the rows of the hidden-unit specs 26-28 leave a release too; in dev builds they stand in a nation of their own, Testing (testing_nation_1230.py)."""
import re
import roc_hook

TEST_SPEC = re.compile(r'\bTest\b')
HIDDEN = (26, 27, 28)


def apply(t, g, ok, rec, version):
    S, SA, TA = t['SpecializationsJson'], t['SpecializationAvailabilitiesJson'], t['TransportAvailabilitiesJson']
    specs = sorted(i for i, s in S.items() if s and TEST_SPEC.search(str(s.get('Name') or '')))
    ok(set(specs) >= {22, 26, 27, 28}, ('test specs found', [(i, S[i]['Name']) for i in specs]))
    if roc_hook.dev_version(version):
        rec['test_specs_release_1129'] = {'version': version, 'kept_in_dev': specs}
        return
    cards = sorted(i for i, r in SA.items() if r and r['SpecializationId'] in specs)
    gone = set(cards)
    trs = sorted(i for i, r in TA.items() if r and r.get('SpecializationAvailabilityId') in gone)
    for i in trs: g.remove('TransportAvailabilitiesJson', i)
    for i in cards: g.remove('SpecializationAvailabilitiesJson', i)
    ok(not any(r and r['SpecializationId'] in specs for r in SA.values()), 'release/RC: no card in a test spec')
    names = [(i, S[i]['Name']) for i in specs]
    for i in HIDDEN: g.remove('SpecializationsJson', i)
    rec['test_specs_release_1129'] = {'version': version, 'specs': names, 'removed_cards': len(cards), 'removed_transport_rows': len(trs)}
    print('TEST SPECS out of release/RC', version, ':', names, len(cards), 'cards,', len(trs), 'transport rows')
