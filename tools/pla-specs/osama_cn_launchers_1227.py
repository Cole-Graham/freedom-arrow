"""Launcher pictures of their own for the HJ-16, the HJ-10 and the CH-901 (Osama 27 Dec 2026, Virgil's channel; 21:34 "can we come up with a better icon for the HJ-16",
22:07 "I mean surely there's a better launcher picture?"). They showed VEH_SPIKE_LR, the box launcher of the Spike (his own stopgap of 22 Nov, vanilla_icons_1122.py), and
the HJ-10 FNF loadout the infantry Javelin. Drawn by tools/icons-src/make_cn_launchers.py from our models and photos.
- HJ-16: FA_PLA_HJ16 on the weapon, FA_PLA_LOADOUT_HJ16 on six loadout buttons (ZBL-191, VN-17, ZBD-20 Recon).
- HJ-10: FA_PLA_LOADOUT_HJ10 on six loadout buttons, NLOS and FNF (HJ-10, ZSD-05 HJ-10, ZBL-191 HJ-10). The weapon itself keeps FA_PLA_HJ10, the missile.
- CH-901: FA_PLA_LOADOUT_CH901 on four loadout buttons of the Type 100 CSV. The weapon keeps its picture.
Pictures only. The Spike picture is left to the Spike LR. Facing pinned in lateralus/weapon_icons_1210.py."""
OLD, ICON, LOADOUT = 'VEH_SPIKE_LR', 'FA_PLA_HJ16', 'FA_PLA_LOADOUT_'
UNITS = {'ZBL-191', 'VN-17', 'ZBD-20 Recon', 'ZBD-251', 'ZRZ-100'}
BUTTONS = {'HJ16': ('HJ-16 ', {OLD}, 6), 'HJ10': ('HJ-10 ', {OLD, 'JAVELIN'}, 6), 'CH901': ('9x CH-901', {OLD}, 4)}   # picture: (start of the button's text, pictures before, count)


def apply(t, g, ok, rec):
    U, W, O = t['Units'], t['WeaponsJson'], t['OptionsJson']
    weapons = sorted(w['Id'] for w in W.values() if w and w['HUDName'] in ('HJ-16', 'HJ-16 IIR') and w['HUDIcon'] == OLD)
    ok(len(weapons) == 3, ('three HJ-16 weapons with the Spike picture', weapons))
    for i in weapons: g.put('WeaponsJson', i, {'HUDIcon': ICON})
    done = {}
    for key, (text, before, n) in BUTTONS.items():
        ids = sorted(o['Id'] for o in O.values() if o and str(o.get('UIName')).startswith(text) and o['OptionPicture'] in before)
        ok(len(ids) == n and {O[i]['OptionPicture'] for i in ids} == before, (key, n, 'loadout buttons with a borrowed picture', ids))
        for i in ids: g.put('OptionsJson', i, {'OptionPicture': LOADOUT + key})
        done[key] = ids
    carried = {r['WeaponId'] for r in t['WeaponAmmunitionsJson'].values() if r and r['UnitId'] in U and W[r['WeaponId']]['HUDName'] in ('HJ-16', 'HJ-16 IIR')}
    units = {U[r['UnitId']]['HUDName'] for r in t['WeaponAmmunitionsJson'].values() if r and r['UnitId'] in U and r['WeaponId'] in carried}
    ok(all(W[i]['HUDIcon'] == ICON for i in carried) and units == UNITS, ('every HJ-16 in play has its own picture', sorted(carried), sorted(units)))
    ok({w['HUDName'] for w in W.values() if w and w['HUDIcon'] == OLD} == {'Spike LR'} and all('SpikeLR' in o['UIName'] for o in O.values() if o and o['OptionPicture'] == OLD),
       'the Spike picture is left on the Spike LR only')
    rec['osama_cn_launchers_1227'] = {'weapons': weapons, 'options': done, 'units': sorted(units)}
    return rec['osama_cn_launchers_1227']
