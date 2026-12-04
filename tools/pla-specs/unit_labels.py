"""NEW tag on the unit cards of the Armory and the deck builder (Osama 3 Dec 2026 19:1x PST, thread 1573561286803980289: "Can we add a tiny
new in yellow icon for new units added? Like the 2 new US planes we added last patch"; UnitLabels.cs).
A unit is new when a real specialization offers it (as a card or as a transport) and the comparison release did not offer it. The comparison
release is chosen as for the map tags (map_labels.py): the last playtest release of an earlier patch, so a tag lasts the whole patch, hotfixes
included. SINCE pins another comparison release for one patch. Specializations named Test or Editor are left out on both sides.
The offered set of each release read is recorded in UNIT_LISTS, so a release that has left the live manifest is still found there."""
import json, re, sys
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent))
import map_labels
from fa_version import key
UNIT_LISTS = map_labels.WORK / 'build-install/unit-lists.json'
RECEIPTS = map_labels.WORK / 'pla-hotfix39-worktree/releases/0.6/out/receipts'
C = 'UserData/FreedomArrow/constants/'
# 0.9.11 compares with 0.9.9, not 0.9.10, so the F-15SE, F-111F and F-35A TR3 (0.9.9b, Osama's example) are tagged in the first patch with tags.
SINCE = {(9, 11): '0.9.9'}
TABLES = {'Units': 'units.json', 'SpecializationsJson': 'specializations.json',
          'SpecializationAvailabilitiesJson': 'specialization_availabilities.json', 'TransportAvailabilitiesJson': 'transport_availabilities.json'}
TEST = re.compile(r'\b(test|editor)\b', re.I)


def tables(read, vanilla):
    """read(package path) -> bytes or None. The four tables as vanilla with the package's constants patches applied."""
    out = {}
    for field, file in TABLES.items():
        t = {int(r['Id']): r for r in json.loads((Path(vanilla) / f'{field}.json').read_text())}
        raw = read(C + file)
        for k, p in (json.loads(raw) if raw else {}).items():
            if p is None: t.pop(int(k), None); continue
            t[int(k)] = {**t.get(int(k), {}), **p, 'Id': int(k)}
        out[field] = t
    return out


def offered(read, vanilla):
    """Unit ids a real specialization offers, as a card or as a transport of a card."""
    t = tables(read, vanilla)
    real = {i for i, s in t['SpecializationsJson'].items() if not TEST.search(s.get('Name') or '')}
    cards = {i: r['UnitId'] for i, r in t['SpecializationAvailabilitiesJson'].items() if r.get('SpecializationId') in real}
    return {*cards.values(), *(r['UnitId'] for r in t['TransportAvailabilitiesJson'].values() if r.get('SpecializationAvailabilityId') in cards)}, t['Units']


def release(version, vanilla):
    """(version, offered unit ids) of the comparison release."""
    lists = json.loads(UNIT_LISTS.read_text()) if UNIT_LISTS.exists() else {}
    v = SINCE.get(map_labels.patch(version))
    if not v:
        rel = {r['version'] for r in json.loads(map_labels.MANIFEST.read_text())['releases']}
        older = [x for x in rel | set(lists) if map_labels.patch(x) < map_labels.patch(version)]
        assert older, f'no playtest release before patch {map_labels.patch(version)} in the manifest or {UNIT_LISTS}'
        v = max(older, key=key)
    if v not in lists:
        g = json.loads((RECEIPTS / f'FreedomArrow-{v}.json').read_text())['gameplay']
        z = map_labels.package(v, {'filename': g['file'], 'size': g['size'], 'sha256': g['sha256'], 'url': 'https://freedomarrow.app/gameplay/' + g['file']})
        names = set(z.namelist())
        lists[v] = sorted(offered(lambda k: z.read(k) if k in names else None, vanilla)[0])
        UNIT_LISTS.write_text(json.dumps(dict(sorted(lists.items(), key=lambda x: key(x[0]))), indent=1) + '\n')
    return v, set(lists[v])


def labels(version, read, vanilla):
    since, old = release(version, vanilla)
    now, units = offered(read, vanilla)
    new = {str(u): units[u].get('HUDName') or units[u].get('Name') for u in sorted(now - old) if u in units}
    return since, (json.dumps({'since': since, 'units': new}, indent=1, ensure_ascii=False) + '\n').encode()


if __name__ == '__main__':
    # unit_labels.py VERSION PACKAGE.bamod VANILLA_DIR: preview the tags a package would get
    import zipfile
    z = zipfile.ZipFile(sys.argv[2]); names = set(z.namelist())
    print(labels(sys.argv[1], lambda k: z.read(k) if k in names else None, sys.argv[3])[1].decode())
