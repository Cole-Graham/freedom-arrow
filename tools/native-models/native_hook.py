"""Native models in every dev build (Lateralus 11 Dec 2026, thread Lateralus Models: "pass" on the FANative hook, then "B": every dev build
loads its FA vehicle, aircraft and boat models natively, not only separate native.N test builds).

Inputs (outside git, kept by bin/ba-keep: this file names the folder): work/native-sets/<assets version>/
  Native/<set>/...            the Unity builds (catalog, bundles, addresses.txt) and effects.tsv / effect-sources.tsv
  native-map.json             {"built_from_assets": "0.2.162", "units": {unit Name: native address}}
  stamp.json                  {unit Name: {"entry": models.json entry, "files": {asset path: CRC32}}} of the Assets the sets were built from

What a build does (called from tools/pla-specs/package.py):
  model build   Native/ goes into Models & music (UserData/FreedomArrow/Native/...). A unit goes native only when its current models.json
                entry and every file of it are unchanged since the sets were built (stamp); a changed or new model stays on FAModels until the
                sets are rebuilt. Native units leave models.json.
  every build   units.json rows of native units name the native address; their skin-donors entries go; Mods/FANative.dll is added.
                Which units are native is read back from the paired Models & music (its models.json and Native addresses), so a gameplay
                build agrees with the Models & music it ships with.
Release and RC builds (Lateralus 12 Dec 2026 15:2x: "I will be releasing 0.9.13 publicly with the native models"; 15:3x "ROC is not in 0.9.13",
"build the release-only native set"): the same steps with work/native-sets/<version>/release/, the set built without the ROC and TEST units
(272 of 349 in 0.2.165); a release has neither, and the full set would add 8.9 GB nobody could use.
Native files are not pinned in payload-manifest.json, pla-package-manifest.json or the FAAssets manifest (as in 0.9.13-dev.6-native.1):
the game would hash 6 GB at every start, and FANative reads them through the game's own Addressables."""
import os, json, sys, zlib
from pathlib import Path
sys.path.append(str(Path(__file__).resolve().parents[1] / 'pla-specs'))   # unit_status

SETS = Path('/home/sam/tars/work/ba-dev/replicas/codex/work/native-sets')
PRE = 'UserData/FreedomArrow/Native/'
DLL_NAME = 'Mods/FANative.dll'
DLL = Path(__file__).resolve().parents[2] / 'mod/native-loader/bin/Release/net6.0/FANative.dll'
# Units that must use their vanilla ModelFileName even while an older native set still lists them (13 Dec 2026, random23333 #roc: ROC aircraft
# moved to vanilla models + MirrorSkin liveries). Without this, a unit missing from models.json stays native (model_step compares against the
# stamp's own entry when the name is absent). Remove a name here once the native sets are rebuilt without it.
VANILLA_UNITS = set(json.loads((Path(__file__).with_name('vanilla-units.json')).read_text())['units']) if Path(__file__).with_name('vanilla-units.json').is_file() else set()
SQUADS = 'UserData/FreedomArrow/constants/squad_members.json'
TURRETS = 'UserData/FreedomArrow/constants/turrets.json'
UNITS, MODELS, DONORS = 'UserData/FreedomArrow/constants/units.json', 'UserData/FAModels/models.json', 'UserData/FreedomArrow/skin-donors.json'


