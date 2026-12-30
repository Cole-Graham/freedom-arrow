"""21 China unit cards in focolate's style (Osama 27 Dec 2026 19:57 PST, Virgil's channel: "This is how focalate made the other unit cards let's make them for the units
with wrong cards", "It's more like there are many images that are not his in our game right now"). They replace nine photos of Russian and American vehicles, eleven daytime or
top-down pictures and one card borrowed from the ZBL-191. Made from our own models by tools/cards (README there); pictures FA_FOC_<unit id>-Portrait.jpg, the
prefix CardIcons.cs loads on demand. check(): no China card shows a base-game vehicle's photo, except the three Shaanxi trucks, whose model is the base game's too."""
import os
ICONS = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'mod', 'source', 'runtime-qa', 'icons')
CARDS = {1309: 'ZTZ-98', 948: 'ZTZ-99G', 6000: 'HQ-22', 6024: 'PHZ-11', 1063: 'ZBD-86G', 1232: 'ZSL-92', 6011: 'ZSD-251', 6008: 'HQ-13 SHORAD', 6006: 'ZSD-05 HJ-10',
         6007: 'ZZC-05', 1420: 'ZZC-06', 1407: 'ZZC-07', 6010: 'VU-T10', 1410: 'ZRZ-100', 1413: 'ZBD-05', 1412: 'ZSD-05', 1403: 'ZSL-191', 1411: 'ZTD-05', 1402: 'VN-3',
         6023: 'ZBL-191 HJ-10', 944: 'J-50'}
NO_MODEL = {1235: 'US_HEMTT', 1247: 'US_HEMTT', 1269: 'US_LMTV'}
CHINA = 4
LABELS = {1232: 'FA_PLA_VEH_ZSL92MG', 911: 'FA_PLA_VEH_HQ9B', 1273: 'FA_PLA_VEH_HHQ10'}   # white unit icons from our own models: the ZSL-92 still had the BTR-82's (Osama 29 Dec 2026 22:10); the HQ-9B the S-400's; the HHQ-10 the C-RAM's (Osama 30 Dec 2026 14:00)
# loadout options that change the model change the icon too ("there's variants too please make sure the variants get the right icon", Osama 22:16): option Name -> icon
VARIANTS = {'MainTurret ZSL-92 ZSL-92B': 'FA_PLA_VEH_ZSL92AC', 'MainTurret ZSL-92 ZSL-92B HJ-73D': 'FA_PLA_VEH_ZSL92AC',
            'PLA ZTZ-99A GL-6 APS (ZTZ-99B)': 'FA_PLA_VEH_ZTZ99B', 'PLA ZTZ-99A LSDW + GL-6 APS (ZTZ-99B)': 'FA_PLA_VEH_ZTZ99B', 'PLA ZTZ-99A Full Upgrade Package (ZTZ-99B2)': 'FA_PLA_VEH_ZTZ99B2',
            'PLA ZTZ-96B GL-6 APS (ZTZ-96B1)': 'FA_PLA_VEH_ZTZ96B1', 'PLA HQ-9 8x HQ-9C': 'FA_PLA_VEH_HQ9C', 'MainTurret Airborne Tracked Carrier HJ-8H': 'FA_PLA_VEH_ZSD251HJ',
            'PLA Lynx CS/VP16B QJZ-89 12.7 mm': 'FA_PLA_VEH_LYNXGUN', 'PLA Lynx CS/VP16B QLZ-87 35 mm AGL': 'FA_PLA_VEH_LYNXGUN'}


def apply(t, g, ok, rec):
    U = t['Units']; old = {}
    for i, name in CARDS.items():
        addr = f'FA_FOC_{i}-Portrait'
        ok(U[i]['HUDName'].strip() == name, (i, name, U[i]['HUDName']))
        ok(all(os.path.isfile(os.path.join(ICONS, addr + e)) for e in ('.jpg', '.mask.png')), (addr, 'picture and cut-out in runtime-qa/icons'))
        old[name] = U[i]['PortraitFileName']; g.put('Units', i, {'PortraitFileName': addr})
    for icon in {*LABELS.values(), *VARIANTS.values()}:
        ok(all(os.path.isfile(os.path.join(ICONS, icon + e)) for e in ('.png', '_OUTLINE.png')), (icon, 'in runtime-qa/icons'))
    for name, icon in VARIANTS.items():
        mine = [o['Id'] for o in t['OptionsJson'].values() if o and o['Name'] == name]
        ok(mine, (name, 'the loadout option exists'))   # more than one: a copy of the card has it too (dev-only units)
        for o in mine: g.put('OptionsJson', o, {'ThumbnailOverride': icon})
    for i, icon in LABELS.items():
        g.put('Units', i, {'ThumbnailFileName': icon})
    rec['osama_cards_1227'] = {'cards': len(CARDS), 'before': old, 'labels': LABELS, 'variants': VARIANTS}
    return rec['osama_cards_1227']


def check(t, ok):
    U, SA = t['Units'], t['SpecializationAvailabilitiesJson']
    specs = {i for i, s in t['SpecializationsJson'].items() if s and s['CountryId'] == CHINA and not (s['UIName'] or '').startswith('Test')}   # not the test specs of dev builds
    rows = {r['Id']: r['UnitId'] for r in SA.values() if r and r['SpecializationId'] in specs}
    cards = set(rows.values()) | {r['UnitId'] for r in t['TransportAvailabilitiesJson'].values() if r and r['SpecializationAvailabilityId'] in rows}
    mine = [i for i in cards if U[i]['CountryId'] == CHINA]
    bad = sorted((U[i]['HUDName'], U[i]['PortraitFileName']) for i in mine if not (U[i]['PortraitFileName'] or '').startswith('FA_') and U[i]['ModelFileName'] != NO_MODEL.get(i))
    ok(not bad, ('China card with a base-game photo', bad))
    return len(mine)
