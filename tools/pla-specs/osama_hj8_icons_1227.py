"""HJ-8E and HJ-8H: pictures of their own (Osama 27 Dec 2026 23:02 PST, Virgil's channel: "we need to make HJ-8E and HJ-8H proper icons for the units and weapons"). They stood in as Konkurs
and Kornet (his stopgap of 23 Nov for the HJ-8H Team, hj_teams_1123.py). Drawn by tools/icons-src/make_hj8.py. Pictures only.
- HJ-8E Team (1152): squad icon FA_PLA_INF_WPN_HJ8E, weapon FA_PLA_WP_HJ8E (the row is shared with the hidden HJ-8E squads).
- HJ-8H Team (1221): squad icon FA_PLA_INF_WPN_HJ8H, weapon FA_PLA_WP_HJ8H.
- HJ-8H of the Lynx IFV and the ZSD-251: FA_PLA_HJ8H, and FA_PLA_LOADOUT_HJ8H on the ZSD-251's "+ 4x HJ-8H".
Not touched: the HJ-8 of the helicopters (a pylon picture of the game) and the vehicles without a card."""
TEAMS = {1152: ('HJ-8E Team', 'RU_KONKURS-Label', 'FA_PLA_INF_WPN_HJ8E'), 1221: ('HJ-8H Team', 'RU_KORNET-Label', 'FA_PLA_INF_WPN_HJ8H')}
WEAPONS = {'PLA infantry HJ-8E': ('INF_KONKURS', 'FA_PLA_WP_HJ8E'), 'PLA Marine HJ-8H': ('INF_KORNET', 'FA_PLA_WP_HJ8H'), 'PLA Lynx Rapid-Fire Gun HJ-8H': ('KONKURS_VEHICAL', 'FA_PLA_HJ8H')}
BUTTON = ('+ 4x HJ-8H', 'KONKURS_VEHICAL', 'FA_PLA_LOADOUT_HJ8H')


def apply(t, g, ok, rec):
    U, W, O = t['Units'], t['WeaponsJson'], t['OptionsJson']; carded = {r['UnitId'] for r in t['SpecializationAvailabilitiesJson'].values() if r}; out = {}
    for i, (name, old, new) in TEAMS.items():
        ok((U[i]['HUDName'], U[i]['ThumbnailFileName']) == (name, old) and i in carded, (name, 'on a card with', old, U[i]['ThumbnailFileName']))
        g.put('Units', i, {'ThumbnailFileName': new}); out[name] = i
    for name, (old, new) in WEAPONS.items():
        ids = [w['Id'] for w in W.values() if w and w['Name'] == name]; ok(len(ids) == 1 and W[ids[0]]['HUDIcon'] == old, (name, 'one row with', old, ids))
        g.put('WeaponsJson', ids[0], {'HUDIcon': new}); out[name] = ids[0]
    ids = [o['Id'] for o in O.values() if o and o['UIName'] == BUTTON[0]]; ok(len(ids) == 1 and O[ids[0]]['OptionPicture'] == BUTTON[1], (BUTTON[0], ids)); g.put('OptionsJson', ids[0], {'OptionPicture': BUTTON[2]}); out['button'] = ids[0]
    mine = {v[1] for v in WEAPONS.values()}
    ok(all(W[r['WeaponId']]['HUDIcon'] in mine for r in t['WeaponAmmunitionsJson'].values() if r and r['UnitId'] in carded and W[r['WeaponId']]['HUDName'] in ('HJ-8E', 'HJ-8H')), 'every HJ-8E and HJ-8H on a card has its own picture')
    rec['osama_hj8_icons_1227'] = out
    return out