def newest_set(release=False, models=True):
    sets = sorted((d for d in SETS.iterdir() if d.is_dir() and (d / 'native-map.json').is_file()),
                  key=lambda d: tuple(int(x) for x in d.name.split('.')))
    # a hotfix of an old release takes the set its Models & music was made with: BA_NATIVE_SET=0.2.194
    if os.environ.get('BA_NATIVE_SET'): sets = [d for d in sets if d.name == os.environ['BA_NATIVE_SET']]
    assert sets, f'no native set in {SETS}'
    if not release: return sets[-1]
    r = sets[-1] / 'release'
    assert (r / 'native-map.json').is_file(), f'no release native set in {sets[-1]} (build one without the dev-only units)'
    # build-sets.sh works on a copy of the dev-only list on the PC; an old copy stops here (Lateralus 28 Dec 2026: one list)
    from unit_status import is_dev_only
    have = json.loads((r / 'native-map.json').read_text())['units']; bad = [n for n in have if is_dev_only(n)]
    # models=False: a gameplay pack over Models & music that are out already ships no model, data_step leaves such a unit out of its list (1.0.1: the M1E3 went dev only after the release set was made, Osama 1 Jan 2027)
    assert not (bad and models), (f'{r} has dev-only units: copy dev-only-units.json to ~/ba-native on the PC and build the release sets again', bad[:10])
    # a unit taken off the dev-only list after the release set was built would ship with its stand-in's look (Object 195, 29 Dec 2026: the T-14's)
    miss = [n for n in json.loads((sets[-1] / 'native-map.json').read_text())['units'] if n not in have and not is_dev_only(n)]
    assert not miss, (f'{r} lacks units that ship: copy dev-only-units.json to ~/ba-native on the PC and build the release sets again', miss[:10])
    return r


def _bytes(override, src, k):
    v = override.get(k)
    if v is None: return src.read(k)
    return v.read_bytes() if isinstance(v, Path) else v


def model_step(override, z, release=False):
    """Model build: put Native/ into the assets overrides and take native units out of models.json. Returns a report dict."""
    s = newest_set(release); m = json.loads((s / 'native-map.json').read_text())['units']; stamp = json.loads((s / 'stamp.json').read_text())
    mj = json.loads(_bytes(override, z, MODELS))
    def crc(p):
        v = override.get(p)
        if v is not None: return zlib.crc32(v.read_bytes() if isinstance(v, Path) else v)
        try: return z.getinfo(p).CRC
        except KeyError: return None
    native, stale = [], []
    for name in m:
        if name in VANILLA_UNITS: continue
        st = stamp.get(name)
        # A unit that went native in an earlier build has no models.json entry in that build's Models & music; a model build without the
        # stage's full models.json then compares against the stamp's own entry (only the files decide).
        ok = st is not None and mj.get(name, st['entry']) == st['entry'] and all(crc(p) == c for p, c in st['files'].items())
        (native if ok else stale).append(name)
    # Lateralus 19 Dec 2026 22:2x (thread Lateralus2, "Close these"): a native unit whose model changed since the set was built used to stay
    # in models.json and be drawn by FAModels until the next set (14 ROC units in Models & music 0.2.180). That was a way for new models to
    # ship through FAModels, so a model build now stops here until the native sets are rebuilt with the changed models.
    if stale:
        raise SystemExit(f'STOP: {len(stale)} native unit(s) have a model that changed since native set {s.name} was built: {sorted(stale)}. '
                         'They would be drawn by FAModels, which is not allowed (Lateralus 19 Dec). Rebuild the native sets with the new '
                         'models (tools/native-models/mkset.py + build-sets.sh on Vengeance, new native-sets/<version>), then build again.')
    for f in sorted((s / 'Native').rglob('*')):
        if f.is_file(): override[PRE + f.relative_to(s / 'Native').as_posix()] = f
    for name in native: mj.pop(name, None)
    # Lateralus 19 Dec 2026 21:5x: "no more new units are ever allowed to be implemented through FA Models". Every unit left in models.json
    # (= drawn by FAModels) must be on the frozen list or vanilla (a native-set unit never gets here: it is native, or the build stopped above).
    frozen = set(json.loads(Path(__file__).with_name('famodels-frozen.json').read_text())['units'])
    new = sorted(k for k, v in mj.items() if isinstance(v, dict) and k not in frozen and k not in m and k not in VANILLA_UNITS)
    if new:
        raise SystemExit(f'STOP: {len(new)} new unit(s) would load through FAModels, which is not allowed (Lateralus 19 Dec): {new}. '
                         'Build them into the native sets (tools/native-models/mkset.py + build-sets.sh) so this set lists them.')
    override[MODELS] = json.dumps(mj, ensure_ascii=False, separators=(',', ':')).encode()
    looks = paint_looks(override, z, m)   # first: paint_dev reads and rewrites the first paints
    dev = paint_dev(override, z, m, release); return {'set': s.name, 'native': len(native), 'dev units with a paint button': dev, 'loadout rows with paints': looks, 'cards with the paints of their model': paint_check(override, z, {**mj, **{n: stamp[n]['entry'] for n in native}}, m, release)}


