"""PL-17 / PL-21 pictures face right in both lists (Osama 20 Dec 2026 21:3x PST, thread 1567745029781454889, J-36 Arsenal screenshot: "PL-21
and PL-17 are poiting the wrong way in their icons and even loadout icons").
Cause (docs/engine/weapon-hud-icons.md): the weapon list mirrors the fill and the outline; the loadout button does not mirror a custom
picture. The files had the fill nose-right and the outline nose-left, the pair ChinaUi prepares for infantry icons only. So the weapon list
showed the fill (weapon on) nose-left, and the loadout list showed the outline (option not selected) nose-left.
Fix, in the files (no code): the weapon-list pictures FA_PLA_PL17, FA_PLA_PL21 and FA_PLA_HJ10 (the same fault) have both states nose-left,
which the list mirrors to nose-right. The loadout picture is a new address, FA_PLA_LOADOUT_PL17, with both states nose-right; the three
options that showed FA_PLA_PL17 point at it here. lateralus/weapon_icons_1210.py checks both groups."""
OLD, NEW = 'FA_PLA_PL17', 'FA_PLA_LOADOUT_PL17'
EXPECT = {('J-36', 'Heavy CAP (4x PL-21, 8x PL-16)'), ('J-36', 'Mixed CAP (4x PL-17, 8x PL-16)'), ('J-10C', 'Light CAP')}


def apply(t, g, ok, rec):
    O, M, U = t['OptionsJson'], t['ModificationsJson'], t['Units']
    rows = [o for o in O.values() if o and o.get('OptionPicture') == OLD]
    got = {(U[M[o['ModificationId']]['UnitId']]['HUDName'], o['UIName']) for o in rows}
    ok(got == EXPECT and len(rows) == 3, ('before: three loadouts show the weapon-list PL-17 picture', sorted(got)))
    for o in rows: g.put('OptionsJson', o['Id'], {'OptionPicture': NEW})
    ok(not [o for o in O.values() if o and o.get('OptionPicture') == OLD] and sum(1 for o in O.values() if o and o.get('OptionPicture') == NEW) == 3,
       'loadouts use the loadout picture; the weapon-list picture is on weapons only')
    rec['osama_pl_icons_1220'] = {'options': sorted(o['Id'] for o in rows), 'picture': NEW}
    return rec['osama_pl_icons_1220']
