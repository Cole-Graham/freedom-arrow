"""Unit cards of the European squads from photos Osama picks (29 Dec 2026, thread 1573418243715113213, 03:02 PST: "need to make some unit cards, loook at the existing SF art especially
the chinese ones where SF is at night with a red glow, this image is the one we'll use for the SAS"; then "Parachute Regiment (not SF)", "recon infantry", "Gurkhas (non SF)", "ranger regiment"; "apply these cards in the next devbuild").
Special forces: night with a red glow, as FA_CN_INF_SF_CQC. Other squads: daylight. Pictures FA_EU_INF_<name>-Portrait.png with cut-out .mask.png (816x548: a multiple of 4, else CardIcons.cs copies the picture and drops the fade; soft fade at the bottom);
CardIcons.cs loads the prefix on demand. A squad that is not here keeps the photo of the American unit it was copied from. How they are made: tools/cards/README.md."""
import os
ICONS = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'mod', 'source', 'runtime-qa', 'icons')
PICTURES = {
    'SAS': ('EU UK SAS Sabre', 'EU UK SAS Fire Team', 'EU UK SAS Snipers', 'EU UK SFSG'),   # Sabre, Martlet, Sniper and Mobility Troop
    'PARAS': ('EU UK Paras',),
    'GURKHAS': ('EU UK Gurkhas',),
    'RANGERS': ('EU UK Rangers',),
    'RECON': ('EU UK Recce Patrol', 'EU UK FST', 'EU UK Pathfinders'),   # the British recon squads that are not special forces or snipers
    # Virgil's channel, 03:10 to 03:14: he sent the photo and named the squad, "stylize these for unit cards", "using the games art". Made with tools/cards/squad_style_osama.py
    'NLMARSOF': ('EU NL MARSOF',),   # special forces look
    'MARINIERS': ('EU NL Mariniers',),   # special forces look
    'NLSPIKE': ('EU NL Spike',),
    'SCHERPSCHUTTERS': ('EU NL Scherpschutters',),
    'KUESTENEINSATZ': ('EU DE Kuesteneinsatz', 'EU DE Bordeinsatz'),
}


def apply(t, g, ok, rec):
    U = t['Units']; ids = {u['Name']: i for i, u in U.items() if u}; before = {}
    for pic, names in PICTURES.items():
        addr = f'FA_EU_INF_{pic}-Portrait'
        ok(all(os.path.isfile(os.path.join(ICONS, addr + e)) for e in ('.png', '.mask.png')), (addr, 'picture and cut-out in runtime-qa/icons'))
        for name in names:
            ok(name in ids and U[ids[name]]['Type'] == 2, (name, 'squad')); u = U[ids[name]]; before[u['HUDName']] = u['PortraitFileName']; g.put('Units', ids[name], {'PortraitFileName': addr})
    rec['osama_cards_squads_1229'] = before; return before