PAINT = 'UserData/FAModels/paint'
# the paint a unit wears until the player picks one (Osama 28 Dec 2026: "Eurofighter goes to UK"; 29 Dec 03:27, Tornado: "replace it with the RAF roundels", sheet by tools/euro/tornado_raf.py)
PAINT_FIRST = {'UK Typhoon FGR4': 'British', 'UK Typhoon F2': 'British', 'UK Tornado GR4': 'British',
               'IT Typhoon T1': 'RAF', 'IT Typhoon T3': 'RAF'}   # the seller's file name; the sheet is Italian: roundels, 37th Wing


def paint_dev(override, z, native, release=False):
    """paint-schemes-dev.json (PaintSchemes.cs 0.3.67; Osama 28 Dec 2026: "unlock the paint schemes button for me for dev units"). The game greys the button out for a unit whose prefab has
    no skins, which is every native model. Dev model builds only: a dev unit that shows another unit's model (MODEL_OF) gets that unit's paints and swatches, one without extra paint an empty
    list, so its button opens with "Default" alone. A release keeps no such file."""
    from unit_status import is_dev_only
    dev = PAINT + '-schemes-dev.json'; names = set(z.namelist()) | set(override)
    if release:
        if dev in names: override[dev] = b'{}'   # PAINT_FIRST stays in paint-defaults.json: no unit of these names in a release
        return 0
    have = {}
    for k in sorted(n for n in names if n.startswith(PAINT + '-schemes') and n.endswith('.json') and n != dev): have.update(json.loads(_bytes(override, z, k)))
    out = {n: [] for n in sorted(set(native) | set(MODEL_OF)) if is_dev_only(n) and n not in have}; file = lambda n: ''.join(c if c.isalnum() else '_' for c in n)
    # the merged European cards (DEV_MODEL_OF) wear the newer model under the old name, so they get its paints too, the Bulldog also, which is no dev unit (Osama 2 Jan 2027, in the Armory: "theres no mor paints?"; Virgil V1156 A)
    shows = {**{n: b for n, b in MODEL_OF.items() if n in out and not (n in OWN_FIRST and n in native)}, **{n: b for n, b in DEV_MODEL_OF.items() if b in native and n not in have}}
    for n, (l, b) in PAINT_DEV.items():
        if n not in native: continue
        out[n] = l
        for x in ['Default', *l]:
            a, c = (f'{PAINT}/{file(q)}@{x}.png' for q in (b or n, n))
            if a in names and a != c: override[c] = _bytes(override, z, a)
    for n in shows:
        out[n] = have.get(shows[n], [])
        for s in out[n] and ['Default', *out[n]]:
            a, b = (f'{PAINT}/{file(x)}@{s}.png' for x in (shows[n], n))
            if a in names: override[b] = _bytes(override, z, a)
    override[dev] = json.dumps(out, ensure_ascii=False, indent=1).encode()
    d = PAINT + '-defaults.json'; first = json.loads(_bytes(override, z, d)) if d in names else {}
    for n, s in PAINT_FIRST.items(): assert s in out[n], (n, s, 'paint of the model it shows'); first[n] = s
    override[d] = json.dumps(first, ensure_ascii=False, indent=1).encode()
    return len(out)


