"""MTL-30 for the Green Berets Punishers (Lateralus 8 Dec 2026 13:0x PST, thread Lateralus UI: "use these pictures to design the icon of the
MTL-30 on Green Berets Punishers, use it for the loadout option as well and rename the loadout from 'XM-25 Punisher' to 'MTL-30'").
Weapon 365 'MGL 25 XM25' (only on unit 177, Green Berets Punishers; card name MTL-30 since mtl30_1125): HUDIcon FA_US_WP_MTL30 -> FA_PLA_WP_MTL30.
FA_US_WP_MTL30 (25 Nov) was never seeded into the sprite cache: ChinaUi registers embedded FA_PLA_* icons only, so it showed no art.
Option 1486 (the Punishers loadout on the Green Berets): UIName 'XM-25 Punisher' -> 'MTL-30', OptionPicture INF_XM25 -> FA_PLA_LOADOUT_MTL30. ChinaUi seeds both states from the same source art.
The icon (FA_PLA_WP_MTL30.png + _OUTLINE) is embedded in the runtime DLL; ChinaUi seeds every FA_PLA_* icon into the game's sprite cache.
Source: tools/icons-src/make_mtl30_fn.py (v2, 8 Dec 15:5x: vanilla 936x360 format, plain silhouette + outline sprite) (traced from Lateralus's FN side-view picture, approved FA weapon HUD style)."""
ICON = 'FA_PLA_WP_MTL30'
LOADOUT = 'FA_PLA_LOADOUT_MTL30'


def apply(t, g, ok, rec):
    W, O = t['WeaponsJson'], t['OptionsJson']
    ok(W[365]['Name'] == 'MGL 25 XM25' and W[365]['HUDName'] == 'MTL-30' and W[365]['HUDIcon'] in ('FA_US_WP_MTL30', ICON), 'XM25 weapon row 365')
    ok(O[1486]['ReplaceUnitId'] == 177 and O[1486]['UIName'] in ('XM-25 Punisher', 'MTL-30'), 'Punishers loadout option 1486')
    users = [w for w, r in W.items() if r and r.get('HUDIcon') == 'FA_US_WP_MTL30' and w != 365]
    ok(not users, ('other weapons with the old MTL-30 icon', users))   # 2002020 M-25 CDTE (Combat Engineers) keeps the vanilla INF_XM25
    before = {'weapon_icon': W[365]['HUDIcon'], 'option_name': O[1486]['UIName'], 'option_picture': O[1486]['OptionPicture']}
    g.put('WeaponsJson', 365, {'HUDIcon': ICON})
    g.put('OptionsJson', 1486, {'UIName': 'MTL-30', 'OptionPicture': LOADOUT})
    ok(W[365]['HUDIcon'] == ICON and O[1486]['UIName'] == 'MTL-30' and O[1486]['OptionPicture'] == LOADOUT, 'MTL-30 icon and name')
    rec['mtl30_1208'] = {'before': before, 'after': {'weapon_icon': ICON, 'option_name': 'MTL-30', 'option_picture': LOADOUT}}
    return rec['mtl30_1208']
