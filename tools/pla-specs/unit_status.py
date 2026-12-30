"""Which units are DEV, PREVIEW or TEST: the one place that says it (Lateralus 28 Dec 2026, thread 1577770382537134193: "change it to be reliant on an
internal list as a single source of truth that the tags and build scripts also rely on"). dev-only-units.json is the only list kept by hand.
- dev:     on dev-only-units.json. Dev builds only. Green tag.
- test:    one of our units that no visible spec uses: not as a card, not as the transport of a card, not as a loadout of either. Yellow tag. Wins over dev.
           The game's own units stay without a tag ("Leave them untagged": civilians, dummies, parked planes for scenarios).
- preview: used only by a "(Preview)" spec and not on the list. Ships in releases ("preview units do go out in release builds"). Green tag.
In a release the cards of dev units are gone, so there they count as test; both are hidden the same way.
dev and test units are not in the unit list of the scenario editor in a release (UnitLabels.cs, EditorUnits.cs)."""
import json, re
from pathlib import Path

TESTING = 7   # the nation of the hidden units in dev builds (testing_nation_1230.py): its units are still test units
LIST = Path(__file__).with_name('dev-only-units.json')
_d = json.loads(LIST.read_text(encoding='utf-8'))
DEV_ONLY = frozenset(_d['units'])
DEV_STARTS = tuple(_d['name_starts'])
NAME_TAG = re.compile(r'\bDEV\b|\bTEST\b|\bTest\b')   # words a card name must not have: the tag says it


def is_dev_only(name):
    """name: a unit's internal Name (= its models.json key)."""
    return name in DEV_ONLY or name.startswith(DEV_STARTS)


def used(t, specs):
    """Units a set of specs uses: cards, transports of cards, loadout swaps of both."""
    SA, TA, O, M = (t[k] for k in ('SpecializationAvailabilitiesJson', 'TransportAvailabilitiesJson', 'OptionsJson', 'ModificationsJson'))
    cards = {i for i, r in SA.items() if r and r['SpecializationId'] in specs}
    out = {SA[i]['UnitId'] for i in cards} | {r['UnitId'] for r in TA.values() if r and r.get('SpecializationAvailabilityId') in cards}
    swaps = [(M[o['ModificationId']]['UnitId'], o['ReplaceUnitId']) for o in O.values() if o and o.get('ReplaceUnitId') and M.get(o['ModificationId'])]
    while True:
        new = {b for a, b in swaps if a in out and b not in out}
        if not new: return out
        out |= new


def status(t, vanilla_units):
    """{'dev': ids, 'test': ids, 'preview': ids} from the final tables; no unit is in two."""
    U, S = t['Units'], t['SpecializationsJson']
    shown = {i for i, s in S.items() if s and s.get('ShowInHangar') and s.get('CountryId') != TESTING}
    preview = {i for i in shown if '(Preview)' in str(S[i].get('UIName') or '')}
    every, finished = used(t, shown), used(t, shown - preview)
    ours = {i for i, u in U.items() if u and i not in vanilla_units}
    test = ours - every
    dev = {i for i, u in U.items() if u and is_dev_only(str(u.get('Name') or ''))} - test
    return {'dev': dev, 'test': test, 'preview': (every - finished) - dev - test}


def check_names(t, ok):
    """No DEV, TEST or Test in a card name, whoever adds the unit."""
    bad = sorted((i, u['HUDName']) for i, u in t['Units'].items() if u and NAME_TAG.search(str(u.get('HUDName') or '')))
    ok(not bad, ('a unit name has DEV or TEST in it: take it out, the tag shows it (dev-only-units.json)', bad[:10]))
    return len(t['Units'])