# paints that lay in the package and no list showed, found by paint_check on 2 Jan 2027. They show in dev builds (Osama 21 Nov 2026: "add variants of all the units we have multiple textures for as a paint option"; Virgil V1170, 1);
# the public list gets them in the patch after he has seen them. The list of a card is the whole list; the swatches come from the unit named beside it
PAINT_DEV = {'KR KF-21EX': (['BlueTiger', 'Prototype', 'YellowTiger'], 'KF-21 Block 1'), 'PLA ZTZ-99A2': (['Plain', 'Yellow'], None)}


def same_as_default(override, z, names, stem, scheme):
    """a scheme whose battle sheets are byte for byte the default ones is the default under a second name (the ZBD-100's Dust)"""
    l = [k for k in names if k.rsplit('/', 1)[-1].startswith(stem + '_lo_static') and k.endswith(f'@{scheme}.fat')]; base = lambda k: k.rsplit('@', 1)[0] + '.fat'
    return bool(l) and all(base(k) in names and _bytes(override, z, k) == _bytes(override, z, base(k)) for k in l)


def paint_check(override, z, models, native, release=False):
    """every card shows the paints its model has: the lists of all paint-schemes*.json against the <sheet>@<scheme>.fat files of the model it wears, its own or another unit's (MODEL_OF, DEV_MODEL_OF). Stops the build: on 1 Jan 2027 four merged cards
    lost theirs without a word (Osama 2 Jan; Virgil V1156 A 3)"""
    from unit_status import is_dev_only
    names = set(z.namelist()) | set(override); listed = {}; sheets = {}
    for k in sorted((n for n in names if n.startswith(PAINT + '-schemes') and n.endswith('.json')), key=lambda k: (k != PAINT + '-schemes.json', k)): listed.update(json.loads(_bytes(override, z, k)))   # as the game reads them: an add-on file replaces the main one
    for k in names:
        f = k.rsplit('/', 1)[-1]
        if '@' in f and f.endswith('.fat') and '_static' in f: sheets.setdefault(f.split('_static')[0], set()).add(f.rsplit('@', 1)[1][:-4].removesuffix('_mask'))
    bad = {}; seen = 0; of = {**MODEL_OF, **({} if release else DEV_MODEL_OF)}
    for n in sorted(set(native) | ({x for x, b in of.items() if b in native})):
        if release and is_dev_only(n): continue
        b = n if n in native and (n in OWN_FIRST or n not in of) else of.get(n, n)
        if b not in models: continue
        want = sheets.get(models[b]['file'].split('_static')[0], set()) & set(listed.get(b) or []) if b != n else sheets.get(models[b]['file'].split('_static')[0], set())
        if want: seen += 1
        left = {x for x in want - set(listed.get(n) or []) if not same_as_default(override, z, names, models[b]['file'].split('_static')[0], x)} - (set(PAINT_DEV[n][0]) if release and n in PAINT_DEV else set())
        if left: bad[n] = sorted(left)
    if bad: raise SystemExit(f'STOP: paint sheets that no list shows (paint-schemes*.json): {bad}')
    return seen


# Card -> its loadouts with a unit row of their own (tools/pla-specs/osama_looks_1230.py). Paint is chosen by unit name, so each row gets the card's paints, first paint and swatches, and a choice counts for all rows
# of the card, as it did when they were one unit.
LOOKS = {'PLA ZTZ-99A': ['PLA ZTZ-99A JD-3 jammer', 'PLA ZTZ-99A GL-6 APS (ZTZ-99B)', 'PLA ZTZ-99A LSDW', 'PLA ZTZ-99A LSDW + GL-6 APS (ZTZ-99B)', 'PLA ZTZ-99A Full Upgrade Package (ZTZ-99B2)'],
         'PLA ZTZ-96B': ['PLA ZTZ-96B GL-6 APS (ZTZ-96B1)'], 'PLA ZTZ-100': ['PLA ZTZ-100 APS'], 'PLA Airborne Tracked Carrier': ['PLA Airborne Tracked Carrier HJ-8H']}


