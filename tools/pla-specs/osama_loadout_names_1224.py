"""Loadout names of every aircraft with role loadouts: "Role (main weapon)", no quantities (Osama 24 Dec 2026 21:02 PST, thread 1573418243715113213:
"Clean up all the loadout names"; after "We don't even need the quantities" 20:45 and "Chinese names follow this too right" 20:48). China aircraft (shown and
hidden), the XQ-58A and the F-15SE; the ROC aircraft are in tools/roc/osama_loadout_names_1224.py. A second weapon is named only where two loadouts of one
aircraft would read the same. Aircraft whose pylons are picked one by one keep the vanilla pylon names ("8x AKD-9"). Wrong roles fixed: Wing Loong AKD-9 /
AKD-10 "Light CAP" -> Anti-armor (no anti-air weapon), KD-88-only "Mixed strike" -> Light / Heavy strike, Z-19 "Escort" -> Air escort. UIName only: weapons,
prices, order and icons stay. Runs last, on the final tables; check() stops the build on a role loadout with a quantity or without a weapon."""
import re
NAMES = {   # unit Name: {option Id: (old UIName, new UIName)}
    'F-15SE Silent Eagle': {
        29064: ('Heavy CAP (8x AIM-120, 2x AIM-9)', 'Heavy CAP (AIM-120)'),
        29065: ('Mixed SEAD (4x AIM-120, 4x HARM, 2x AIM-9)', 'Heavy SEAD (AGM-88, AIM-9)'),
        29066: ('SEAD (2x AIM-120, 4x HARM)', 'Heavy SEAD (AGM-88)')},
    'PLA Air Force Z-10': {
        24509: ('Fire support', 'Fire support (70 mm rocket)')},
    'PLA Catalogue J-5': {
        24628: ('Light CAP', 'Light CAP (PL-5E)'),
        24630: ('Light strike', 'Light strike (250 kg bomb)'),
        31040: ('Heavy strike (2x 500 kg bomb)', 'Heavy strike (500 kg bomb)')},
    'PLA Catalogue J-6': {
        24488: ('CAS (16x 57 mm rocket)', 'CAS (57 mm rocket)'),
        24490: ('Light strike', 'Light strike (250 kg bomb)'),
        24632: ('Light CAP', 'Light CAP (PL-5E)'),
        24633: ('CAS (2x PL-5E, 16x 57 mm rocket)', 'CAS (57 mm rocket, PL-5E)'),
        31042: ('Heavy strike (2x 500 kg bomb)', 'Heavy strike (500 kg bomb)')},
    'PLA Catalogue J-7': {
        24483: ('Light CAP', 'Light CAP (PL-8)'),
        24484: ('CAS (72x 57 mm rocket)', 'CAS (57 mm rocket)'),
        24486: ('Light strike (4x 250 kg bomb)', 'Light strike (250 kg bomb)'),
        24641: ('Light strike (2x 250 kg bomb)', 'Light strike (250 kg bomb, PL-8)'),
        24642: ('CAS (36x 57 mm rocket)', 'CAS (57 mm rocket, PL-8)'),
        31041: ('Heavy strike (2x 1000 kg bomb)', 'Heavy strike (1000 kg bomb)')},
    'PLA Catalogue Z-19': {
        24525: ('Heavy anti-armor', 'Heavy anti-armor (HJ-8)'),
        31096: ('Escort (8x TY-90, 14x FS-90A)', 'Air escort (TY-90)')},
    'PLA Catalogue Z-21': {
        24511: ('Multirole (8x AKD-10, 14x FS-70A)', 'Multirole (AKD-10, FS-70A)'),
        24512: ('Fire support', 'Fire support (70 mm rocket)'),
        24513: ('Air escort', 'Air escort (PL-10)'),
        24514: ('Multirole (8x AKD-10, 14x FS-90A)', 'Multirole (AKD-10, FS-90A)'),
        24643: ('Heavy anti-armor (8x AKD-10)', 'Heavy anti-armor (AKD-10, TY-90)'),
        24644: ('Heavy anti-armor (16x AKD-10)', 'Heavy anti-armor (AKD-10)'),
        24645: ('Long range anti-armor (8x CM-501GA)', 'Long range anti-armor (CM-501GA)')},
    'PLA FH-97A': {
        31029: ('Light CAP (4x PL-15)', 'Light CAP (PL-15)'),
        31030: ('Heavy CAP (6x PL-16)', 'Heavy CAP (PL-16)'),
        31031: ('Light strike (2x LS-6 500kg)', 'Light strike (LS-6 500kg)')},
    'PLA GJ-11': {
        24491: ('Light strike', 'Light strike (LS-6 500kg)'),
        24621: ('Anti-armor', 'Anti-armor (GB-6)'),
        24622: ('Standoff strike', 'Standoff strike (AKF-98A)'),
        29009: ('Light CAP (4x PL-15)', 'Light CAP (PL-15)'),
        29010: ('Heavy CAP (6x PL-16)', 'Heavy CAP (PL-16)')},
    'PLA H-6K': {
        31023: ('Heavy SEAD', 'Heavy SEAD (YJ-91)')},
    'PLA J-10A': {
        24438: ('Heavy strike', 'Heavy strike (250 kg bomb)'),
        24637: ('Heavy CAP', 'Heavy CAP (PL-12)'),
        24638: ('Light SEAD', 'Light SEAD (YJ-91)'),
        31081: ('Mixed strike (6x KD-88, 2x PL-10)', 'Heavy strike (KD-88)')},
    'PLA J-10C': {
        24398: ('Heavy CAP', 'Heavy CAP (PL-15)'),
        24399: ('Light strike', 'Light strike (LS-6 500kg)'),
        24400: ('Standoff strike', 'Standoff strike (AKF-98A)'),
        24401: ('Heavy strike', 'Heavy strike (250 kg bomb)'),
        24403: ('Light CAP', 'Light CAP (PL-17)'),
        24405: ('Anti-armor', 'Anti-armor (GB-6)')},
    'PLA J-10S': {
        24406: ('Light strike (4x LS-6 500kg, 2x PL-12, 2x PL-8)', 'Light strike (LS-6 500kg, PL-8)'),
        24407: ('Heavy strike', 'Heavy strike (250 kg bomb)'),
        24408: ('Light strike (4x LS-6 500kg, 2x PL-12, 2x PL-10)', 'Light strike (LS-6 500kg, PL-10)')},
    'PLA J-11B': {
        24442: ('Light CAP', 'Light CAP (PL-15)'),
        24445: ('Heavy strike', 'Heavy strike (250 kg bomb)'),
        24446: ('Light strike', 'Light strike (500 kg bomb)'),
        24448: ('Anti-armor', 'Anti-armor (GB-6)')},
    'PLA J-11BHG': {
        24427: ('Light CAP', 'Light CAP (PL-15)'),
        24430: ('Heavy strike', 'Heavy strike (250 kg bomb)'),
        24431: ('Light strike', 'Light strike (500 kg bomb)'),
        31364: ('Heavy CAP', 'Heavy CAP (PL-15)')},
    'PLA J-11D': {
        24420: ('Light CAP', 'Light CAP (PL-15)'),
        24423: ('Heavy strike', 'Heavy strike (250 kg bomb)'),
        24426: ('Heavy SEAD', 'Heavy SEAD (Kh-31P)')},
    'PLA J-15': {
        24460: ('Heavy strike', 'Heavy strike (250 kg bomb)'),
        24462: ('Standoff strike', 'Standoff strike (AKF-98A)'),
        24464: ('Anti-ship', 'Anti-ship (YJ-83K)')},
    'PLA J-15D': {
        24433: ('Light CAP', 'Light CAP (PL-15)'),
        24434: ('Light SEAD (2x YJ-91, 2x PL-15)', 'Light SEAD (YJ-91)'),
        24612: ('Heavy SEAD', 'Heavy SEAD (YJ-91)'),
        24613: ('Light SEAD (2x YJ-91, 2x PL-15, 2x PL-10)', 'Light SEAD (YJ-91, PL-10)'),
        24614: ('Heavy CAP', 'Heavy CAP (PL-12)'),
        24615: ('Anti-ship', 'Anti-ship (YJ-83K)')},
    'PLA J-16': {
        24412: ('Heavy CAP', 'Heavy CAP (PL-15)'),
        24419: ('Standoff strike', 'Standoff strike (YJ-15)')},
    'PLA J-16D': {
        24435: ('Light CAP', 'Light CAP (PL-15)'),
        24436: ('Light SEAD (2x YJ-91, 2x PL-15)', 'Light SEAD (YJ-91)'),
        24616: ('Heavy SEAD', 'Heavy SEAD (YJ-91)'),
        24617: ('Light SEAD (2x YJ-91, 2x PL-15, 2x PL-10)', 'Light SEAD (YJ-91, PL-10)'),
        24618: ('Heavy CAP', 'Heavy CAP (PL-12)'),
        24619: ('Standoff strike', 'Standoff strike (AKF-98A)')},
    'PLA J-20': {
        31004: ('Light CAP', 'Light CAP (PL-15)')},
    'PLA J-20S': {
        24592: ('Light strike (2x LS-6 500kg)', 'Light strike (LS-6 500kg, PL-15)'),
        24593: ('Light strike (4x LS-6 500kg)', 'Light strike (LS-6 500kg)'),
        24653: ('Heavy SEAD', 'Heavy SEAD (LD-8A)'),
        24654: ('Light SEAD', 'Light SEAD (LD-8A)'),
        31005: ('Heavy strike', 'Heavy strike (LS-6 250kg)'),
        31082: ('Mixed strike (4x KD-88, 2x PL-10)', 'Light strike (KD-88)')},
    'PLA J-31': {
        24600: ('Light strike (2x LS-6 500kg)', 'Light strike (LS-6 500kg, PL-15)'),
        24601: ('Light strike (4x LS-6 500kg)', 'Light strike (LS-6 500kg)'),
        24659: ('Heavy SEAD', 'Heavy SEAD (LD-8A)'),
        24660: ('Light SEAD (4x PL-15, 2x LD-8A)', 'Light SEAD (LD-8A)'),
        31083: ('Mixed strike (4x KD-88)', 'Light strike (KD-88)')},
    'PLA J-35': {
        24596: ('Light strike (2x LS-6 500kg)', 'Light strike (LS-6 500kg, PL-15)'),
        24597: ('Light strike (4x LS-6 500kg)', 'Light strike (LS-6 500kg)'),
        24656: ('Heavy SEAD', 'Heavy SEAD (LD-8A)'),
        24657: ('Light SEAD (4x PL-15, 2x LD-8A)', 'Light SEAD (LD-8A)'),
        31084: ('Mixed strike (4x KD-88)', 'Light strike (KD-88)')},
    'PLA J-36': {
        24393: ('Heavy CAP (4x PL-21, 8x PL-16)', 'Heavy CAP (PL-21)'),
        24604: ('Light strike (4x PL-16, 4x PL-17, 4x LS-6 500kg)', 'Light strike (LS-6 500kg)'),
        24606: ('Standoff strike (4x PL-16, 4x PL-17, 4x AKF-98A)', 'Standoff strike (AKF-98A)'),
        24608: ('Anti-armor', 'Anti-armor (GB-6)'),
        24664: ('Heavy SEAD (4x PL-16, 4x PL-17, 4x LD-8A)', 'Heavy SEAD (LD-8A)'),
        31028: ('Heavy strike', 'Heavy strike (LS-6 1000kg)'),
        31064: ('Mixed CAP (4x PL-17, 8x PL-16)', 'Mixed CAP (PL-17)')},
    'PLA J-8': {
        24479: ('Heavy strike (4x 1000 kg bomb)', 'Heavy strike (1000 kg bomb)'),
        24482: ('Light strike', 'Light strike (500 kg bomb)')},
    'PLA JH-7A': {
        24468: ('Heavy CAP', 'Heavy CAP (PL-11)'),
        24469: ('Standoff strike', 'Standoff strike (AKF-98A)'),
        24470: ('Light strike', 'Light strike (Kh-29T)'),
        24472: ('Anti-armor', 'Anti-armor (GB-6)'),
        24473: ('Anti-ship', 'Anti-ship (YJ-83K)')},
    'PLA MD-22': {
        31010: ('Light strike (2x LS-6 500kg)', 'Light strike (LS-6 500kg)'),
        31011: ('Light strike (4x LS-6 500kg)', 'Heavy strike (LS-6 500kg)'),
        31027: ('Heavy strike (2x LS-6 1000kg)', 'Heavy strike (LS-6 1000kg)')},
    'PLA Recon Z-19': {
        31058: ('Empty', 'Custom_Option_Empty')},
    'PLA Recon Z-21': {
        31059: ('Empty', 'Custom_Option_Empty')},
    'PLA Recon Z-9WA': {
        31057: ('Empty', 'Custom_Option_Empty')},
    'PLA SF Recon Z-19': {
        31060: ('Empty', 'Custom_Option_Empty')},
    'PLA SF Z-19': {
        24529: ('Heavy anti-armor', 'Heavy anti-armor (HJ-8)'),
        31097: ('Escort (8x TY-90, 14x FS-90A)', 'Air escort (TY-90)')},
    'PLA Su-30MKK': {
        24450: ('Heavy CAP', 'Heavy CAP (PL-12)'),
        24453: ('Heavy strike', 'Heavy strike (250 kg bomb)'),
        24455: ('Anti-ship', 'Anti-ship (Kh-31A)')},
    'PLA Wing Loong': {
        24492: ('Light CAP (AKD-10)', 'Anti-armor (AKD-10)'),
        24624: ('Light strike (AKD-10)', 'Light strike (LS-6 500kg, AKD-10)'),
        24625: ('Light strike (4x LS-6 500kg)', 'Heavy strike (LS-6 500kg)'),
        24626: ('Light CAP (AKD-9)', 'Anti-armor (AKD-9)'),
        24627: ('Light strike (2x LS-6 500kg)', 'Light strike (LS-6 500kg)')},
    'PLA Z-10': {
        24503: ('Fire support', 'Fire support (70 mm rocket)')},
    'PLA Z-10K': {
        24496: ('Fire support', 'Fire support (57 mm rocket)')},
    'PLA Z-10U': {
        31089: ('Fire support', 'Fire support (70 mm rocket)')},
    'PLA Z-19E': {
        24521: ('Heavy anti-armor', 'Heavy anti-armor (HJ-8)'),
        31095: ('Escort (8x TY-90, 14x FS-90A)', 'Air escort (TY-90)')},
    'PLA Z-9WA': {
        24543: ('Heavy anti-armor', 'Heavy anti-armor (HJ-8)'),
        24544: ('Air escort', 'Air escort (TY-90)'),
        24545: ('Fire support (72x 57 mm rocket)', 'Fire support (57 mm rocket)'),
        24647: ('Fire support (36x 57 mm rocket)', 'Fire support (57 mm rocket, TY-90)')},
    'US XQ-58A Valkyrie': {
        31262: ('Light CAP (4x AIM-120 AMRAAM)', 'Light CAP (AIM-120)'),
        31263: ('Heavy CAP (4x AIM-260 JATM)', 'Heavy CAP (AIM-260)'),
        31264: ('Light strike (2x GBU-55 LJDAM 1000lb)', 'Light strike (GBU-55)'),
        31265: ('Light strike (4x GBU-55 LJDAM 1000lb)', 'Heavy strike (GBU-55)'),
        31267: ('Light strike (2x GBU-56 LJDAM 2000lb)', 'Light strike (GBU-56)')},
}
ROLE = re.compile(r'^(Light |Heavy |Mixed |Long range |Standoff |Air |Super |Nuclear )?(CAP|SEAD|strike|anti-armor|Anti-armor|Anti-ship|CAS|Fire support|Multirole|[Ee]scort)\b', re.I)
GOOD = re.compile(r'^[A-Z][A-Za-z -]*(CAP|SEAD|CAS)?[a-z -]* \((?!.*\d+x )[^()]+\)$')


