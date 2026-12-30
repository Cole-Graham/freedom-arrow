"""Weapon pictures of the Taiwanese spec (Osama 30 Dec 2026 03:2x: "ROC apilas needs its icon"; Virgil V445). The Marines and the SF Section showed the AT4's picture for the APILAS; it is the launcher
the French squads carry, which has a picture of its own from a side photo (tools/icons-src/weapon_grid/euro_icons.py). Picture only."""
import os
ICONS = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'mod', 'source', 'runtime-qa', 'icons')
PICTURE = {'ROC APILAS': ('INF_AT4', 'FA_PLA_WP_EU_APILAS')}   # weapon: the picture it had, the picture it gets


def apply(t, g, ok, rec, dev):
    W = t['WeaponsJson']; out = {}
    if not dev: return out   # a release build has no Taiwanese units
    for name, (old, new) in PICTURE.items():
        ids = [i for i, w in W.items() if w and w.get('Name') == name]; ok(len(ids) == 1 and W[ids[0]]['HUDIcon'] == old, (name, 'one weapon with the picture', old, ids))
        ok(all(os.path.isfile(os.path.join(ICONS, new + e + '.png')) for e in ('', '_SMALL', '_OUTLINE', '_OUTLINE_SMALL')), (new, 'both sizes, picture and outline'))
        g.put('WeaponsJson', ids[0], {'HUDIcon': new}); out[name] = {'weapon': ids[0], 'was': old, 'is': new}
    rec['osama_roc_icons_1230'] = out; return out
