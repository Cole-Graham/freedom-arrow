"""Brimstone 3 gets its own picture (Lateralus 28 Dec 2026, thread Lateralus UI: "3. Yes", then "don't put the brimstone on a rack"). It borrowed the HJ-10 and the Javelin
(Wolfram) and the Maverick (planes). One missile, as the game's own plane missiles. Drawn by tools/icons-src/weapon_grid/gear_icons.py.
The Apache keeps the game's HELLFIRE_X4: four missiles of nearly the same shape on a helicopter launcher. Pictures only."""
WEAPON, BUTTON = 'FA_PLA_BRIMSTONE', 'FA_PLA_LOADOUT_BRIMSTONE'
BORROWED, KEEP = {'FA_PLA_HJ10', 'AGM_65_MISSILE', 'JAVELIN'}, 'HELLFIRE_X4'


def apply(t, g, ok, rec):
    W, O = t['WeaponsJson'], t['OptionsJson']
    weapons = sorted(w['Id'] for w in W.values() if w and w['HUDName'] == 'Brimstone 3' and w['HUDIcon'] in BORROWED)
    options = sorted(o['Id'] for o in O.values() if o and 'Brimstone 3' in str(o.get('UIName')) and o['OptionPicture'] in BORROWED)
    ok(weapons and options, ('Brimstone 3 with a borrowed picture', weapons, options))
    for i in weapons: g.put('WeaponsJson', i, {'HUDIcon': WEAPON})
    for i in options: g.put('OptionsJson', i, {'OptionPicture': BUTTON})
    ok({w['HUDIcon'] for w in W.values() if w and w['HUDName'] == 'Brimstone 3'} == {WEAPON, KEEP}, 'every Brimstone 3 has its own picture or the four-missile launcher')
    rec['brimstone_icon_1228'] = {'weapons': weapons, 'options': {i: O[i]['UIName'] for i in options}}
    return rec['brimstone_icon_1228']
