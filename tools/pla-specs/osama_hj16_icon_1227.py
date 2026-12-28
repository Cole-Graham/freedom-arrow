"""HJ-16: its own picture (Osama 27 Dec 2026 21:34 PST, Virgil's channel: "can we come up with a better icon for the HJ-16"). Every HJ-16 in play showed
VEH_SPIKE_LR, the box launcher of the Spike. Weapon list: FA_PLA_HJ16; the six loadout buttons (semi-active and IIR on ZBL-191, VN-17, ZBD-20 Recon):
FA_PLA_LOADOUT_HJ16. Drawn by tools/icons-src/make_hj16.py; facing pinned in lateralus/weapon_icons_1210.py. No number of the weapon changes. The Spike picture
stays on the Spike LR, the HJ-10 NLOS and the CH-901 loadouts."""
OLD, ICON, LOADOUT = 'VEH_SPIKE_LR', 'FA_PLA_HJ16', 'FA_PLA_LOADOUT_HJ16'
UNITS = {'ZBL-191', 'VN-17', 'ZBD-20 Recon', 'ZBD-251', 'ZRZ-100'}


def apply(t, g, ok, rec):
    U, W, O = t['Units'], t['WeaponsJson'], t['OptionsJson']
    weapons = sorted(w['Id'] for w in W.values() if w and w['HUDName'] in ('HJ-16', 'HJ-16 IIR') and w['HUDIcon'] == OLD)
    options = sorted(o['Id'] for o in O.values() if o and str(o.get('UIName')).startswith('HJ-16 ') and o['OptionPicture'] == OLD)
    ok(len(weapons) == 3 and len(options) == 6, ('three HJ-16 weapons and six loadouts with the Spike picture', weapons, options))
    for i in weapons: g.put('WeaponsJson', i, {'HUDIcon': ICON})
    for i in options: g.put('OptionsJson', i, {'OptionPicture': LOADOUT})
    carried = {r['WeaponId'] for r in t['WeaponAmmunitionsJson'].values() if r and r['UnitId'] in U and W[r['WeaponId']]['HUDName'] in ('HJ-16', 'HJ-16 IIR')}
    units = {U[r['UnitId']]['HUDName'] for r in t['WeaponAmmunitionsJson'].values() if r and r['UnitId'] in U and r['WeaponId'] in carried}
    ok(all(W[i]['HUDIcon'] == ICON for i in carried) and units == UNITS, ('every HJ-16 in play has its own picture', sorted(carried), sorted(units)))
    ok({w['HUDName'] for w in W.values() if w and w['HUDIcon'] == OLD} == {'Spike LR'}, 'the Spike picture is left on the Spike LR only')
    rec['osama_hj16_icon_1227'] = {'weapons': weapons, 'options': options, 'units': sorted(units)}
    return rec['osama_hj16_icon_1227']
