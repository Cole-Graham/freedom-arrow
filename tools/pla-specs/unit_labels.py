"""NEW tag on the unit cards of the Armory and the deck builder (UnitLabels.cs).
Osama 3 Dec 2026, thread 1573561286803980289: "Basically it shows new on US and Russian units that we added from vanilla. When they click on it,
it dissappears"; "Preview units don't count"; "New factions don't need this this is to point out new units in the old factions";
"Add to the next dev build and before launching that to live make sure we confirm that it works".
NEW_UNITS is the one list. Osama picked it on 3 Dec 20:0x-20:1x PST from the US and Russian units whose ID is not in vanilla: splits and
copies of vanilla units (recon helicopters, BARS / Tigr Kornet, T-80BVM ...) and units vanilla already had (M10, M8, Sprut, PRP-5G,
Object 787) are not on it. M728 CEV removed 3 Dec 21:4x (Osama: "Cev is not a new unit by the way"); M1299 Iron Thunder removed 4 Dec 02:3x (Osama: "it's not its a split unit"); XM30 added 4 Dec 02:3x (Osama: "Xm30 isn't market new"); ZIL Karatel added 4 Dec 02:3x (Osama: "Zil karate is new"); MaxxPro MRAP added 4 Dec 03:2x (Osama: "Maxxpro too"). When a new unit is added to the US or Russia, add its ID here.
The build writes UserData/FreedomArrow/unit-labels.json and refuses an ID whose name changed or that no US or Russian card offers, as a card or as its transport.
DEV tag (Osama 3 Dec 2026 20:3x: "add a green dev icon ... units that are in the dev build but will not be shipped in any live build or is
queued to"): in a dev build, every unit a specialization offers (card or transport, any spec, any country) that the current live release does
not offer. It covers dev-only units (ROC, Preview and test specs) and units queued for the next release. Releases and RCs get no DEV list.
The live release is the manifest's "current" (map_labels.MANIFEST); its gameplay package is found locally or downloaded and checked by sha256."""
import json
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


def offered(read, vanilla):
    """Unit ids any specialization offers, as a card or as a transport of a card."""
    SA = table(read, vanilla, 'SpecializationAvailabilitiesJson', 'specialization_availabilities.json')
    TA = table(read, vanilla, 'TransportAvailabilitiesJson', 'transport_availabilities.json')
    return {r['UnitId'] for r in SA.values()} | {r['UnitId'] for r in TA.values() if r.get('SpecializationAvailabilityId') in SA}


def live_offered(vanilla):
    """(version, unit ids) of the current live release."""
    import map_labels, zipfile
    m = json.loads(map_labels.MANIFEST.read_text()); v = m['current']
    z = map_labels.package(v, next(r for r in m['releases'] if r['version'] == v)['gameplay']); names = set(z.namelist())
    return v, offered(lambda k: z.read(k) if k in names else None, vanilla)


def labels(read, vanilla, dev=False):
    """read(package path) -> bytes or None. Checks every listed unit, returns unit-labels.json (with the DEV list in a dev build)."""
    U = table(read, vanilla, 'Units', 'units.json')
    S = table(read, vanilla, 'SpecializationsJson', 'specializations.json')
    SA = table(read, vanilla, 'SpecializationAvailabilitiesJson', 'specialization_availabilities.json')
    TA = table(read, vanilla, 'TransportAvailabilitiesJson', 'transport_availabilities.json')
    old_sa = {k for k, r in SA.items() if S.get(r.get('SpecializationId'), {}).get('CountryId') in OLD_FACTIONS}
    # a card or the transport of a card (XM30 is offered only as a transport, Osama 4 Dec 02:3x)
    old = {SA[k]['UnitId'] for k in old_sa} | {r['UnitId'] for r in TA.values() if r.get('SpecializationAvailabilityId') in old_sa}
    bad = [(i, n, U.get(i, {}).get('HUDName')) for i, n in NEW_UNITS.items() if U.get(i, {}).get('HUDName') != n or i not in old]
    assert not bad, f'NEW tag list (unit_labels.py) does not match the unit tables: {bad}'
    out = {'units': {str(i): n for i, n in sorted(NEW_UNITS.items())}}
    if dev:
        live, was = live_offered(vanilla)
        out['dev_since'] = live
        out['dev'] = {str(i): U[i].get('HUDName') for i in sorted(offered(read, vanilla) - was) if i in U}
    return (json.dumps(out, indent=1, ensure_ascii=False) + '\n').encode()


if __name__ == '__main__':
    # unit_labels.py PACKAGE.bamod VANILLA_DIR [dev]: check the lists against a package
    import sys, zipfile
    z = zipfile.ZipFile(sys.argv[1]); names = set(z.namelist())
    print(labels(lambda k: z.read(k) if k in names else None, sys.argv[2], len(sys.argv) > 3).decode())