def paint_looks(override, z, native):
    """paint-schemes-looks.json, paint-groups-looks.json, first paints and swatches of LOOKS"""
    names = set(z.namelist()) | set(override); read = lambda k: json.loads(_bytes(override, z, k)) if k in names else {}; have, first = read(PAINT + '-schemes.json'), read(PAINT + '-defaults.json'); file = lambda n: ''.join(c if c.isalnum() else '_' for c in n); out, group = {}, {}
    for card, rows in LOOKS.items():
        if card not in native: continue
        assert have.get(card), (card, 'paints of the card'); all_ = [card, *rows]
        for r in rows:
            out[r] = have[card]
            if card in first: first[r] = first[card]
            for s in ('Default', *have[card]):
                a, b = (f'{PAINT}/{file(x)}@{s}.png' for x in (card, r))
                if a in names: override[b] = _bytes(override, z, a)
        group.update({n: [x for x in all_ if x != n] for n in all_})
    for k, d in (('-schemes-looks.json', out), ('-groups-looks.json', group), ('-defaults.json', first)): override[PAINT + k] = json.dumps(d, ensure_ascii=False, indent=1).encode()
    return len(out)


# Units without a model of their own that show another unit's native model: unit Name -> that unit's Name. No new model and no FAModels entry, the row only points at an address the
# native set already has. Spec 91 (Osama 25 Dec 2026; tools/pla-specs/euro_packages_1225.py): the Typhoon FGR4 is the
# Eurofighter (it showed the F-16), the Wildcat the Lynx (it showed the AH-1Z); the Typhoon F2 is the same aircraft. It has the F-16's pylon points, as its data has
OWN_FIRST = {'FR Rafale F5', 'UK Ajax v2', 'DE Skyranger 30 v2', 'UK Bulldog v2', 'UK FV432 Mortar', 'DE GTK Boxer v2', 'UK Stormer HVM v2', 'UK Ajax Recce', 'TEST UK Boxer MIV'}   # shows its own model once a native set has one, MODEL_OF until then
MODEL_OF = {'UK Typhoon FGR4': 'DE Eurofighter Typhoon', 'UK Wildcat HMA2': 'TEST UK Lynx AH',
            # Osama 29 Dec 2026 03:40: "BvS10VHM gets shared to all nations that use it": the British, Dutch and German cards show the French vehicle (tools/pla-specs/osama_orders_0340_1229.py)
            'UK BvS10 Viking': 'FR BvS10 VHM', 'NL BvS10 Viking': 'FR BvS10 VHM', 'DE BvS10': 'FR BvS10 VHM',
            # Osama 29 Dec 2026 03:22 to 03:27: the Tornado GR4 is back in the SAS spec on the German Tornado IDS model ("we have the german one"), in its Royal Air Force sheet (PAINT_FIRST)
            'UK Tornado GR4': 'TEST DE Tornado IDS',
            'UK Typhoon F2': 'DE Eurofighter Typhoon',
            'JP F-15SE': 'F-15SE Silent Eagle',   # Osama 31 Dec 2026 09:32 (tools/pla-specs/pacific_union_1230.py): Japan's card on our F-15SE, no markings of its own
            'IT Typhoon T1': 'DE Eurofighter Typhoon', 'IT Typhoon T3': 'DE Eurofighter Typhoon',   # Osama 30 Dec 2026 03:1x (tools/pla-specs/osama_italy_typhoon_1230.py)
            # Spec 92 (Osama 27 Dec 2026; tools/pla-specs/nlde_marines_1227.py): the Dutch Leopard 2A6MA2 is the German Leopard 2A6, the Dutch Fennek the German one
            'NL Leopard 2A6MA2': 'DE Leopard 2A6', 'NL Fennek LVB': 'TEST DE Fennek MG3',
            # Osama 28 Dec 2026 17:50 and 17:51: the Schakal RCT30 shows our Boxer CRV (both stand on the Vilkas, same turret point)
            'DE Schakal': 'DE Boxer CRV',
            # 28 Dec 2026 18:17: Rafale variants on our Rafale C (tools/pla-specs/osama_planes_1228.py)
            # the F5 has a model entry of its own from native set 0.2.193 on: the same plane in a lighter grey (Osama 28 Dec 2026 21:22); without that set it shows the Rafale C
            'FR Rafale C F3-R': 'FR Rafale C', 'FR Rafale F5': 'FR Rafale C',
            'UK Ajax Recce': 'TEST UK Ajax',   # Osama 29 Dec 2026 14:03: the recon card of the Ajax (tools/pla-specs/osama_orders_1317_1229.py)
            'UK Ajax v2': 'TEST UK Ajax',   # Osama 29 Dec 2026 14:09: card for his new Ajax model; the old Ajax until a native set has it (OWN_FIRST)
            'DE Skyranger 30 v2': 'DE Skyranger 30',   # Osama 29 Dec 2026 14:15: Germany's Skyranger card for the model of his Boxer pack; ours until a native set has it (OWN_FIRST)
            # Osama 29 Dec 2026 14:12 to 14:27: cards for the models of his British and Boxer packs; the old model until a native set has theirs (OWN_FIRST)
            'UK Bulldog v2': 'UK Bulldog', 'UK FV432 Mortar': 'UK Bulldog', 'DE GTK Boxer v2': 'DE GTK Boxer', 'UK Stormer HVM v2': 'TEST UK Stormer HVM',
            'FR Rafale B': 'FR Rafale C',   # Osama 29 Dec 2026 13:17: the nuclear Rafale (tools/pla-specs/osama_orders_1317_1229.py); no two-seat model
            # Osama 28 Dec 2026, 13:57 ("the v2,v3 takes over as the primary"; "Boxer MIV (replace the model with the GTK Boxer A2)"; tools/pla-specs/osama_units_out_1228.py): the old card keeps
            # its number and shows the newer model. These units have a model of their own in the sets up to 0.2.191; this list goes first
            'TEST FR EBRC Jaguar': 'FR EBRC Jaguar v2', 'TEST FR Crotale NG': 'FR Crotale NG v2', 'TEST FR CAESAR': 'FR CAESAR v2', 'TEST FR Tiger HAP': 'FR Tiger HAP v2', 'TEST FR Tiger HAD': 'FR Tiger HAP v2', 'TEST FR VBCI': 'FR VBCI 2',
            'TEST UK Boxer MIV': 'DE GTK Boxer', 'NL Boxer CRV': 'DE Boxer CRV',
            # Osama 28 Dec 2026 22:4x, decided by Virgil (tools/pla-specs/osama_decided_1228.py): the Dutch Cougar is our EC225, the Italian Pegaso the CAESAR
            'SG H225M': 'ROC EC225',   # Osama 31 Dec 2026 22:45 (tools/pla-specs/singapore_1231.py): Singapore's H225M is the EC225
            # Singapore's placeholder cards (Osama 31 Dec 2026 22:49 "give it all"; tools/pla-specs/singapore_1231.py): they show our vehicle named here until their own model comes
            'SG Hunter': 'TEST KR AS21 Redback', 'SG Hunter 105': 'TEST KR K21 105', 'SG Hunter AD': 'DE Skyranger 30', 'SG Bionix II': 'K21 KNIFV', 'SG Bionix 40/50': 'K200 KIFV', 'SG Terrex s5 HED': 'DE Boxer CRV', 'SG Leopard 2SG': 'DE Leopard 2A6',
            'SG Bronco 3': 'FR BvS10 VHM', 'SG Bronco 3 Mortar': 'ROC CM-22', 'SG Primus 52': 'DE PzH 2000', 'SG SLWH Pegasus': 'PLA Lynx 66 120 mm Mortar-Howitzer', 'SG SIGMA 155': 'TEST UK Archer', 'SG Jaeger 6': 'TEST CN Robot Wolf', 'KR Robot Dog': 'TEST CN Robot Wolf', 'KR KF-5E': 'ROC F-5F', 'IT Centauro Recon': 'IT Centauro', 'ROC Cheetah 105 Recon': 'ROC Cheetah 105', 'KR M110A2': 'ROC M110A2', 'JP F-2A 2D': 'F-2A', 'JP Kin-SAM SOG': 'Type 93 Kin-SAM', 'IT Centauro II Vulcano': 'IT Centauro II', 'IT Ariete Vulcano': 'IT Ariete', 'IT Centauro II Recon': 'IT Centauro II', 'UK Tracked Rapier TOTE': 'TEST UK Tracked Rapier', 'UK Scout AH.1 Recon': 'TEST UK Scout AH.1', 'FR Griffon MEPAC': 'IT Freccia AMC', 'UK BvS10 Mortar': 'FR BvS10 VHM', 'NL BvS10 Mortar': 'FR BvS10 VHM',
            'KR K200 Mortar Marines': 'KR K200 Mortar',   # one vehicle, a card in each Korean spec (tools/pla-specs/k200_mortar_0101.py)
            # Korea's toys (tools/pla-specs/pacific_toys_1231.py): without a line here they stood in 1.0.1-dev.10 as an Abrams and an F-16
            'KR K2 PIP': 'K2 Black Panther',
            'NL AS532U2 Cougar': 'ROC EC225', 'IT Pegaso': 'FR CAESAR v2',
            # Loadouts that are unit rows since 30 Dec 2026 (tools/pla-specs/osama_looks_1230.py) and look like another row of the card
            'PLA ZTZ-99A JD-3 jammer': 'PLA ZTZ-99A', 'PLA ZTZ-99A LSDW': 'PLA ZTZ-99A', 'PLA ZTZ-99A LSDW + GL-6 APS (ZTZ-99B)': 'PLA ZTZ-99A GL-6 APS (ZTZ-99B)',
            'PLA ZSL-92B HJ-73D': 'PLA ZSL-92B', 'PLA Lynx CS/VP16B QLZ-87 35 mm AGL': 'PLA Lynx CS/VP16B QJZ-89 12.7 mm',
            'IT Grifo': 'TEST UK Sky Sabre'}   # Osama 28 Dec 2026 22:02: "Grifo just copy Sky Sabre"


