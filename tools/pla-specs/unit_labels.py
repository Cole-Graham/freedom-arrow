"""NEW tag on the unit cards of the Armory and the deck builder (UnitLabels.cs).
Osama 3 Dec 2026, thread 1573561286803980289: "Basically it shows new on US and Russian units that we added from vanilla. When they click on it,
it dissappears"; "Preview units don't count"; "New factions don't need this this is to point out new units in the old factions";
"Add to the next dev build and before launching that to live make sure we confirm that it works".
Every new unit gets the tag by itself since 1.0.0 (Lateralus 29 Dec 2026 10:43, thread 1572962048705429598: "New units should ALWAYS have the NEW tag on it"): a unit a
finished specialization offers now (card, transport or loadout) that the last release before this major version (1.0, 1.1, ...) did not offer. That release is in released-units.json;
the first build of the next major version stops until it is written again (last lines of this file), and with it the tags of this version go. Not: dev-only units, "(Preview)"
specializations, and nations that release did not have (Osama 3 Dec: "New factions don't need this").
NEW_UNITS is the list kept by hand, for the units added before 1.0. Osama picked it on 3 Dec 20:0x-20:1x PST from the US and Russian units whose ID is not in vanilla: splits and
copies of vanilla units (recon helicopters, BARS / Tigr Kornet, T-80BVM ...) and units vanilla already had (M10, M8, Sprut, PRP-5G,
Object 787) are not on it. M728 CEV removed 3 Dec 21:4x (Osama: "Cev is not a new unit by the way"); M1299 Iron Thunder removed 4 Dec 02:3x (Osama: "it's not its a split unit"); XM30 added 4 Dec 02:3x (Osama: "Xm30 isn't market new"); ZIL Karatel added 4 Dec 02:3x (Osama: "Zil karate is new"); MaxxPro MRAP added 4 Dec 03:2x (Osama: "Maxxpro too"). When a new unit is added to the US or Russia, add its ID here.
The build writes UserData/FreedomArrow/unit-labels.json and refuses an ID whose name changed or that no US or Russian card offers, as a card or as its transport.
DEV, PREVIEW and TEST tags (Lateralus 28 Dec 2026, thread 1577770382537134193): unit_status.py says which units, in every build. Until then DEV was "in this dev build but not
offered by the live release" (Osama 3 Dec). hide_in_editor: true in a release or RC, whose scenario editor does not list DEV and TEST units."""
import json
from pathlib import Path
import unit_status
BEFORE = Path(__file__).with_name('released-units.json')
NEW_UNITS = {
    # USA
    964: 'Abrams X', 965: 'B-21 Raider', 742: 'EA-18G Growler', 6027: 'F-111F Aardvark', 6026: 'F-15SE Silent Eagle',
    981: 'F-21 Super Tomcat', 741: 'F-35C', 1305: 'LRHW Dark Eagle', 1430: 'MaxxPro MRAP',
    984: 'MGM-166 LOSAT', 969: 'X-47B', 1307: 'XQ-58A Valkyrie', 982: 'YF-23 Black Widow II', 983: 'XM30',
    # Russia
    985: 'Object 640 Black Eagle', 980: 'Su-47 Berkut', 970: 'Su-57D', 950: 'Su-75 Checkmate', 973: 'ZIL Karatel Punisher',
}
C = 'UserData/FreedomArrow/constants/'
OLD_FACTIONS = (1, 2)   # CountriesJson: 1 Russia, 2 USA


def table(read, vanilla, field, file):
    t = {int(r['Id']): r for r in json.loads(open(f'{vanilla}/{field}.json', encoding='utf-8').read())}
    for k, p in (json.loads(read(C + file) or b'{}')).items():
        if p is None: t.pop(int(k), None); continue
        t[int(k)] = {**t.get(int(k), {}), **p, 'Id': int(k)}
    return t


