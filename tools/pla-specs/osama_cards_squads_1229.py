"""Unit cards of the European squads in the game's art style, painted after photos Osama picks (29 Dec 2026, thread 1573418243715113213, 03:02 PST: "need to make some unit cards, loook at the existing SF art especially
the chinese ones where SF is at night with a red glow, this image is the one we'll use for the SAS"; then "Parachute Regiment (not SF)", "recon infantry", "Gurkhas (non SF)", "ranger regiment", "Netherlands recon", "you need to be stylizing these to the game's art style", "look at how the red is done"; "apply these cards in the next devbuild").
Special forces: night, the red is the light on the soldiers, as on DELTA_FORCE and SPETSNAZ_ALPHA. Other squads: one colour mood each, no red. Pictures FA_EU_INF_<name>-Portrait.png with cut-out .mask.png (816x548: a multiple of 4, else CardIcons.cs copies the picture and drops the fade; soft fade at the bottom);
CardIcons.cs loads the prefix on demand. A squad that is not here keeps the photo of the American unit it was copied from. How they are made: tools/cards/README.md."""
import os
ICONS = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'mod', 'source', 'runtime-qa', 'icons')
PICTURES = {
    # Osama 03:30: "for SAS we can use both, Gurkhas we use the closer one". The three men in front of the helicopter = the Mobility Troop, the one man close up = the small teams
    'SAS_TROOP': ('EU UK SFSG',),   # Mobility Troop
    'SABRE': ('EU UK SAS Sabre',),   # 30 Dec 01:02 "SAS SAbre team (SF)": a boarding team on a ship
    'SRR': ('EU UK SRR',),   # 30 Dec 01:08 "SAS recon"
    'SAS': ('EU UK SAS Fire Team', 'EU UK SAS Snipers'),   # Martlet and Sniper Team
    'PARAS': ('EU UK Paras',),
    'GURKHAS': ('EU UK Gurkhas',),
    'RANGERS': ('EU UK Rangers',),
    'RECON': ('EU UK Recce Patrol', 'EU UK Pathfinders'),   # the British recon squads that are not special forces or snipers
    'NLRECON': ('EU NL Verkenners',),
    # Virgil's channel, 03:10 to 03:14: he sent the photo and named the squad, "stylize these for unit cards", "using the games art", "like the loading screen style": painted after the photo, see tools/cards/README.md
    'NLMARSOF': ('EU NL MARSOF', 'EU NL M-Squadron'),   # special forces look; 30 Dec 01:10 "NLMARSOF M squad is missing their unit card, there already is one for the LMARSOF"
    'MARINIERS': ('EU NL Mariniers',),   # special forces look
    'NLSPIKE': ('EU NL Spike',),
    'NLSTING': ('EU NL Stinger',),   # 30 Dec 01:11 "Netherlands stinger": his photo shows US Marines, painted in the Dutch NFP pattern
    'SCHERPSCHUTTERS': ('EU NL Scherpschutters',),
    'KUESTENEINSATZ': ('EU DE Kuesteneinsatz', 'EU DE Bordeinsatz'),
    # 03:30: "Hiematschutzen", "Panzergrenadiers but you'll need to give this image color"
    'HEIMATSCHUTZ': ('EU DE Heimatschutz',),
    'PANZERGRENADIERE': ('EU DE Panzergrenadiere',),
    # 03:32 "German sniper team", 03:33 "UK armored infantry"
    'SCHARFSCHUETZEN': ('EU DE Scharfschuetzen', 'EU DE Marinescharfschuetzen'),   # army and navy
    'ARMOURED': ('EU UK Armoured Infantry', 'EU UK Assault Pioneers'),   # 30 Dec 00:49 "assault pioneers use armored infantry card"
    'SCOTS': ('EU UK Scots Guards',),   # 29 Dec 13:56 "image for scots guard"; 30 Dec 00:50 "Scots guard" with a new photo (the kneeling man who shouts) in place of the four men
    # 03:35 "french units": the rifle squads
    'FRENCH': ('EU FR Fantassins', 'EU FR Voltigeurs', 'EU FR Marsouins RMT', 'EU FR Groupe LGI'),
    # 30 Dec 00:39 to 00:47, a photo each: "sapuers dassult", "French Recon", "french sniper team", "Mistral tema", "Akeron MP"
    'SAPEURS': ('EU FR Sapeurs',),
    'FRRECON': ('EU FR Patrouille', 'EU FR SAED'),
    'FRSNIP': ('EU FR Tireurs',),
    'MISTRAL': ('EU FR Mistral 3',),
    'AKERON': ('EU FR Akeron MP',),
    # "German recon", "German infantry (anything else that needs cards that isnt pgren or heimatshutzen", "feuerunterstutzungstrupp card", "GMW", "sMG-Trupp", "German spike", "German stinger"
    'DERECON': ('EU DE Spaehtrupp', 'EU DE ALADIN-Trupp'),
    'DEINF': ('EU DE Panzerpioniere',),
    'JFST': ('EU DE JFST',),
    'GMW': ('EU DE GMW-Trupp',),
    'SMG': ('EU DE sMG-Trupp',),
    'MELLS': ('EU DE MELLS-Trupp',),
    'STINGER': ('EU DE Fliegerfaust-Trupp',),   # his photo shows US Marines: painted in flecktarn
    # "UK javelin", "NLAW tank hunters", "starstreak infantry", "UK fire support team"
    'UKJAV': ('EU UK Javelin',),
    'NLAW': ('EU UK NLAW Section',),
    'STARST': ('EU UK Starstreak',),
    'FST': ('EU UK FST',),
    # "Italian recon infantry", "Italian special forces", "Bersaglieri", "italian infantry", "ITalian snipers", "italian stingers", "Folgore but can you modernize their kit" (a photo of the 1980s, the same scene with today's uniforms)
    'ITREC': ('EU IT Esploratori',),
    'ITSF': ('EU IT Acquisitori',),
    'BERS': ('EU IT Bersaglieri', 'EU IT Bersaglieri Assalto'),   # the feathers are theirs alone: no other squad takes this picture
    'FOLG': ('EU IT Folgore',),
    'ITINF': ('EU IT Guastatori', 'EU IT Lagunari', 'EU IT Recupero'),
    'ITSNIP': ('EU IT Tiratori scelti',),
    'ITSTING': ('EU IT Stinger',),
}
# 30 Dec 00:49: "I don't want to see anymore other faction unit cards after this set of cards". Until these squads have a photo of their own they show a card of their own nation. Move a name up when its picture is made.
STAND_IN = {
    'KUESTENEINSATZ': ('EU DE Kampfschwimmer',),
    'SABRE': ('EU UK SBS',),
    'RECON': ('EU UK Sniper Pair',),
    'ITINF': ('EU IT Spike',),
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
        for name in names + STAND_IN.get(pic, ()):
            ok(name in ids and U[ids[name]]['Type'] == 2, (name, 'squad')); u = U[ids[name]]; before[u['HUDName']] = u['PortraitFileName']; g.put('Units', ids[name], {'PortraitFileName': addr})
    foreign = {u['Name'] for u in U.values() if u and u['Name'].startswith('EU ') and u['Type'] == 2 and not u['PortraitFileName'].startswith('FA_EU_INF_')}
    ok(not foreign, ('European squads with a picture of another faction', sorted(foreign)))
    rec['osama_cards_squads_1229'] = before; return before
