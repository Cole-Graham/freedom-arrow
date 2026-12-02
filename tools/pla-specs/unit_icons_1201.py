"""Card label icons for the XQ-58A, F-111F, VU-T10 and PHZ-11 (Osama 1 Dec 2026 20:4x, thread "blue dragons": "Unit ICONS for all of these",
"don't apply them as cards"; 23:0x, thread "China cosmetic work": "you also didn't make the unit icons and add them?", "XQ-58 doesn't have its
icons"). ThumbnailFileName (the small white icon on the card) = white silhouettes from each unit's own model (work/pla-unit-icons-20261114),
shipped in runtime-qa/icons and listed in CardIcons.cs. Set on each card and its own loadout rows (Name = X or 'X ...')."""
import os
ICONS = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'mod', 'source', 'runtime-qa', 'icons')
UNITS = {'US XQ-58A Valkyrie': 'FA_US_XQ58A-Label', 'F-111F Aardvark': 'FA_US_F111-Label', 'PLA VU-T10': 'FA_CN_VUT10-Label', 'PLA PHZ-11': 'FA_CN_PHZ11-Label'}


def apply(t, g, ok, rec):
    U = t['Units'];out = {}
    for name, icon in UNITS.items():
        ok(os.path.isfile(os.path.join(ICONS, icon + '.png')) and os.path.isfile(os.path.join(ICONS, 'outline_' + icon + '.png')), (icon, 'in runtime-qa/icons'))
        ids = sorted(i for i, u in U.items() if u and (u.get('Name') == name or (u.get('Name') or '').startswith(name + ' ')))
        ok(any(U[i]['Name'] == name for i in ids), (name, 'card exists'))
        out[name] = {i: U[i].get('ThumbnailFileName') for i in ids}
        for i in ids: g.put('Units', i, {'ThumbnailFileName': icon})
        ok(all(U[i]['ThumbnailFileName'] == icon for i in ids), (name, 'label set'))
    rec['unit_icons_1201'] = out
    print('UNIT ICONS 1201', out)