def check(t, ok):
    U, M, O = t['Units'], t['ModificationsJson'], t['OptionsJson']; seen = {}; n = 0
    for o in O.values():
        m = M.get(o['ModificationId']) if o else None; u = U.get(m['UnitId']) if m else None
        if not u or u.get('CategoryType') not in (0, 5, 6) or not o.get('UIName') or not ROLE.match(o['UIName']): continue
        n += 1; ok(GOOD.match(o['UIName']), (u['Name'], 'loadout name is "Role (main weapon)" without quantities', o['UIName']))
        key = (m['Id'], o['UIName']); ok(key not in seen, (u['Name'], 'two loadouts with one name', o['UIName'], seen.get(key), o['Id'])); seen[key] = o['Id']
    # every package of an armed European aircraft is a role loadout (Osama 25 Dec 2026: "the Euro planes don't have the loadout system like China does"); Custom_Option_: the game's own word (Empty, door guns)
    for m in M.values():
        u = U.get(m['UnitId']) if m else None
        if not u or u['CountryId'] != 5 or u['Type'] not in (8, 16) or m.get('UIName') != 'Custom_Slot_Weapon_package': continue
        for o in O.values():
            if o and o['ModificationId'] == m['Id']: ok(ROLE.match(o['UIName']) or o['UIName'].startswith('Custom_Option_'), (u['Name'], 'package without a role', o['UIName']))
    return n


def apply(t, g, ok):
    U, M, O = t['Units'], t['ModificationsJson'], t['OptionsJson']; done = 0
    for name, rows in NAMES.items():
        for i, (old, new) in rows.items():
            o = O.get(i); ok(o and U[M[o['ModificationId']]['UnitId']]['Name'] == name and o['UIName'] == old, (name, i, 'loadout before the rename', old, o and o['UIName']))
            before = {k: v for k, v in o.items() if k != 'UIName'}; g.put('OptionsJson', i, {'UIName': new})
            ok(O[i]['UIName'] == new and {k: v for k, v in O[i].items() if k != 'UIName'} == before, (name, i, 'name only')); done += 1
    return {'renamed': done, 'units': len(NAMES), 'role loadouts checked': check(t, ok)}
