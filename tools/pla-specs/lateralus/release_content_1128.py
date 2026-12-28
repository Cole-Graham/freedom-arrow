"""Dev-only units never ship in a release or a release candidate (Lateralus 28 Nov 2026 14:2x PST, thread 1572962048705429598: "yes test units
should never be in any release builds or RC builds").
Which units: the list tools/pla-specs/dev-only-units.json, by internal unit Name (Lateralus 20 Dec 2026 11:25 PST, thread 1567745029781454889:
"Forget putting 'TEST' in the names of units, we will just maintain a list of units that are dev only"). Until then a unit was dev only when its
card name had the word TEST or Test; the 69 units that rule caught are the first list. The card name decides nothing now.
In a release (0.9.8, 0.9.8b) or release candidate (0.9.8-rc.1) the cards of a listed unit and the transport rows on them are removed, and so are
transport rows that offer it, so no deck can take it; the unit rows stay, as for the FK-3000 (nothing reachable uses them). Dev and test builds
keep them. package.py leaves the listed units' Arsenal models out of a release or RC model build, and its release check refuses either;
tools/native-models/build-sets.sh leaves them out of the release native sets.
Card names: in every build a listed unit that has a card loses a leading "TEST " (45 preview cards and the Object 195). Internal Names stay:
models.json, the native sets and their addresses use them.
Checks: every name on the list is a unit, and a unit whose card name still has the word TEST or Test must be on the list (nobody can rely on the
name again)."""
import json, re
from pathlib import Path
import roc_hook

LIST = Path(__file__).resolve().parents[1] / 'dev-only-units.json'
DEV_ONLY = frozenset(json.loads(LIST.read_text())['units'])
TEST_NAME = re.compile(r'\bTEST\b|\bTest\b')   # only for the check below; not a rule any more


def is_dev_only(name):
    """name: a unit's internal Name (= its models.json key)."""
    return name in DEV_ONLY


def test_units(t):
    return {i for i, u in t['Units'].items() if u and u.get('Name') in DEV_ONLY}


def apply(t, g, ok, rec, version):
    U = t['Units']
    names = {u.get('Name') for u in U.values() if u}
    ok(not (DEV_ONLY - names), ('dev-only-units.json names a unit that does not exist', sorted(DEV_ONLY - names)[:10]))
    tests = test_units(t)
    named = sorted((i, U[i]['HUDName']) for i, u in U.items() if u and TEST_NAME.search(str(u.get('HUDName') or '')) and i not in tests)
    ok(not named, ('a card name has the word TEST but the unit is not in dev-only-units.json (the list is the rule; the name decides nothing)', named[:10]))
    SA, TA = t['SpecializationAvailabilitiesJson'], t['TransportAvailabilitiesJson']
    cards = sorted(i for i, r in SA.items() if r and r['UnitId'] in tests)
    carded = {SA[i]['UnitId'] for i in cards}
    renamed = []
    for i in sorted(carded):
        h = U[i].get('HUDName') or ''
        if h.startswith('TEST '):
            g.put('Units', i, {'HUDName': h[5:]}); renamed.append((i, h, U[i]['HUDName']))
    ok(not any(TEST_NAME.search(U[i].get('HUDName') or '') for i in carded), ('a dev-only card still shows TEST', [(i, U[i]['HUDName']) for i in carded if TEST_NAME.search(U[i].get('HUDName') or '')][:5]))
    if roc_hook.dev_version(version):
        rec['release_content_1128'] = {'version': version, 'dev_only_units': len(tests), 'cards_kept': len(cards), 'cards_renamed': len(renamed)}
        print('DEV-ONLY UNITS kept in a dev build:', len(tests), 'units,', len(cards), 'cards;', len(renamed), 'card names without TEST')
        return
    gone = set(cards)
    trs = sorted(i for i, r in TA.items() if r and (r.get('SpecializationAvailabilityId') in gone or r.get('UnitId') in tests))
    for i in trs: g.remove('TransportAvailabilitiesJson', i)
    for i in cards: g.remove('SpecializationAvailabilitiesJson', i)
    # A loadout option of a shipping unit that swaps to a listed unit (Abrams X -> M1E3, Osama 28 Dec 2026) goes too; its slot keeps the unit itself and hides (SingleOptionHide.cs).
    O, M = t['OptionsJson'], t['ModificationsJson']
    swaps = sorted(i for i, o in O.items() if o and o.get('ReplaceUnitId') in tests and M[o['ModificationId']]['UnitId'] not in tests)
    ok(not any(O[i].get('IsDefault') for i in swaps), ('release/RC: the default loadout of a shipping unit is a dev-only unit', swaps))
    for i in swaps: g.remove('OptionsJson', i)
    ok(not any(r and r['UnitId'] in tests for r in SA.values()), 'release/RC: no dev-only unit has a card')
    ok(not any(r and r.get('UnitId') in tests for r in TA.values()), 'release/RC: no dev-only unit is offered as a transport')
    rec['release_content_1128'] = {'version': version, 'dev_only_units': sorted(tests), 'removed_cards': cards, 'removed_transport_rows': trs, 'removed_swap_options': swaps}
    print('DEV-ONLY UNITS out of release/RC', version, ':', len(cards), 'cards,', len(trs), 'transport rows,', len(swaps), 'loadout swaps')
