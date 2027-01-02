"""Dev-only units never ship in a release or a release candidate (Lateralus 28 Nov 2026 14:2x PST, thread 1572962048705429598: "yes test units
should never be in any release builds or RC builds").
Which units: the list tools/pla-specs/dev-only-units.json, by internal unit Name (Lateralus 20 Dec 2026 11:25 PST, thread 1567745029781454889:
"Forget putting 'TEST' in the names of units, we will just maintain a list of units that are dev only"). Until then a unit was dev only when its
card name had the word TEST or Test; the 69 units that rule caught are the first list. The card name decides nothing now.
In a release (0.9.8, 0.9.8b) or release candidate (0.9.8-rc.1) the cards of a listed unit and the transport rows on them are removed, and so are
transport rows that offer it, so no deck can take it; the unit rows stay, as for the FK-3000 (nothing reachable uses them). Dev and test builds
keep them. package.py leaves the listed units' Arsenal models out of a release or RC model build, and its release check refuses either;
tools/native-models/build-sets.sh leaves them out of the release native sets.
Card names: in every build a listed unit loses a leading "TEST " or "Test " (28 Dec: also the ones without a card). Internal Names stay:
models.json, the native sets and their addresses use them.
Checks: every name on the list is a unit; at the end of the batch no unit name has DEV or TEST in it (unit_status.check_names). The list is read by
unit_status.py."""
import pacific_infantry_1230
import osama_navy_seals_1231
import k200_mortar_0101
import pacific_toys_1231
import singapore_1231
import own_rig_test_1231
import osama_df15_v2_0102
import uksf_trials_0102
import pacific_union_1230, osama_heavy_aa_0101, osama_sensor_cards_0101, osama_faction_cards_0101, osama_vulcano_0101
import roc_hook
from unit_status import DEV_ONLY, NAME_TAG, is_dev_only


def test_units(t):
    return {i for i, u in t['Units'].items() if u and is_dev_only(str(u.get('Name') or ''))}


def apply(t, g, ok, rec, version):
    U = t['Units']
    names = {u.get('Name') for u in U.values() if u} | set(pacific_union_1230.VEHICLES) | set(pacific_union_1230.LATER) | set(pacific_infantry_1230.S) | set(pacific_infantry_1230.LATER) | set(pacific_infantry_1230.LATEST) | set(pacific_union_1230.MORE) | set(osama_heavy_aa_0101.CARDS) | set(osama_sensor_cards_0101.CARDS) | osama_faction_cards_0101.NAMES | set(osama_vulcano_0101.UNITS) | set(own_rig_test_1231.ROWS) | {osama_df15_v2_0102.NAME, uksf_trials_0102.NAME} | {osama_navy_seals_1231.NAME, osama_navy_seals_1231.NAME + " HICAR"} | pacific_toys_1231.NAMES | singapore_1231.NAMES | set(k200_mortar_0101.CARDS)   # those are made after this section, and in dev builds only
    ok(not (DEV_ONLY - names), ('dev-only-units.json names a unit that does not exist', sorted(DEV_ONLY - names)[:10]))
    tests = test_units(t)
    SA, TA = t['SpecializationAvailabilitiesJson'], t['TransportAvailabilitiesJson']
    cards = sorted(i for i, r in SA.items() if r and r['UnitId'] in tests)
    renamed = []
    for i in sorted(tests):
        h = U[i].get('HUDName') or ''
        if h.startswith(('TEST ', 'Test ')):
            g.put('Units', i, {'HUDName': h[5:]}); renamed.append((i, h, U[i]['HUDName']))
    ok(not any(NAME_TAG.search(U[i].get('HUDName') or '') for i in tests), ('a dev-only unit still has DEV or TEST in its name', [(i, U[i]['HUDName']) for i in tests if NAME_TAG.search(U[i].get('HUDName') or '')][:5]))
    if roc_hook.dev_version(version):
        rec['release_content_1128'] = {'version': version, 'dev_only_units': len(tests), 'cards_kept': len(cards), 'cards_renamed': len(renamed)}
        print('DEV-ONLY UNITS kept in a dev build:', len(tests), 'units,', len(cards), 'cards;', len(renamed), 'card names without TEST')
        return
    gone = set(cards)
    trs = sorted(i for i, r in TA.items() if r and (r.get('SpecializationAvailabilityId') in gone or r.get('UnitId') in tests))
    for i in trs: g.remove('TransportAvailabilitiesJson', i)
    for i in cards: g.remove('SpecializationAvailabilitiesJson', i)
    for i in tests: g.put('Units', i, {'DisplayInArmory': False})
    # A loadout option of a shipping unit that swaps to a listed unit (Abrams X -> M1E3, Osama 28 Dec 2026) goes too; its slot keeps the unit itself and hides (SingleOptionHide.cs).
    O, M = t['OptionsJson'], t['ModificationsJson']
    swaps = sorted(i for i, o in O.items() if o and o.get('ReplaceUnitId') in tests and M[o['ModificationId']]['UnitId'] not in tests)
    ok(not any(O[i].get('IsDefault') for i in swaps), ('release/RC: the default loadout of a shipping unit is a dev-only unit', swaps))
    for i in swaps: g.remove('OptionsJson', i)
    ok(not any(r and r['UnitId'] in tests for r in SA.values()), 'release/RC: no dev-only unit has a card')
    ok(not any(r and r.get('UnitId') in tests for r in TA.values()), 'release/RC: no dev-only unit is offered as a transport')
    rec['release_content_1128'] = {'version': version, 'dev_only_units': sorted(tests), 'removed_cards': cards, 'removed_transport_rows': trs, 'removed_swap_options': swaps}
    print('DEV-ONLY UNITS out of release/RC', version, ':', len(cards), 'cards,', len(trs), 'transport rows,', len(swaps), 'loadout swaps')
