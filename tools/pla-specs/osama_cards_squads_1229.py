"""Unit cards of the European squads in the game's art style, painted after photos Osama picks (29 Dec 2026, thread 1573418243715113213, 03:02 PST: "need to make some unit cards, loook at the existing SF art especially
the chinese ones where SF is at night with a red glow, this image is the one we'll use for the SAS"; then "Parachute Regiment (not SF)", "recon infantry", "Gurkhas (non SF)", "ranger regiment", "Netherlands recon", "you need to be stylizing these to the game's art style", "look at how the red is done"; "apply these cards in the next devbuild").
Special forces: night, the red is the light on the soldiers, as on DELTA_FORCE and SPETSNAZ_ALPHA. Other squads: one colour mood each, no red. Pictures FA_EU_INF_<name>-Portrait.png with cut-out .mask.png (816x548: a multiple of 4, else CardIcons.cs copies the picture and drops the fade; soft fade at the bottom);
CardIcons.cs loads the prefix on demand. A squad that is not here keeps the photo of the American unit it was copied from. How they are made: tools/cards/README.md."""
import os
ICONS = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'mod', 'source', 'runtime-qa', 'icons')
PICTURES = {
    # Osama 03:30: "for SAS we can use both, Gurkhas we use the closer one". The three men in front of the helicopter = the troops, the one man close up = the small teams
    'SAS_TROOP': ('EU UK SAS Sabre', 'EU UK SFSG'),   # Sabre and Mobility Troop
    'SAS': ('EU UK SAS Fire Team', 'EU UK SAS Snipers'),   # Martlet and Sniper Team
    'PARAS': ('EU UK Paras',),
    'GURKHAS': ('EU UK Gurkhas',),
    'RANGERS': ('EU UK Rangers',),
    'RECON': ('EU UK Recce Patrol', 'EU UK FST', 'EU UK Pathfinders'),   # the British recon squads that are not special forces or snipers
    'NLRECON': ('EU NL Verkenners',),
    # Virgil's channel, 03:10 to 03:14: he sent the photo and named the squad, "stylize these for unit cards", "using the games art", "like the loading screen style": painted after the photo, see tools/cards/README.md
    'NLMARSOF': ('EU NL MARSOF',),   # special forces look
    'MARINIERS': ('EU NL Mariniers',),   # special forces look
    'NLSPIKE': ('EU NL Spike',),
    'SCHERPSCHUTTERS': ('EU NL Scherpschutters',),
    'KUESTENEINSATZ': ('EU DE Kuesteneinsatz', 'EU DE Bordeinsatz'),
    # 03:30: "Hiematschutzen", "Panzergrenadiers but you'll need to give this image color"
    # 29 Dec 13:2x (#virgil-fable): "feuerunterstutzungstrupp use the same image as the heimatschutz"; "sMG-trupp use the panzergren image" (it takes the place of the Panzergrenadiere MG3 squad)
    'HEIMATSCHUTZ': ('EU DE Heimatschutz', 'EU DE JFST'),
    'PANZERGRENADIERE': ('EU DE Panzergrenadiere', 'EU DE sMG-Trupp'),
    # 03:32 "German sniper team", 03:33 "UK armored infantry"
    'SCHARFSCHUETZEN': ('EU DE Scharfschuetzen', 'EU DE Marinescharfschuetzen'),   # army and navy
    'ARMOURED': ('EU UK Armoured Infantry',),
    'SCOTS': ('EU UK Scots Guards',),   # 29 Dec 13:56 "image for scots guard"
    # 03:35 "french units": the rifle squads and the patrol. The Akeron, Mistral, SAED and sniper teams keep pictures that show their job until he sends photos
    'FRENCH': ('EU FR Fantassins', 'EU FR Voltigeurs', 'EU FR Marsouins RMT', 'EU FR Groupe LGI', 'EU FR Sapeurs', 'EU FR Patrouille'),
}


def solid(path):
    from PIL import Image
    im = Image.open(path).convert('RGBA'); return im.size == (816, 548) and im.crop((0, 0, 816, 300)).getextrema()[3][0] == 255


def apply(t, g, ok, rec):
    U = t['Units']; ids = {u['Name']: i for i, u in U.items() if u}; before = {}
    for pic, names in PICTURES.items():
        addr = f'FA_EU_INF_{pic}-Portrait'
        ok(all(os.path.isfile(os.path.join(ICONS, addr + e)) for e in ('.png', '.mask.png')), (addr, 'picture and cut-out in runtime-qa/icons'))
        ok(solid(os.path.join(ICONS, addr + '.png')), (addr, 'solid at the top: transparent only in the fade at the bottom'))
        for name in names:
            ok(name in ids and U[ids[name]]['Type'] == 2, (name, 'squad')); u = U[ids[name]]; before[u['HUDName']] = u['PortraitFileName']; g.put('Units', ids[name], {'PortraitFileName': addr})
    rec['osama_cards_squads_1229'] = before; return before