# One European card where there were two (Osama 1 Jan 2027, tools/pla-specs/uk_one_card_0101.py): the old unit shows the newer model. Dev builds only: these models bring turrets that turn
DEV_MODEL_OF = {'UK Bulldog': 'UK Bulldog v2', 'TEST UK Ajax': 'UK Ajax v2', 'TEST UK Stormer HVM': 'UK Stormer HVM v2', 'DE GTK Boxer': 'DE GTK Boxer v2'}


def soldier_addresses(units, squads):
    """Row number in squad_members.json -> address of its native body, for every man of the Euro squads (soldiers.json)."""
    c = json.loads(Path(__file__).with_name('soldiers.json').read_text()); name = {str(k): r.get('Name') or '' for k, r in units.items() if isinstance(r, dict)}; out = {}
    for k, r in squads.items():
        n = name.get(str(r.get('UnitId')), '') if isinstance(r, dict) else ''
        paint = c['squad'].get(n) or next((v for p, v in c['prefix'].items() if n.startswith(p)), None)
        if paint: out[k] = f"FA/INF/{c['body'].get(r['ModelFileName'], c['body']['*'])}_v{paint}"
    return out


def data_step(override, z, assets, release=False):
    """Every dev build: native units in units.json and skin-donors.json, plus FANative.dll. assets: the Models & music the build pairs with
    (zip or view with .read/.namelist), before this build's asset overrides."""
    from unit_status import is_dev_only
    s = newest_set(release, models=False); m = {n: a for n, a in json.loads((s / 'native-map.json').read_text())['units'].items() if not (release and is_dev_only(n))}
    def asset(k):
        v = override.get(k)
        if v is not None: return v.read_bytes() if isinstance(v, Path) else v
        return assets.read(k) if k in assets.namelist() else None
    names = set(override) | set(assets.namelist())
    # a release made over a dev package: model_step has put the release set into override, and package.py drops the dev set's other files. Only what stays counts, or the Euro squads name
    # the dev set's soldiers (FA/INF) and nobody would see them (1.0.1-rc.1, 1 Jan 2027)
    if release and any(n.startswith(PRE) and n.endswith('/addresses.txt') for n in override): names -= {n for n in names if n.startswith(PRE) and n not in override}
    have = set()
    for n in names:
        if n.startswith(PRE) and n.endswith('/addresses.txt'):
            have |= {l.strip() for l in asset(n).decode().splitlines() if l.strip()}
    mj = json.loads(asset(MODELS))
    native = {name: a for name, a in m.items() if a in have and name not in mj and name not in VANILLA_UNITS}
    native.update({name: native[of] for name, of in MODEL_OF.items() if of in native and not (name in OWN_FIRST and name in native)})
    if not release: native.update({name: native[of] for name, of in DEV_MODEL_OF.items() if of in native})
    units = json.loads(_bytes(override, z, UNITS)); donors = json.loads(_bytes(override, z, DONORS)); rows = 0
    for k, r in units.items():
        if isinstance(r, dict) and r.get('Name') in native:
            r['ModelFileName'] = native[r['Name']]; rows += 1
            if isinstance(donors.get('units'), dict): donors['units'].pop(k, None)
    # Turret prefabs of our own (parts.json; rows 'UKP <tag>' of tools/pla-specs/uk_packs_1229.py): the row names our prefab once the paired Models & music has it, the base game's until then.
    guns = json.loads(_bytes(override, z, TURRETS)); own = 0
    for r in guns.values():
        n = (r.get('Name') or '') if isinstance(r, dict) else ''
        at = next((x for x in (f'FA/{s}/t_{n[4:].strip()}' for s in ('USRU2', 'USRU', 'UKV', 'KRV')) if x in have), None) if n.startswith('UKP ') else None
        if at: r['ModelFileName'] = at; own += 1
    override[TURRETS] = json.dumps(guns, ensure_ascii=False, separators=(',', ':')).encode()
    override[UNITS] = json.dumps(units, ensure_ascii=False, separators=(',', ':')).encode()
    override[DONORS] = json.dumps(donors, ensure_ascii=False, separators=(',', ':')).encode()
    # Native soldiers: only when the paired Models & music has the INF set (dev sets only), and then every body the squads name must be in it.
    men = 0
    if any(x.startswith('FA/INF/') for x in have):
        squads = json.loads(_bytes(override, z, SQUADS)); to = soldier_addresses(units, squads); miss = sorted(set(to.values()) - have)
        assert to and not miss, f'Euro squads name bodies the INF set does not have: {miss}'
        for k, x in to.items(): squads[k]['ModelFileName'] = x
        override[SQUADS] = json.dumps(squads, ensure_ascii=False, separators=(',', ':')).encode(); men = len(to)
    if not release: override[PRE + "measure.txt"] = b'dev build: FANative writes what new models cost (Measure.cs)\n'
    assert DLL.is_file(), f'{DLL} missing: build mod/native-loader (dotnet build -c Release -p:GameDir=...) before packaging'
    override[DLL_NAME] = DLL.read_bytes()
    return {'native_units': len(native), 'unit_rows': rows, 'own_turrets': own, 'native_soldiers': men, 'addresses_in_assets': len(have)}
