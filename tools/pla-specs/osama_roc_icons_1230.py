"""Weapon pictures of the Taiwanese spec, and of the CheyTac M200 (Osama 30 Dec 2026 03:2x: "ROC apilas needs its icon"; Virgil V445, V453, V509). The Marines and the SF Section showed the AT4's picture for the APILAS; it is the launcher
the French squads carry, which has a picture of its own from a side photo (tools/icons-src/weapon_grid/euro_icons.py). The rest showed American and Russian weapons;
their own are drawn after photos (tools/icons-src/weapon_grid/taiwan_icons.py, docs/credits/taiwan-weapon-icons.md). The Kestrel ATGM keeps the Spike's: nobody has seen a guided Kestrel. Pictures only."""
import os
ICONS = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'mod', 'source', 'runtime-qa', 'icons')
PICTURE = {'ROC APILAS': ('INF_AT4', 'FA_PLA_WP_EU_APILAS'),   # weapon: the picture it had, the picture it gets
           'ROC T91': ('INF_M4A1', 'FA_PLA_WP_TW_T91'), 'ROC T85': ('INF_M4A1_M203', 'FA_PLA_WP_TW_T85'), 'ROC T91 CQC': ('INF_CQBR', 'FA_PLA_WP_TW_T91CQC'), 'ROC T91K1': ('INF_M4_MOD2', 'FA_PLA_WP_TW_T91K1'),
           'ROC T-112': ('INF_M4_MOD2', 'FA_PLA_WP_TW_T112'), 'ROC T112 DMR': ('INF_M38', 'FA_PLA_WP_TW_T112'), 'ROC T65K2': ('INF_M16A4', 'FA_PLA_WP_TW_T65K2'), 'ROC T65K2 (Reserve)': ('INF_M16A4', 'FA_PLA_WP_TW_T65K2'),
           'ROC T75': ('INF_M249E3', 'FA_PLA_WP_TW_T75'), 'ROC T75 (Reserve)': ('INF_M249E3', 'FA_PLA_WP_TW_T75'), 'ROC T75 SFAW': ('INF_MK46_SUP', 'FA_PLA_WP_TW_SFAW'),
           'ROC Kestrel HESH': ('INF_LAW', 'FA_PLA_WP_TW_KESTREL'), 'ROC Kestrel HEAT': ('INF_LAW', 'FA_PLA_WP_TW_KESTREL'), 'ROC Kestrel-2': ('INF_AT4', 'FA_PLA_WP_TW_KESTREL2'),
           'ROC Wan Chien': ('KH_59MK2_SQUARED', 'FA_PLA_TW_WANCHIEN'), 'ROC TK-III': ('PAC2_X4', 'FA_PLA_TW_TK3'), 'ROC HF-IIE': (('ISKANDER_2', 'ISKANDER_3'), 'FA_PLA_TW_HF2E'),
           'EU CheyTac M200 Intervention': ('INF_M107', 'FA_PLA_WP_EU_M200')}


def apply(t, g, ok, rec, dev):
    W = t['WeaponsJson']; out = {}
    for name, (old, new) in PICTURE.items():
        old = (old,) if isinstance(old, str) else old   # the HF-IIE has one weapon for each loadout
        ids = [i for i, w in W.items() if w and w.get('Name') == name]
        if not ids and not dev: continue   # a release may lack the unit's weapons
        ok(sorted(W[i]['HUDIcon'] for i in ids) == sorted(old), (name, 'the weapon with the picture', old, ids))
        ok(all(os.path.isfile(os.path.join(ICONS, new + e + '.png')) for e in ('', '_SMALL', '_OUTLINE', '_OUTLINE_SMALL')), (new, 'both sizes, picture and outline'))
        for i in ids: g.put('WeaponsJson', i, {'HUDIcon': new})
        out[name] = {'weapons': ids, 'was': old, 'is': new}
    O, M, U = t['OptionsJson'], t['ModificationsJson'], t['Units']
    for new, unit, opts, old in (('FA_PLA_LOADOUT_HF2E', 'ROC Hsiung Feng IIE', {'2x HF-IIE', '4x HF-IIE'}, {'ISKANDER_2', 'ISKANDER_3'}), ('FA_PLA_LOADOUT_WANCHIEN', 'ROC F-CK-1 A MLU', {'Standoff strike (Wan Chien)'}, {'AGM88_HARM'})):   # the loadout buttons
        ids = [i for i, o in O.items() if o and o.get('UIName') in opts and ((U.get((M.get(o['ModificationId']) or {}).get('UnitId')) or {}).get('Name') or '').startswith(unit)]
        if not ids and not dev: continue
        ok(ids and {O[i]['OptionPicture'] for i in ids} == old, (new, 'loadout buttons with the picture', old, ids))
        for i in ids: g.put('OptionsJson', i, {'OptionPicture': new})
        out[new] = {'options': ids, 'was': sorted(old)}
    rec['osama_roc_icons_1230'] = out; return out
