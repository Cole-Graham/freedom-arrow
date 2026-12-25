"""ROC aircraft loadout names in the China scheme (Osama 24 Dec 2026 20:38 PST, thread 1573418243715113213: "proof read the Roc aircraft loadout so
they're consistent with China's naming scheme"). China: "Role (main weapon)", only the first word with a capital, roles Light / Heavy CAP, CAS,
Light / Heavy / Standoff strike, Heavy SEAD, Anti-armor; self-defence missiles and drop tanks are not in the name. No quantities (Osama 20:45 PST:
"We don't even need the quantities"); the F-16V and Mirage 2000-5 have three loads of one missile, so they read Light CAP / CAP / Heavy CAP. The old names listed every store ("Heavy CAP: 2x AIM-9, 4x AIM-120, 2x Drop Tank"). UIName only: stores, prices and order stay.
Runs last in the ROC scope."""
import re
QTY = re.compile(r'\(.*\d+x ')   # a quantity inside the brackets
NAMES = {   # unit Name: {old UIName: new UIName}
    'ROC MQ-9B': {
        'Unarmed': 'Custom_Option_Empty',   # the game's own translated "Empty", as on the China and other ROC cards
        'Light Strike: 8x AGM-114K': 'Light strike (AGM-114K)',
        'Strike: 4x GBU-54 LJDAM': 'Light strike (GBU-54)'},
    'ROC F-CK-1': {
        'CAP: 2x TC-1, 4x TC-2C, 2x Drop Tank': 'Heavy CAP (TC-2C)',
        'Super Air Superiority: 2x TC-1, 4x TC-3, 2x Drop Tank': 'Heavy CAP (TC-3)'},
    'ROC F-CK-1 A MLU': {
        'CAP: 4x TC-1, 2x TC-2C': 'Heavy CAP (TC-2C)',
        'SEAD: 2x TC-1, 6x TC-2A': 'Heavy SEAD (TC-2A)',
        'Standoff Strike: 2x TC-1, 2x Wan Chien, 4x TC-2A': 'Standoff strike (Wan Chien)',
        'CAS: 2x TC-1, 2x Qingyun FAE': 'Light strike (Qingyun FAE)'},   # China: CAS = rockets, bombs = strike
    'ROC F-5F': {
        'Light CAP: 4x AIM-9': 'Light CAP (AIM-9)',
        'Heavy CAP: 4x TC-1, 2x Drop Tank': 'Heavy CAP (TC-1)',
        'Light Strike: 2x AIM-9, 4x BLU-1': 'Light strike (BLU-1)',
        'CAS: 2x AIM-9, 76x Hydra 70mm': 'CAS (70 mm rocket)',
        'Anti Armor: 2x AIM-9, 4x AGM-65': 'Anti-armor (AGM-65)',
        'Strike: 2x AIM-9, 4x Mk82 Snakeye': 'Light strike (Mk82 Snakeye)'},
    'ROC F-16V': {
        'Light CAP: 2x AIM-9, 2x AIM-120': 'Light CAP (AIM-120)',
        'Heavy CAP: 2x AIM-9, 4x AIM-120, 2x Drop Tank': 'CAP (AIM-120)',
        'Super Air Superiority: 2x AIM-9, 8x AIM-120, 2x Drop Tank': 'Heavy CAP (AIM-120)',
        'Light Strike: 2x AIM-9, 8x GBU-54': 'Light strike (GBU-54)',
        'Heavy Strike: 2x AIM-9, 4x GBU-56': 'Heavy strike (GBU-56)',
        'Anti Armor: 2x AIM-9, 4x AGM-154': 'Anti-armor (AGM-154)',
        'Heavy Anti Armor: 2x AIM-9, 6x AGM-65': 'Anti-armor (AGM-65)',
        'Missile Strike: 2x AIM-9, 4x AGM-84K': 'Standoff strike (AGM-84K)'},
    'ROC F-16A': {
        'Light CAP: 6x AIM-9': 'Light CAP (AIM-9)',
        'Heavy CAP: 4x AIM-9, 2x AIM-7, 2x Drop Tank': 'Heavy CAP (AIM-7)',
        'Low Altitude Strike: 2x AIM-9, 12x Mk82 Snakeye': 'Heavy strike (Mk82 Snakeye)',
        'Heavy Strike: 2x AIM-9, 4x Mk84': 'Heavy strike (Mk84)',
        'Anti Armor: 2x AIM-9, 10x CBU-78': 'Anti-armor (CBU-78)',
        'Heavy Anti Armor: 2x AIM-9, 6x AGM-65': 'Anti-armor (AGM-65)'},
    'ROC Mirage 2000-5': {
        'Light CAP: 2x Magic II, 2x MICA EM': 'Light CAP (MICA EM)',
        'CAP: 2x Magic II, 4x MICA EM': 'CAP (MICA EM)',
        'Heavy CAP: 2x Magic II, 6x MICA EM': 'Heavy CAP (MICA EM)'}}


def apply(t, g, ok, rec):
    U, M, O = t['Units'], t['ModificationsJson'], t['OptionsJson']; out = {}
    for name, names in NAMES.items():
        (u,) = [i for i, x in U.items() if x and x.get('Name') == name]
        mods = {m['Id'] for m in M.values() if m and m['UnitId'] == u}
        rows = {o['Id']: o for o in O.values() if o and o['ModificationId'] in mods}
        for old, new in names.items():
            hit = [i for i, o in rows.items() if o['UIName'] == old]
            ok(len(hit) == 1, (name, 'one loadout named', old, hit))
            before = {k: v for k, v in rows[hit[0]].items() if k != 'UIName'}
            g.put('OptionsJson', hit[0], {'UIName': new})
            ok(O[hit[0]]['UIName'] == new and {k: v for k, v in O[hit[0]].items() if k != 'UIName'} == before, (name, 'name only', new))
        # no loadout list of this aircraft keeps the old scheme, and no two loadouts of one list share a name
        for m in mods:
            left = [O[i]['UIName'] for i in rows if O[i]['ModificationId'] == m]
            ok(len(set(left)) == len(left) and not [n for n in left if n and (': ' in n or QTY.search(n))], (name, 'loadout names', left))
        out[U[u]['HUDName']] = len(names)
    # every ROC aircraft (helicopters, planes, drones) follows the scheme
    air = {i for i, x in U.items() if x and str(x.get('Name')).startswith('ROC ') and (x['CategoryType'] in (5, 6) or x['Role'] == 100)}
    bad = [(U[M[o['ModificationId']]['UnitId']]['Name'], o['UIName']) for o in O.values() if o and o.get('UIName') and M.get(o['ModificationId']) and M[o['ModificationId']]['UnitId'] in air and ': ' in o['UIName']]
    ok(not bad, ('ROC aircraft loadout names in the old scheme', bad))
    rec['roc']['osama_loadout_names_1224'] = NAMES
    return out
