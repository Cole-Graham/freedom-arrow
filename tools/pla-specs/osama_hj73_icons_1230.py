"""HJ-73 and HJ-73D: pictures of their own, and no weapon or option without a picture (Osama 30 Dec 2026 13:48 PST, Virgil's channel, with a screenshot of the white box on the ZBL-08:
"we need a icon for the malyutka on the zbl-08, we want to cover all the weapon icons").
- The buttons pointed at MALYUTKA, a picture the game does not have, so the Arsenal drew a white box: ZBL-08 (HJ-73D), ZBD-86G and ZBD-86 Recon (HJ-73), the old ZBD-05 (HJ-8E).
- The other HJ-73D buttons showed a Konkurs (VN-3, ZSL-92, ZSL-92B, Airborne 4x4) or a Javelin (ZBD-05); the weapons a Konkurs or a Fagot, the HJ-73D Team the Fagot squad.
Drawn by tools/icons-src/weapon_grid/gear_icons.py (HJ73, HJ73D, WP_HJ73D) and unit_icons.py after photos (docs/credits/weapon-icon-photos.md). Pictures only.
Runs on the final tables, just before the icon check; that check now stops on any picture name that nobody has."""
WEAPONS = {'HJ-73': ('KONKURS_VEHICAL', 'FA_PLA_HJ73'), 'HJ-73D': ('KONKURS_VEHICAL', 'FA_PLA_HJ73D')}   # vehicles, by HUD name
INFANTRY = ('PLA infantry HJ-73D', 'INF_FAGOT', 'FA_PLA_WP_HJ73D')
BUTTONS = {'FA_PLA_HJ73': 'FA_PLA_LOADOUT_HJ73', 'FA_PLA_HJ73D': 'FA_PLA_LOADOUT_HJ73D', 'HJ-8E': 'FA_PLA_LOADOUT_HJ8H'}   # the HJ-8H button shows two HJ-8 tubes, drawn after the HJ-8E photo
TEAM = (1168, 'HJ-73D Team', 'RU_FAGOT-Label', 'FA_PLA_INF_WPN_HJ73D')
BORROWED = {'MALYUTKA', 'KONKURS_VEHICAL', 'KONKURS_BTR82', 'JAVELIN'}


def apply(t, g, ok, rec):
    U, W, O = t['Units'], t['WeaponsJson'], t['OptionsJson']; out = {'weapons': {}, 'buttons': {}}
    for w in [w for w in W.values() if w and w['HUDName'] in WEAPONS and w['Name'] != INFANTRY[0]]:
        old, new = WEAPONS[w['HUDName']]; ok(w['HUDIcon'] == old, (w['HUDName'], w['Id'], 'showed', w['HUDIcon'])); g.put('WeaponsJson', w['Id'], {'HUDIcon': new}); out['weapons'][w['Id']] = new
    ok(sorted(out['weapons'].values()) == ['FA_PLA_HJ73', 'FA_PLA_HJ73D'], ('one vehicle row each', out['weapons']))
    i = [w['Id'] for w in W.values() if w and w['Name'] == INFANTRY[0]]; ok(len(i) == 1 and W[i[0]]['HUDIcon'] == INFANTRY[1], (INFANTRY[0], i)); g.put('WeaponsJson', i[0], {'HUDIcon': INFANTRY[2]}); out['weapons'][i[0]] = INFANTRY[2]
    on = {}   # turret -> button picture
    for r in t['TurretWeaponsJson'].values():
        if r and (b := BUTTONS.get(W[r['WeaponId']]['HUDIcon']) or BUTTONS.get(W[r['WeaponId']]['HUDName'])): on[r['TurretId']] = b
    for o in [o for o in O.values() if o]:
        b = {on[o[k]] for k in o if k.startswith('Turret') and k.endswith('Id') and o[k] in on}
        if b and ('HJ-73' in o['UIName'] or o['OptionPicture'] == 'MALYUTKA'):
            ok(len(b) == 1 and o['OptionPicture'] in BORROWED, (o['Id'], o['UIName'], 'showed', o['OptionPicture'])); g.put('OptionsJson', o['Id'], {'OptionPicture': b.pop()}); out['buttons'][o['Id']] = O[o['Id']]['OptionPicture']
    ok(not [o['Id'] for o in O.values() if o and (o['OptionPicture'] == 'MALYUTKA' or 'HJ-73' in o['UIName'] and not o['OptionPicture'].startswith('FA_PLA_LOADOUT_HJ73'))], 'every HJ-73 button shows the HJ-73')
    n, name, old, new = TEAM; ok((U[n]['HUDName'], U[n]['ThumbnailFileName']) == (name, old), (name, U[n]['ThumbnailFileName'])); g.put('Units', n, {'ThumbnailFileName': new}); out['team'] = n
    rec['osama_hj73_icons_1230'] = {k: v if isinstance(v, int) else {str(a): b for a, b in v.items()} for k, v in out.items()}
    return rec['osama_hj73_icons_1230']