def offered(t, countries=None):
    """Units the finished specializations offer (no preview), of these nations only when given; and the nations."""
    s = {i: r['CountryId'] for i, r in t['SpecializationsJson'].items() if r and r.get('ShowInHangar') and '(Preview)' not in str(r.get('UIName') or '')}
    return unit_status.used(t, {i for i, c in s.items() if countries is None or c in countries}), sorted(set(s.values()))


def new_units(t, version, dev_units):
    b = json.loads(BEFORE.read_text(encoding='utf-8')); major = '.'.join(version.split('-')[0].split('.')[:2])
    assert b['for'] == major, (f"released-units.json is for {b['for']}, this is {version}: write it again from the last {b['for']} release: unit_labels.py before PACKAGE.bamod VANILLA_DIR {major}")
    return offered(t, b['countries'])[0] - set(b['units']) - dev_units


def tables(read, vanilla):
    return {f: table(read, vanilla, f, n) for f, n in (('Units', 'units.json'), ('SpecializationsJson', 'specializations.json'), ('SpecializationAvailabilitiesJson', 'specialization_availabilities.json'),
            ('TransportAvailabilitiesJson', 'transport_availabilities.json'), ('OptionsJson', 'options.json'), ('ModificationsJson', 'modifications.json'))}


def labels(read, vanilla, version, dev=False):
    """read(package path) -> bytes or None. Checks every listed unit, returns unit-labels.json. dev: a dev build."""
    t = tables(read, vanilla); U, S, SA, TA = (t[k] for k in ('Units', 'SpecializationsJson', 'SpecializationAvailabilitiesJson', 'TransportAvailabilitiesJson'))
    old_sa = {k for k, r in SA.items() if S.get(r.get('SpecializationId'), {}).get('CountryId') in OLD_FACTIONS}
    # a card or the transport of a card (XM30 is offered only as a transport, Osama 4 Dec 02:3x)
    old = {SA[k]['UnitId'] for k in old_sa} | {r['UnitId'] for r in TA.values() if r.get('SpecializationAvailabilityId') in old_sa}
    bad = [(i, n, U.get(i, {}).get('HUDName')) for i, n in NEW_UNITS.items() if U.get(i, {}).get('HUDName') != n or i not in old]
    assert not bad, f'NEW tag list (unit_labels.py) does not match the unit tables: {bad}'
    game = {int(r['Id']) for r in json.loads(open(f'{vanilla}/Units.json', encoding='utf-8').read())}
    kinds = unit_status.status(t, game); new = set(NEW_UNITS) | new_units(t, version, kinds['dev'])
    out = {'units': {str(i): U[i]['HUDName'] for i in sorted(new)}}
    for tag, ids in kinds.items(): out[tag] = {str(i): U[i].get('HUDName') for i in sorted(ids)}
    out['hide_in_editor'] = not dev
    return (json.dumps(out, indent=1, ensure_ascii=False) + '\n').encode()


if __name__ == '__main__':
    # unit_labels.py PACKAGE.bamod VANILLA_DIR VERSION: check the lists against a package
    # unit_labels.py before PACKAGE.bamod VANILLA_DIR MAJOR: write released-units.json at the first build of a new major version (MAJOR 1.1: PACKAGE = the last 1.0 release)
    import sys, zipfile
    a = sys.argv[1:]; before = a[0] == 'before'; a = a[before:]
    z = zipfile.ZipFile(a[0]); names = set(z.namelist()); read = lambda k: z.read(k) if k in names else None
    if before:
        u, c = offered(tables(read, a[1])); v = json.loads(z.read('mod.json'))['version']; assert '-' not in v, (v, 'is not a release')
        BEFORE.write_text(json.dumps({'_about': 'What the last release before this major version offered; NEW tag, unit_labels.py. Written by its command, not by hand.', 'release': v, 'for': a[2], 'countries': c, 'units': sorted(u)}) + '\n')
        print(v, len(u), 'units, nations', c)
    else: print(labels(read, a[1], a[2], '-dev.' in a[2]).decode())
