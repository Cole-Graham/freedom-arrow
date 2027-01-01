"""ROC specialization data (Osama 25 Nov 2026 00:5x PST, thread 1575071006240931931; details from Shawn1989 in that thread).
Runs only on branch codex/batch/shawn/roc, last in the batch (tools/pla-specs/roc_hook.py), inside g.scope('roc').
Make every new row with g.add(table, row_to_copy, fields): it takes the next free ID in the ROC block of mod/id-reservations.json.
g.put(table, max(U)+1, ...) fails here on purpose. Editing an existing live row is allowed, but list it in rec['roc']['live_edits'].

Stage 1 (25 Nov 02:1x, Shawn 02:0x "go on with the others"): spec "Joint Arms Battalion and Coastal Operations Command" (a copy of USMC, spec 3)
and one card per row of Shawn's sheet "Freedom Arrow_ROC Deck" (1uSs2Ti-ix4nVDT8-uEouP3pe-Xfqt4deouh-mLWoe38). Each card is a full copy of the
vanilla US unit in the sheet's template column, with its loadout options; it still looks and fights like that unit. Prices are the parent's, except
the infantry and M1A2T, which take Shawn's card files. Weapons, squad sizes and models come in later stages.
Left out: CM-26 (role not known). Hsiung Feng IIE was left out on 25 Nov and added last on 26 Nov (evening). DLC templates are replaced by non-DLC ones (review 25 Nov)."""

import json, os, re
from pathlib import Path
SPEC_TEMPLATE = 3          # USMC
# Sheet name: (HUDName, parent unit id, parent HUDName, cost or None = parent's)
CARDS = {
    # 27 new-model rows (vanilla stand-in models until the ROC models are converted)
    'ROC AH-64E': ('AH-64E Apache Guardian', 270, 'AH-64E Guardian', None),
    'ROC F-CK-1': ('F-CK-1 Ching-kuo', 285, 'F-16C Fighting Falcon', None),
    'ROC Antelope': ('Antelope', 10, 'AN/TWQ-1 Avenger', None),
    'ROC C-130HE': ('C-130HE Hercules', 302, 'C-130J-30 Hercules', None),
    'ROC Chung Hsiang II': ('Chung Hsiang II', 328, 'Forpost', None),
    'ROC CM-11': ('CM-11 Brave Tiger', 14, 'M60A1', None),
    'ROC CM-12': ('CM-12', 14, 'M60A1', None),
    'ROC CM-21': ('CM-21', 185, 'M113A3', None),
    'ROC CM-22': ('CM-22 Mortar Carrier', 189, 'M1064A3', None),
    'ROC CM-25': ('CM-25 TOW', 187, 'M901A3', None),
    'ROC CM-32': ('CM-32 Clouded Leopard', 22, 'Stryker ICV', None),
    'ROC CM-33': ('CM-33 Clouded Leopard', 22, 'Stryker ICV', None),
    'ROC CM-34': ('CM-34 Clouded Leopard', 22, 'Stryker ICV', None),                 # Shawn 27 Nov 14:4x: name without 'IFV'             # sheet: CV-9035 (DLC)
    'ROC F-5F': ('F-5E Tiger II', 285, 'F-16C Fighting Falcon', 100),   # Tim Gery 30 Nov 02:5x (#roc): "F-5E point 100" (was the parent's 115)
    'ROC F-16V': ('F-16V Viper', 284, 'F-16V Viper', None),
    'ROC F-16A': ('F-16A Fighting Falcon', 285, 'F-16C Fighting Falcon', None),
    'ROC Kung Feng VI': ('Kung Feng VI', 92, '9K51 Grad', None),
    'ROC Land Sword II': ('Land Sword II', 389, 'SLAMRAAM', None),                     # sheet: NASAMS (DLC2)
    'ROC M41D': ('M41D', 182, 'M551A1 Sheridan', 35),   # Shawn 27 Nov 19:0x: price 35                               # Shawn 27 Nov 18:3x: "Change the name to M41D"
    'ROC M60A3 TTS': ('M60A3 TTS', 14, 'M60A1', None),
    'ROC M110A2': ('M110A2', 422, '2S7M Malka', None),
    'ROC Mirage 2000-5': ('Mirage 2000-5', 285, 'F-16C Fighting Falcon', None),
    'ROC Thunderbolt-2000': ('Thunderbolt-2000', 376, 'M270A1 MLRS', None),
    'ROC Tien Kung III': ('Tien Kung III', 163, 'Patriot PAC-2', None),   # Shawn 28 Nov 02:3x: PAC-2 data (was the PAC-3)
    'ROC UH-60M': ('UH-60M Black Hawk', 81, 'UH-60M Blackhawk', None),
    # 9 reused US units
    'ROC M1167': ('M1167 HMMWV TOW', 6, 'Humvee TOW-2', None),
    'ROC JLTV': ('JLTV', 467, 'M-ATV', None),
    'ROC M1A2T': ('M1A2T Abrams', 243, 'M1A2 SEP v2', 200),   # Tim Gery 9 Dec 05:2x (#roc): 240 -> 200. Tim Gery 4 Dec 03:4x: 265 -> 240. Shawn 28 Nov 19:5x: 250 -> 265, like the SEP v3 (Osama 27 Nov); Osama 29 Nov 03:3x: SEP v2 stat clone (was SEP v3 191)
    'ROC M109A5': ('M109A5', 247, 'M109A6 Paladin', None),                            # sheet: M109A5Ö (DLC2)
    'ROC M109A7': ('M109A7 Paladin', 162, 'M109A7 Paladin', None),
    'ROC OH-58D': ('OH-58D Kiowa Warrior', 267, 'OH-58D Kiowa Warrior', None),
    'ROC CH-47SD': ('CH-47SD Chinook', 17, 'CH-47 Chinook', None),
    'ROC M142 HIMARS': ('M142 HIMARS', 11, 'M142 HIMARS', None),
    'ROC MQ-9B': ('MQ-9B SkyGuardian', 103, 'MQ-9 Reaper', None),
    # 14 infantry (parents from Shawn's card files; SF parents chosen by squad size)
    'ROC DMS Team': ('ROC AA Team', 69, 'Stinger team', 60),   # Tim Gery 3 Dec 00:1x: card renamed 'ROC AA TEAM' (was 'DMS Team'; internal key kept)                             # card file: RBS 70 (DLC2)
    'ROC Marine AT': ('ROC Marines AT', 62, 'Troopers AT', 75),   # Tim Gery 13 Dec 16:2x UTC (#roc): 90 -> 75
    'ROC Marine Frogmen CQC': ('Marine Frogmen CQC', 336, 'Force Recon CQC', 70),
    'ROC Marine Frogmen': ('Marine Frogmen', 61, 'Force Recon', 90),
    'ROC Marine': ('ROC Marines', 62, 'Troopers AT', 70),   # Tim Gery 13 Dec 16:2x UTC (#roc): 80 -> 70
    'ROC Mech. Riflemen T112': ('ROC Riflemen T112', 57, 'Mech. Riflemen', 60),
    'ROC Mech. Riflemen': ('ROC Riflemen', 57, 'Mech. Riflemen', 60),   # Tim Gery 9 Dec 06:5x: T112 squad is the standard, 50 -> 60 (the T112 loadout price). Tim Gery 2 Dec (#roc): card names "ROC Riflemen" / "ROC Marines" (keys kept so IDs stay)
    'ROC Reserve Marine': ('Reserve Marine', 407, 'Reserve Marines', 45),
    'ROC Reserver': ('Reserver', 407, 'Reserve Marines', 35),   # Tim Gery 9 Dec 15:1x (#roc): 45 -> 40; 13 Dec 16:2x UTC (#roc): 40 -> 35; 17:4x: 35 -> 45; Osama 30 Dec 2026 03:47: "just make them 35 pts"
    'ROC Reserver Kestrel': ('Reserver Kestrel', 407, 'Reserve Marines', 50),
    'ROC SF Scout': ('Reserve Scout', 65, 'Cavalry Scouts', 30),   # Tim Gery 30 Nov 02:3x: 35 points; 9 Dec 15:1x (#roc): 35 -> 25; Osama 30 Dec 2026 03:39: "Reserve Scout 30 pts"   # Tim Gery 30 Nov 02:2x (#roc): "Convert SF Scout to Reserve Scout" (key kept so IDs stay)
    'ROC SF Section': ('SF Section', 276, 'Pararescue', 75),   # Tim Gery 3 Dec 01:0x (#roc): cost 100 -> 70; 5 Dec 06:4x: 'SF Section cost changed to 75 points'
    'ROC SF Snipers': ('SF Snipers', 278, 'Army Snipers', 50),   # Tim Gery 4 Dec 06:5x (#roc): 70 -> 50
    'ROC SF Snipers M107': ('SF Snipers M107', 340, 'Army Snipers', 65),   # Tim Gery 4 Dec 06:5x (#roc): 85 -> 65
    # Shawn 26 Nov 19:56 PST "Please procced with Hsiung Feng IIE" (sheet row 20: template 9K720 Iskander). Added last, so earlier unit IDs stay.
    'ROC Hsiung Feng IIE': ('Hsiung Feng IIE', 226, '9K720 Iskander', None),
    # Shawn 27 Nov 00:2x: "add HEMTT, PAC2/3 MSE, RQ-7 to ROC deck? use the vanilla Freedom Arrow data and models for now. Please add EC225 ... pick up
    # any transport helicopter you think is the best fit as template". EC225 template = Mi-38T: unarmed medium transport like the EC225 (11 t, 19-24
    # seats; Mi-38T 30 seats, UH-60M 13 seats and door guns). Added last, so earlier unit IDs stay.
    'ROC HEMTT': ('HEMTT', 242, 'HEMTT', None),
    'ROC Patriot PAC-2': ('Patriot PAC-2', 163, 'Patriot PAC-2', None),
    'ROC Patriot PAC-3 MSE': ('Patriot PAC-3 MSE', 448, 'Patriot PAC-3 MSE', None),
    'ROC RQ-7 Shadow': ('RQ-7 Shadow', 447, 'RQ-7 Shadow', None),
    'ROC EC225': ('EC225 Super Puma', 268, 'Mi-38T', 80),   # Tim Gery 9 Dec 07:0x (#roc): price 80 (was the Mi-38T's)
    # Shawn 27 Nov 01:4x: "Add AN/TWQ-1 to ROC deck and duplicate data from latest Freedom Arrow". Added last.
    'ROC AN/TWQ-1 Avenger': ('AN/TWQ-1 Avenger', 10, 'AN/TWQ-1 Avenger', None),
    # Shawn 27 Nov 19:1x: "Add MTV to ROC deck" (FA MTV data; drivers = Mech. Riflemen model, no weapons, through the ROC model). Added last.
    'ROC MTV': ('MTV', 390, 'MTV', None),
    # Shawn 27 Nov 20:4x: "Add one more SF called ASSC" (Airborne Special Service Company, "Ghosts of Liangshan": all-black CQB direct-action
    # operators). Template Delta Force (vanilla SOF assault squad). Added last.
    'ROC ASSC': ('ASSC', 150, 'Delta Force', 80),   # Shawn 28 Nov: price 95 -> 65 (12:2x) -> 80 (14:4x)
    # Shawn 28 Nov 02:3x: "add AH1W to ROC, duplicate the AH-1W data and price". Added last.
    'ROC AH-1W': ('AH-1W Supercobra', 87, 'AH-1W Supercobra', None),
    # Shawn 28 Nov 03:0x (list 8 cards): TOW-2A Team "duplicate the vanilla template you think is the best fit" = the 4-man TOW-2A team; SMAW Team
    # "select the best template from Freedom Arrow" = Assaultmen SMAW; FGM-148 Team: the base-game 4-man Javelin teams are DLC units, so the TOW-2A
    # frame. Prices from his cards. Added last.
    # Tim Gery 13 Dec 16:41 UTC (#roc): renamed "Mobile AT Task Force", cost 65 -> 75 (key kept so IDs stay).
    'ROC TOW-2A Team': ('Mobile AT Task Force', 414, 'TOW-2A', 75),
    'ROC SMAW Team': ('SMAW Team', 63, 'Assaultmen SMAW', 60),   # Tim Gery 2 Dec 20:0x (#roc): cost 40 -> 60
    'ROC FGM-148 Team': ('FGM-148 Team', 414, 'TOW-2A', 90),
    # Shawn 28 Nov 03:4x: "Add a new unit called MTWV to the ROC faction, using the existing MTV as the data template" (Navistar 7400 model,
    # ROC Mech. Riflemen driver baked into the cab). Added last.
    'ROC MTWV': ('MTWV', 390, 'MTV', None),
    # Shawn 28 Nov 20:0x: "Please add AAV7 to ROC. Duplicate from US marine." (ROC Marine Corps AAV7A1; vanilla model and paint). Added last.
    'ROC AAV7': ('AAV7A1', 78, 'AAVP-7A1', None),
    # ROC team checklist (Osama 30 Nov 00:4x, #roc): "FGM-148 Team give them a spike loadout" (a squad loadout of the FGM-148 Team, MERGES);
    # "Humvee GMV add to the recon tab (make it a recon vehicle with good optics)"; "JLTV ... split into 2 units. JLTV and JLTV AT" (the M-ATV
    # Javelin frame). Added last.
    'ROC Spike Team': ('Spike LR Team', 414, 'TOW-2A', 90),
    'ROC Humvee GMV': ('Humvee GMV', 48, 'Humvee GMV', None),
    'ROC JLTV AT': ('JLTV AT', 714, 'M-ATV Javelin', None),
    # Tim Gery 30 Nov 03:1x (#roc): "ASSC (Stand off) 4xT91K1 2xT75 SFAW 1xREPR-20 1xFGM148": a squad loadout of the ASSC (MERGES). Added last.
    'ROC ASSC Stand-off': ('ASSC Stand-off', 150, 'Delta Force', 80),
    # Tim Gery 30 Nov 21:4x (#roc): FGM-148 Team, new configuration: no FGM-148, each of the 4 men carries a Kestrel ATGM (MERGES). Added last.
    'ROC Kestrel ATGM Team': ('Kestrel ATGM Team', 414, 'TOW-2A', 90),
}
# Unit fields set on a card after the copy. Shawn 28 Nov 03:0x: EC225 seats 30 -> 19 (the Mi-38T template has 30).
UNIT_SET = {'ROC EC225': {'InfantrySlots': 24},   # Tim Gery 9 Dec 07:0x (#roc): 'EC225 passenger capacity to 24' (was 19)
            # Shawn 28 Nov 19:5x: 'Change the 9 people of CM-32, CM-33 and CM-34 to 6 people' (transport links follow: squads of 7+ no longer ride them)
            'ROC CM-32': {'InfantrySlots': 7}, 'ROC CM-33': {'InfantrySlots': 7}, 'ROC CM-34': {'InfantrySlots': 7},   # Shawn 28 Nov 21:0x: 6 -> 7
            'ROC CM-21': {'InfantrySlots': 12},   # Tim Gery 4 Dec 20:5x (#roc): 'Change the crew capacity of the CM21 to 12' (transport links follow)
            'ROC Humvee GMV': {'InfantrySlots': 7},   # Tim Gery 5 Dec 06:3x (#roc): 'troop capacity to 8', then 06:4x: 'to 7 personnel' (vanilla 6; links follow)
            'ROC MTWV': {'InfantrySlots': 24},   # Tim Gery 2 Dec 20:5x: 'transport capacity of the MTWV ... 24 personnel' (MTV template 18)
            'ROC M41D': {'CategoryType': 0}}   # ROC checklist 30 Nov: "M41D move to recon (good optics)" (CategoryType 0 = the Recon tab)
# Cards a deck may take (MaxAvailabilityXp0); other cards keep their parent's. Tim Gery 4 Dec 00:4x (#roc): "Increased the single-card
# limit for F5E from 2 to 4" (the F-16C parent's 2).
# Tim Gery 5 Dec 04:5x (#roc): "Changed the maximum carry limit for the CM25 TOW to 4 cards" (the M901A3 parent's limit before).
# Tim Gery 5 Dec 06:4x (#roc): "Marine Frogmen changed to 2 cards" (was 4, the Force Recon parent's).
CARD_LIMIT = {'ROC F-5F': 4, 'ROC CM-25': 4, 'ROC Marine Frogmen': 2}
# Shawn 28 Nov 19:5x: optics of the M60-family tanks to the FA MBT standard, sensor 23 (Medium+ 925 m after Proposal W) instead of the M60A1's 2 (700 m).
SENSOR_SET = {'ROC CM-11': (2, 23), 'ROC CM-12': (2, 23), 'ROC M60A3 TTS': (2, 23),
              'ROC SF Section': (3, 41),  # Tim Gery 15 Dec: Medium+ ground optics, retain low/high 1250/1000. LR inherits this link.
              'ROC M41D': (2, 1), 'ROC Humvee GMV': (2, 1)}   # ROC checklist 30 Nov: M41D and Humvee GMV recon, Good Optics (sensor 1; was Medium 2)
# ROC checklist 30 Nov: "Antelope needs Radar", on the unit (smoke / empty ability stay on the armour options, Avenger layout).
# Tim Gery 30 Nov 21:1x (#roc): "Modify the Antelope's radar to an SA radar, similar to the Land Sword II": the Land Sword II / SLAMRAAM
# radar, vanilla 58 'Radar SHORAD Static' (works only when the unit stands still), instead of the M163 PIVADS's mobile 2021461 'Radar IR SHORAD'.
# Lateralus 3 Dec 18:0x (thread 1572962048705429598): "just make it option B, he can change it later if he wants": the Antelope is an IR unit
# with no radar ability (TC-1L is an IR seeker, 1991 technology) and Sosna ranges instead (see 'ROC Antelope' in VEH). Tim Gery can change it back.
# Tim Gery 3 Dec 19:5x (#roc): "Equip the Antelope with an SA radar and enable it to fire while on the move": vanilla 60 'Radar SHORAD', the same
# modifiers as 58 (low x1.5 range and optics, high optics x2) but IsRadarStatic False, so the radar works on the move (Tor, Pantsir, HQ-7 use it).
# Tim Gery 3 Dec 20:0x removed it (96302c68), then 20:0x again: "Add an SA radar to the Antelope that functions while in motion, and equip the TC1L
# with radar characteristics similar to the AIM-9": radar 60 back; TC-1L = AIM-9 ground round 465 (1050 / 775 raw, radar bonus and trait, KEEP_IR).
UNIT_ABILITIES = {'ROC Antelope': [60]}
# Keep CARDS entries so unit IDs stay fixed.
# Tim Gery 5 Dec 09:5x (#roc): "Remove the RQ-7 from the ROC specialization."
# Tim Gery 11 Dec 04:1x (#roc): "Remove MTV from ROC Specialization" (the MTV card; the MTWV stays).
# Tim Gery 11 Dec 08:3x (#roc): "Remove the CM-25 TOW from the ROC specialization."
REMOVED = {'ROC Patriot PAC-2', 'ROC Spike Team', 'ROC RQ-7 Shadow', 'ROC MTV', 'ROC CM-25'}
# Tim Gery 1 Dec clarification: remove only VEH cards; keep infantry transport choices and their options.
# Tim Gery 2 Dec 20:3x (#roc): "Remove all weapon options for the CM32, with the exception of the M2 weapon station" (the add-on armour did not
# apply to the T91 / MK44 picks: a unit swap takes the swap unit's default options), then "Retain options for CM33 and CM34": they stay as
# transports of their own, picked directly, with their own Add-on Armor and (CM-34) Full Load options.
# Tim Gery 2 Dec 20:5x: "Remove the AAV7 from the vehicle category ... while retaining the option to use it as an infantry transport".
TRANSPORT_ONLY = {'ROC CM-21', 'ROC CM-32', 'ROC CM-33', 'ROC CM-34', 'ROC AAV7'}
# Tim Gery 5 Dec 04:3x (#roc): the CM-33 and CM-34 stay transport-only but show in the Armory like the CM-32 (tools/roc/cm33_cm34_armory_1205.py).
# Shawn 27 Nov 18:0x: "make this as a customization of Mech. Riflemen rather than a separated unit" (also Marine AT -> Marine, Reserver Kestrel ->
# Reserver). Vanilla pattern (Mech. Engineers 146 / CQC 708): the base card gets a "Squad loadout" modification (Type 7) whose options swap the whole
# unit (ReplaceUnitId); the variant keeps its unit row as IsUnitModification, leaves the spec list and has no availability row of its own.
# The option costs the price difference, so the swap row = base + option (audit_swap_prices). (base card, variant card, option label)
MERGES = [('ROC Mech. Riflemen', 'ROC Mech. Riflemen T112', 'T112 / Kestrel'),
          ('ROC Marine', 'ROC Marine AT', 'Anti-tank'),
          ('ROC Reserver', 'ROC Reserver Kestrel', 'Kestrel'),
          ('ROC FGM-148 Team', 'ROC Kestrel ATGM Team', 'Kestrel ATGM'),   # a second variant of the same base: one slot, options in list order
          ('ROC ASSC', 'ROC ASSC Stand-off', 'Stand-off')]   # ROC checklist 30 Nov   # out of the deck (see apply); keep the CARDS entry so later unit IDs do not move
# Shawn 27 Nov 18:4x: "Make the CM32 Clouded Leopard as the base version of the vehicle ... with M2 Browning ..., then rename the one with MK19 as
# CM33 Clouded Leopard, then the CM-34 with Bushmaster II, the price of the 3 different customization can follow the Stryker". Vanilla pattern for
# vehicles: the "Unit variant" slot (Type 7, Pantsir-S1 / Tor-M2KM, modification 735, options 3111/3112): each option swaps the whole unit.
# Option picture and label from the Stryker ICV weapon options (9 M2, 10 Mk19, 15 Bushmaster). (base card, [(variant card, label, picture option)])
# Shawn 28 Nov 21:5x: add-on armour option on the CM-32/33/34: front 100 KE / 200 HEAT, sides 60 / 60 (rear, top as the base). Slot and option rows
# copy the parent Stryker ICV's armour slot. Tim Gery 1 Dec: kit +15 -> +10 points; armour values stay unchanged.
# Tim Gery 3 Dec (#roc): "Adjust the add-on armor for the CM32, CM33, and CM34: 120 KE / 240 CE on the front, and 80 KE / 80 CE on the sides."
ARMOR_KIT = {'cards': ['ROC CM-32', 'ROC CM-33', 'ROC CM-34'], 'label': 'Add-on Armor', 'cost': 10,
             'values': {'KinArmorFront': 120, 'HeatArmorFront': 240, 'KinArmorSides': 80, 'HeatArmorSides': 80}}
# Tim Gery 3 Dec (#roc): "Adjusted the base armor for the CM32/CM33/CM34: 80 KE / 200 CE on the front, and 60 KE / 60 CE on the sides." Each card's own
# default armour row (the standard option); rear, top and HP unchanged. Set at the end of apply (no new rows).
BASE_ARMOR = {'cards': ARMOR_KIT['cards'], 'values': {'KinArmorFront': 80, 'HeatArmorFront': 200, 'KinArmorSides': 60, 'HeatArmorSides': 60}}
VARIANTS = [('ROC CM-32', 'M2 Browning', 9, [('ROC CM-33', 'T91 40mm AGL', 10), ('ROC CM-34', 'Bushmaster II', 15)])]
# Tim Gery 2 Dec 20:3x: M2 only. The slot is still made, then removed (apply), so the option IDs after it do not move (saved decks keep them).
VARIANTS_OFF = {'ROC CM-32'}
# Tim Gery 3 Dec 02:1x: the Reserver keeps one loadout (Kestrel, now its base squad), so its Squad loadout slot goes the same way (removed last).
LOADOUT_OFF = {'ROC Reserver', 'ROC FGM-148 Team', 'ROC Mech. Riflemen'}   # Tim Gery 9 Dec 06:5x: Riflemen = T112 only
# Tim Gery 3 Dec 02:2x (#roc): "Kestrel ATGM Team changed to 60 points; FGM-148 Team remains at 90 points", then "B" (two separate cards):
# a loadout option cannot cost less than its base (-30), so the Kestrel ATGM Team leaves the FGM-148 Team's loadout slot (LOADOUT_OFF) and
# becomes its own card again: (base it was merged into, new price). Done last in apply, after the merge, so no earlier ROC ID moves; it gets
# a copy of the base's spec row and transport links (same 4 men). Its CARDS price stays 90 so the merge still builds; SPLIT sets the 60.
# Tim Gery 5 Dec 19:5x (#roc): "Kestrel ATGM Team changed to 50 points" (was 60).
SPLIT = {'ROC Kestrel ATGM Team': ('ROC FGM-148 Team', 50)}
# Tim Gery 2 Dec (#roc): "Add an upgrade option for the CM34 called "Full Load" (+5 points). Includes 140 rounds of armor-piercing (AP) ammunition
# and 280 rounds of high-explosive (HE) ammunition." The game keys rounds by unit and weapon, so the option mounts a copy of the CM-34 turret whose
# Bushmaster II is its own weapon row with its own rounds (card = Quantity x HUDMultiplier 2). Slot = the Stryker ICV weapon slot (modification 4,
# Dragoon option 15 as the row template). Base load stays 70 / 140 (VEH card_rounds). Added last in apply so no other ROC ID moves.
FULL_LOAD = {'card': 'ROC CM-34', 'label': 'Full Load', 'cost': 5, 'weapon': 'Bushmaster II',
             'card_rounds': {'30x173mm API': 140, '30x173mm HEI-T': 280}}
# Tim Gery 2 Dec (#roc): "Equip the remote weapon stations on the CM32/33 vehicles with a T74 general-purpose machine gun each" (option 2: a
# mount point at the main gun). The Stryker M2 and Mk19 station models have one weapon point, so each card's station is its own turret row named
# with ' [shared mount]': runtime SharedMount.cs gives such a turret as many points as it has guns, copies of the main gun's point. The T74 is
# the CM-34's (ROC copy of the M240) with the CM-34's coax row (Order 0, priority 1, as the Dragoon M240) and its rounds. Added after FULL_LOAD.
COAX = {'cards': ['ROC CM-32', 'ROC CM-33'], 'gun': 'T74', 'from': 'ROC CM-34', 'tag': ' [shared mount]'}
# Tim Gery 3 Dec (#roc): "Add a T74 machine gun to the CM34IFV, bringing the total to two T74 machine guns." A second row of the same T74 weapon on
# the CM-34's standard and Full Load turrets, as the vanilla IL-76MD / Tu-95 twin GSh-23L tail turrets (one weapon row twice, one ammo row). The
# Dragoon turret has 2 weapon points, so both turrets get the ' [shared mount]' tag (SharedMount.cs). Added last in apply: no ROC ID moves.
TWIN_GUN = {'card': 'ROC CM-34', 'gun': 'T74'}
# Shawn 27 Nov 19:4x: ROC card art (runtime-qa/icons/FA_ROC_INF_<KEY>-Portrait.png, CardIcons.cs). Loadout variants (T112, Marine AT, Reserver
# Kestrel) show their base card's art; SF Snipers M107 and Marine Frogmen CQC keep the parent art until Shawn maps them.
PORTRAITS = {'ROC Reserver': 'RESERVER', 'ROC Reserver Kestrel': 'RESERVER', 'ROC Marine': 'MARINE', 'ROC Marine AT': 'MARINE',
             'ROC SF Snipers': 'SF_SNIPERS', 'ROC SF Section': 'SF_SECTION', 'ROC SF Scout': 'SF_SCOUT', 'ROC Marine Frogmen': 'MARINE_FROGMEN',
             'ROC Reserve Marine': 'RESERVE_MARINE', 'ROC Mech. Riflemen': 'MECH_RIFLEMEN', 'ROC Mech. Riflemen T112': 'MECH_RIFLEMEN',
             'ROC SF Snipers M107': 'SF_SNIPERS', 'ROC Marine Frogmen CQC': 'MARINE_FROGMEN',
             'ROC FGM-148 Team': 'FGM148_TEAM', 'ROC SMAW Team': 'SMAW_TEAM', 'ROC TOW-2A Team': 'TOW2A_TEAM',
             'ROC DMS Team': 'DMS_TEAM', 'ROC ASSC': 'ASSC', 'ROC Spike Team': 'FGM148_TEAM', 'ROC Kestrel ATGM Team': 'FGM148_TEAM', 'ROC ASSC Stand-off': 'ASSC'}   # Shawn 28 Nov 21:0x: ASSC card art (centre crop, no BROKEN ARROW mark)   # his 27 Nov DMS art (cards/DMS刺針.jpg), missed until 28 Nov 20:3x   # Shawn 28 Nov 19:5x: the real TOW-2A art   # Shawn 28 Nov 16:5x (TOW-2A file was a copy of the SMAW art: waiting)
# Shawn 28 Nov 16:5x: his infantry unit icons (runtime-qa/icons/FA_PLA_INF_ROC_<KEY>.png + _OUTLINE, seeded by ChinaUi; work/roc-20261125/inf-icons/make.py).
# Loadout variants show their base card's icon. SF Section: no file yet (keeps the vanilla Pararescue icon).
INF_ICONS = {'ROC ASSC': 'ASSC', 'ROC ASSC Stand-off': 'ASSC', 'ROC Marine': 'MARINE', 'ROC Marine AT': 'MARINE', 'ROC Mech. Riflemen': 'MECH_RIFLEMEN',
             'ROC Mech. Riflemen T112': 'MECH_RIFLEMEN', 'ROC Reserve Marine': 'RESERVE_MARINE', 'ROC Reserver': 'RESERVER',
             'ROC Reserver Kestrel': 'RESERVER', 'ROC Marine Frogmen': 'MARINE_FROGMEN', 'ROC Marine Frogmen CQC': 'MARINE_FROGMEN',
             'ROC SF Section': 'SF_SECTION'}   # Shawn 28 Nov 19:5x: SF Section icon; new Marine Frogmen icon (same file name)   # 20:4x: "Art for SF Snipers M107 and Marine Frogmen CQC: yes"
# Tim Gery, 15 Dec (#roc): Reserve Scout uses the USMC Scouts card (FA Scouts 726) for its unit icon.
VANILLA_ICONS = {'ROC SF Scout': 726}
ICONS = {'ROC CM-11': 'cm11', 'ROC CM-12': 'cm12', 'ROC CM-21': 'cm21', 'ROC CM-32': 'cm32', 'ROC CM-33': 'cm33', 'ROC CM-34': 'cm34',
         'ROC Antelope': 'antelope', 'ROC M41D': 'm41d', 'ROC Thunderbolt-2000': 'tb2000', 'ROC Kung Feng VI': 'kf6', 'ROC Tien Kung III': 'tk3',
         'ROC Land Sword II': 'lsw2', 'ROC M110A2': 'm110a2', 'ROC M60A3 TTS': 'm60a3', 'ROC Hsiung Feng IIE': 'hf2e', 'ROC MTWV': 'mtwv',
         'ROC UH-60M': 'uh60m', 'ROC AH-64E': 'ah64e', 'ROC AH-1W': 'ah1w', 'ROC EC225': 'ec225', 'ROC F-16A': 'f16a', 'ROC F-16V': 'f16v',
         'ROC F-5F': 'f5f', 'ROC F-CK-1': 'fck1', 'ROC Mirage 2000-5': 'mirage', 'ROC C-130HE': 'c130', 'ROC Chung Hsiang II': 'chx2'}
# Shawn 28 Nov 16:1x/16:18: card art of every ROC vehicle/aircraft with its own model (not the vanilla-model types AH-64E, F-16V, UH-60M, AH-1W),
# rendered from the model at vanilla card scale (runtime-qa/icons/FA_ROC_VEH_<SLUG>-Portrait.png, CardIcons.cs).
VEH_PORTRAITS = [n for n, s in ICONS.items() if s not in ('ah64e', 'f16v', 'uh60m', 'ah1w')]
SPEC_NAME = 'ROC Joint Arms Coastal'
# Shawn 28 Nov 12:2x: other languages 'ROCA JAB & ROCMC COC', Chinese the whole string (LangNames.cs WholeInChinese).
SPEC_UI = 'ROCA JAB & ROCN LCC 聯兵營及濱海作戰指揮部'   # Shawn 28 Nov 14:4x: other languages 'ROCA JAB & ROCN LCC', Chinese the whole string


def apply(t, g, ok, rec):
    U, S, SA, TA = t['Units'], t['SpecializationsJson'], t['SpecializationAvailabilitiesJson'], t['TransportAvailabilitiesJson']

    def rows(tab, **kw):
        return sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])

    ok(S[SPEC_TEMPLATE]['Name'] == 'USMC' and S[SPEC_TEMPLATE]['CountryId'] == 2, 'USMC spec template')
    # Shawn 28 Nov 03:3x: deck icon = his 'ROC DECK' emblem (runtime-qa/icons/FA_PLA_ROC_DECK.png, white on transparent, seeded by ChinaUi).
    spec = g.add('SpecializationsJson', S[SPEC_TEMPLATE], {'Name': SPEC_NAME, 'UIName': SPEC_UI, 'ShowInHangar': True, 'ContentMembership': -1, 'Icon': 'FA_PLA_ROC_DECK',
        'UIDescription': 'ROC TEST. Every card is a copy of a US unit: models, weapons and stats are placeholders.'})
    ok(spec == 60, ('ROC spec id', spec))
    res, dropped, unarmed, zero = {}, [], [], []
    for name, (hud, parent, phud, cost) in CARDS.items():
        p = U[parent]
        ok(p['HUDName'].strip() == phud and p.get('ContentMembership', -1) == -1 and p.get('DisplayInArmory') is not None, (name, 'parent', parent, p['HUDName']))
        ok(not any(u and name in (u.get('Name'), u.get('HUDName')) for u in U.values()), name + ' name free')
        d = dict(p)
        d.update({'Name': name, 'HUDName': hud, 'Cost': p['Cost'] if cost is None else cost, 'OriginalCost': 0, 'Description': None, 'OriginalName': None,
                  'DisplayInArmory': True, 'CountryId': 2})
        uid = g.add('Units', d)
        for tab, field, target in (('UnitArmorsJson', 'ArmorId', 'ArmorsJson'), ('UnitPropulsionsJson', 'MobilityId', 'MobilityJson')):
            for r in rows(tab, UnitId=parent):
                g.add(tab, r, {'UnitId': uid, field: g.add(target, t[target][r[field]], {'Name': f'{t[target][r[field]]["Name"]} {name}'})})
        for tab in ('UnitAbilitiesJson', 'SensorUnitsJson', 'TurretUnitsJson', 'WeaponAmmunitionsJson', 'SquadMembersJson'):
            for r in rows(tab, UnitId=parent): g.add(tab, r, {'UnitId': uid})
        armed = {r['WeaponId'] for r in rows('WeaponAmmunitionsJson', UnitId=parent)}
        for r in rows('SquadWeaponsJson', UnitId=parent):   # a vanilla squad-weapon row without an ammo row would make the game refuse all FA data
            if r['WeaponId'] in armed: g.add('SquadWeaponsJson', r, {'UnitId': uid})
            else: unarmed.append((name, r['Id'], r['WeaponId']))
        nopt = 0
        nmod = 0
        for m in rows('ModificationsJson', UnitId=parent):
            keep = []
            for o in rows('OptionsJson', ModificationId=m['Id']):
                if o.get('ReplaceUnitId'): dropped.append((name, o['Id'], o.get('UIName'), o['ReplaceUnitId']))   # would spawn the US swap unit
                else: keep.append(o)
            if not keep: continue
            nm = g.add('ModificationsJson', m, {'UnitId': uid}); nmod += 1
            for o in keep: g.add('OptionsJson', o, {'ModificationId': nm}); nopt += 1
        # A selectable turret weapon needs an ammo row on the unit (audit_mp_equipment); a vanilla parent may lack one (M1064A3 M121).
        # 0 rounds, the FA pattern for a mounted weapon that does not fire.
        tur = {r['TurretId'] for r in rows('TurretUnitsJson', UnitId=uid)} | {v for m in rows('ModificationsJson', UnitId=uid)
               for o in rows('OptionsJson', ModificationId=m['Id']) for k, v in o.items() if k.startswith('Turret') and k.endswith('Id') and isinstance(v, int) and v > 0}
        have = {r['WeaponId'] for r in rows('WeaponAmmunitionsJson', UnitId=uid)}
        wa0 = rows('WeaponAmmunitionsJson', UnitId=uid)
        for r in t['TurretWeaponsJson'].values():
            if r and r['TurretId'] in tur and r['WeaponId'] not in have and wa0:
                g.add('WeaponAmmunitionsJson', wa0[0], {'WeaponId': r['WeaponId'], 'Quantity': 0}); have.add(r['WeaponId']); zero.append((name, r['WeaponId']))
        n = CARD_LIMIT.get(name) or max([r['MaxAvailabilityXp0'] for r in rows('SpecializationAvailabilitiesJson', UnitId=parent)] or [4])
        sa = next(r for r in rows('SpecializationAvailabilitiesJson', SpecializationId=SPEC_TEMPLATE))
        g.add('SpecializationAvailabilitiesJson', sa, {'UnitId': uid, 'SpecializationId': spec, 'MaxAvailabilityXp0': n,
              'MaxAvailabilityXp1': 0, 'MaxAvailabilityXp2': 0, 'MaxAvailabilityXp3': 0})
        for tab in ('UnitAbilitiesJson', 'SensorUnitsJson', 'UnitArmorsJson', 'UnitPropulsionsJson', 'TurretUnitsJson', 'SquadMembersJson'):
            ok(len(rows(tab, UnitId=uid)) == len(rows(tab, UnitId=parent)), (name, tab, 'copied'))
        res[name] = {'unit': uid, 'hud': hud, 'parent': f'{phud} ({parent})', 'cost': U[uid]['Cost'], 'cards': n, 'options': nopt,
                     'men': len(rows('SquadMembersJson', UnitId=uid))}
    stage2 = squads(t, g, ok, res, rows)
    stage3 = vehicles(t, g, ok, res, rows)
    # Removed cards (Shawn 27 Nov 02:2x: "the CM-33 model quality is too poor, so just delete that unit"): the unit row stays, so every later
    # ROC unit ID is unchanged, but it leaves the ROC spec and the Armory and carries nobody.
    for name in REMOVED:
        uid = res[name]['unit']; res[name]['removed'] = True
        for r in rows('SpecializationAvailabilitiesJson', UnitId=uid): g.remove('SpecializationAvailabilitiesJson', r['Id'])
        g.put('Units', uid, {'DisplayInArmory': False})
        ok(not rows('SpecializationAvailabilitiesJson', UnitId=uid) and not t['Units'][uid]['DisplayInArmory'], (name, 'removed: no card, not in the Armory'))
    for name in TRANSPORT_ONLY:
        uid = res[name]['unit']; res[name]['transport_only'] = True
        for r in rows('SpecializationAvailabilitiesJson', UnitId=uid): g.remove('SpecializationAvailabilitiesJson', r['Id'])
    slots = {}   # base -> its loadout slot; a second variant of the same base adds an option to that slot (FGM-148 Team: Spike LR, Kestrel ATGM)
    for base, var, label in MERGES:
        bu, vu = res[base]['unit'], res[var]['unit']; res[var]['merged_into'] = base
        for r in rows('SpecializationAvailabilitiesJson', UnitId=vu): g.remove('SpecializationAvailabilitiesJson', r['Id'])
        g.put('Units', vu, {'IsUnitModification': True})
        tm, (to0, to1) = t['ModificationsJson'][815], (t['OptionsJson'][3347], t['OptionsJson'][3348])   # vanilla Mech. Engineers loadout slot
        ok(tm['UIName'] == 'Custom_Slot_Squad_loadout' and to0['ReplaceUnitId'] == 146 and to1['ReplaceUnitId'] == 708, 'loadout slot template')
        d = U[vu]['Cost'] - U[bu]['Cost'];ok(d >= 0, (var, 'costs less than', base))
        if base not in slots:
            ok(not rows('ModificationsJson', UnitId=bu, Type=7), (base, 'already has a loadout slot'))
            nm = g.add('ModificationsJson', tm, {'UnitId': bu, 'Name': 'Squad ' + base}); slots[base] = nm
            g.add('OptionsJson', to0, {'ModificationId': nm, 'Name': base + ' standard', 'ReplaceUnitId': bu, 'Cost': 0, 'Order': 0})
            res[base]['loadouts'] = [base]
        g.add('OptionsJson', to1, {'ModificationId': slots[base], 'Name': var, 'UIName': label, 'ReplaceUnitId': vu,
                                   'ReplaceUnitName': U[vu]['HUDName'], 'Cost': d, 'Order': len(res[base]['loadouts'])})
        res[base]['loadouts'].append(f'{var} (+{d})')
    for name, f in UNIT_SET.items(): g.put('Units', res[name]['unit'], f); res[name].update(f)
    for name, abl in UNIT_ABILITIES.items():
        ua = rows('UnitAbilitiesJson', UnitId=res[name]['unit'])
        for a_ in abl:
            ok(a_ in t['AbilitiesJson'] and not any(r['AbilityId'] == a_ for r in ua), (name, 'ability', a_))
            g.add('UnitAbilitiesJson', ua[0], {'AbilityId': a_})
        res[name]['abilities_added'] = abl
    for name, (old, new) in SENSOR_SET.items():
        su = [r for r in rows('SensorUnitsJson', UnitId=res[name]['unit']) if r['SensorId'] == old]
        ok(len(su) == 1 and new in t['SensorsJson'], (name, 'sensor link', old, '->', new))
        g.put('SensorUnitsJson', su[0]['Id'], {'SensorId': new}); res[name]['sensor'] = new
    # Shawn 28 Nov 03:3x: card icons of every ROC vehicle/aircraft that has its own model = white silhouettes rendered from that model
    # (work/roc-20261125/icons/roc_icons.py, runtime-qa/icons/FA_PLA_VEH_ROC_<SLUG>.png + _OUTLINE, seeded by ChinaUi).
    for name, slug in ICONS.items():
        g.put('Units', res[name]['unit'], {'ThumbnailFileName': 'FA_PLA_VEH_ROC_' + slug.upper()}); res[name]['icon'] = slug
    for name, key in INF_ICONS.items():
        g.put('Units', res[name]['unit'], {'ThumbnailFileName': 'FA_PLA_INF_ROC_' + key}); res[name]['icon'] = key.lower()
    for name, src in VANILLA_ICONS.items():
        ok(U[src]['ThumbnailFileName'] == 'US_SCOUTS-Label', (name, 'icon donor', src, U[src]['ThumbnailFileName']))
        g.put('Units', res[name]['unit'], {'ThumbnailFileName': U[src]['ThumbnailFileName']}); res[name]['icon'] = U[src]['ThumbnailFileName']
    for name in VEH_PORTRAITS:
        g.put('Units', res[name]['unit'], {'PortraitFileName': f"FA_ROC_VEH_{ICONS[name].upper()}-Portrait"}); res[name]['portrait'] = ICONS[name]
    for name, key in PORTRAITS.items():
        g.put('Units', res[name]['unit'], {'PortraitFileName': f'FA_ROC_INF_{key}-Portrait'}); res[name]['portrait'] = key
    for base, blabel, bpic, vars_ in VARIANTS:
        bu = res[base]['unit'];tm, to0 = t['ModificationsJson'][735], t['OptionsJson'][3111]   # vanilla Pantsir-S1 / Tor-M2KM unit-variant slot
        ok(tm['UIName'] == 'Custom_Slot_Unit_variant' and to0['ReplaceUnitId'] == 12, 'unit variant slot template')
        ok(not rows('ModificationsJson', UnitId=bu, Type=7), (base, 'already has a variant slot'))
        nm = g.add('ModificationsJson', tm, {'UnitId': bu, 'Name': 'UnitVariant ' + base})
        pic = lambda o: t['OptionsJson'][o]['OptionPicture']
        g.add('OptionsJson', to0, {'ModificationId': nm, 'Name': base + ' standard', 'UIName': blabel, 'ReplaceUnitId': bu, 'ReplaceUnitName': U[bu]['HUDName'],
                                   'Cost': 0, 'Order': 0, 'IsDefault': True, 'OptionPicture': pic(bpic), 'ThumbnailOverride': None, 'PortraitOverride': None})
        res[base]['variants'] = [f"{U[bu]['HUDName']} ({U[bu]['Cost']})"]
        for i, (var, label, vpic) in enumerate(vars_, 1):
            vu = res[var]['unit']; res[var]['merged_into'] = base
            for r in rows('SpecializationAvailabilitiesJson', UnitId=vu): g.remove('SpecializationAvailabilitiesJson', r['Id'])
            g.put('Units', vu, {'IsUnitModification': True, 'DisplayInArmory': True})
            d = U[vu]['Cost'] - U[bu]['Cost'];ok(d >= 0, (var, 'costs less than', base))
            g.add('OptionsJson', to0, {'ModificationId': nm, 'Name': var, 'UIName': label, 'ReplaceUnitId': vu, 'ReplaceUnitName': U[vu]['HUDName'],
                                       'Cost': d, 'Order': i, 'IsDefault': False, 'OptionPicture': pic(vpic), 'ThumbnailOverride': None, 'PortraitOverride': None})
            res[base]['variants'].append(f"{U[vu]['HUDName']} (+{d})")
    tm = next(m for m in t['ModificationsJson'].values() if m and m['UnitId'] == 22 and m.get('UIName') == 'Custom_Slot_Armor')   # Stryker ICV armour slot
    to = sorted((o for o in t['OptionsJson'].values() if o and o['ModificationId'] == tm['Id']), key=lambda o: o['Order'])
    to = to[:2]   # FA: base, SRAT2 ERA (+25), SRAT2 APS; the first two rows are the template (base + one kit)
    ok(t['ArmorsJson'][to[0]['ArmorId']]['KinArmorFront'] == 60 and to[1]['Cost'] > 0, ('Stryker ICV armour slot template', [o['ArmorId'] for o in to]))
    for name in ARMOR_KIT['cards']:
        u = res[name]['unit']; ua = rows('UnitArmorsJson', UnitId=u)
        ok(len(ua) == 1 and not rows('ModificationsJson', UnitId=u, UIName='Custom_Slot_Armor'), (name, 'one armour row, no armour slot yet'))
        base = ua[0]['ArmorId']; up = g.add('ArmorsJson', t['ArmorsJson'][base], ARMOR_KIT['values'])
        g.add('UnitArmorsJson', ua[0], {'UnitId': u, 'ArmorId': up})   # FA lists every option's armour row on the unit (Stryker ICV: 3 rows)
        nm = g.add('ModificationsJson', tm, {'UnitId': u, 'Name': 'Armor ' + name})
        g.add('OptionsJson', to[0], {'ModificationId': nm, 'Name': name + ' armour standard', 'ArmorId': base, 'Cost': 0, 'Order': 0})
        g.add('OptionsJson', to[1], {'ModificationId': nm, 'Name': name + ' add-on armour', 'UIName': ARMOR_KIT['label'], 'ArmorId': up,
                                     'Cost': ARMOR_KIT['cost'], 'Order': 1})
        res[name]['armor_kit'] = {'base': base, 'kit': up, 'cost': ARMOR_KIT['cost']}
    # Transports: every ROC infantry card may ride in every ROC ground vehicle or helicopter whose seats fit the squad.
    carriers = {r['UnitId'] for r in TA.values() if r}                            # units the game already uses as transports
    cars = [v['unit'] for v in res.values() if not v.get('removed') and U[v['unit']].get('InfantrySlots', 0) > 0 and U[v['unit']]['Type'] != 2
            and int(v['parent'].rsplit('(', 1)[1][:-1]) in carriers]
    # Tim Gery 5 Dec 08:4x (#roc): 'the Humvee GMV does not serve as a transport vehicle for the Infantry slot': it carries Recon-tab
    # squads only (CategoryType 0), as the vanilla GMV carries only Force Recon and Scout Snipers.
    recon_only = {res['ROC Humvee GMV']['unit']}
    fits = lambda c, v: U[c]['InfantrySlots'] >= v['men'] and (c not in recon_only or U[v['unit']]['CategoryType'] == 0)
    links = 0
    for v in res.values():
        if U[v['unit']]['Type'] != 2 or v.get('merged_into') or v.get('removed'): continue
        sa = rows('SpecializationAvailabilitiesJson', UnitId=v['unit'], SpecializationId=spec)[0]
        v['transports'] = [U[c]['HUDName'] for c in cars if fits(c, v)]
        for c in cars:
            if fits(c, v):
                g.add('TransportAvailabilitiesJson', next(iter(TA.values())), {'SpecializationAvailabilityId': sa['Id'], 'UnitId': c}); links += 1
    ok(sorted(r['UnitId'] for r in SA.values() if r and r['SpecializationId'] == spec) == sorted(v['unit'] for v in res.values() if not v.get('removed') and not v.get('merged_into') and not v.get('transport_only')), 'ROC spec = the ROC cards')
    ok(all(v['transports'] for v in res.values() if U[v['unit']]['Type'] == 2 and not v.get('merged_into') and not v.get('removed')), ('every ROC squad has a transport', [k for k, v in res.items() if U[v['unit']]['Type'] == 2 and not v.get('merged_into') and not v.get('removed') and not v.get('transports')]))
    # Verify VEH-only removal, every compatible infantry transport link, and the retained variants.
    transport_only = {res[n]['unit'] for n in TRANSPORT_ONLY}
    _cm21 = res['ROC CM-21']['unit']
    ok(U[_cm21]['InfantrySlots'] == 12 and U[res['ROC CM-22']['unit']]['InfantrySlots'] == U[189]['InfantrySlots'],
       ('CM-21 seats 12 (Tim 4 Dec); CM-22 keeps the M1064A3 seats', U[_cm21]['InfantrySlots']))
    # Tim Gery 5 Dec 04:4x: SF Section 7 men; every transport it had (CM-21, CM-32/33/34, AAV7) still seats it
    _sfs = res['ROC SF Section']
    _k1 = {t['AmmunitionsJson'][r['AmmunitionId']]['Id'] for r in t['WeaponAmmunitionsJson'].values() if r and r['UnitId'] >= 5000
           and t['WeaponsJson'][r['WeaponId']]['HUDName'].strip() == 'Kestrel-1'}
    _k1v = [(t['AmmunitionsJson'][i]['MinimalRange'], t['AmmunitionsJson'][i]['GroundRange'], t['AmmunitionsJson'][i]['LowAltRange'], t['AmmunitionsJson'][i]['TargetType']) for i in _k1]
    ok(len(_k1) == 1 and _k1v == [(10.0, 200.0, 75.0, 47)], ('Kestrel-1 20-400 m ground, 20-150 m helicopters, infantry target (Tim 9 Dec)', _k1v))
    ok([U[res[c]['unit']]['Cost'] for c in ('ROC SF Scout', 'ROC Reserver')] == [30, 35], ('Reserve Scout 30, Reserver 35 (Osama 30 Dec 2026)', [U[res[c]['unit']]['Cost'] for c in ('ROC SF Scout', 'ROC Reserver')]))
    ok([U[res[c]['unit']]['Cost'] for c in ('ROC Marine', 'ROC Marine AT')] == [70, 75], ('Marine 70, Marine AT 75 (Tim 13 Dec)', [U[res[c]['unit']]['Cost'] for c in ('ROC Marine', 'ROC Marine AT')]))
    _W = t['WeaponsJson']; _tw = res['ROC TOW-2A Team']['unit']; _twm = sorted((_W[m['PrimaryWeaponId']]['HUDName'].strip(), m['ModelFileName']) for m in rows('SquadMembersJson', UnitId=_tw))
    _twq = {_W[r['WeaponId']]['HUDName'].strip(): r['Quantity'] for r in rows('WeaponAmmunitionsJson', UnitId=_tw)}
    ok(U[_tw]['HUDName'] == 'Mobile AT Task Force' and U[_tw]['Cost'] == 75 and [w for w, _ in _twm] == ['Mk19 AGL'] + ['T74'] + ['T91'] * 4 + ['TOW-2A']
       and [f for w, f in _twm if w == 'Mk19 AGL'] == ['US_Army_M2'] and _twq.get('Mk19 AGL') == 192 and _twq.get('TOW-2A') == 6
       and (_twq.get('T91'), _twq.get('T74')) == (267, 400),
       ('Mobile AT Task Force 75: 4 T91, 1 T74, 1 TOW-2A, 1 Mk19 on its tripod, 7 men (Tim 20 Dec)', U[_tw]['HUDName'], U[_tw]['Cost'], _twm, _twq))
    _at = {c: sorted(_W[m['PrimaryWeaponId']]['HUDName'].strip() for m in rows('SquadMembersJson', UnitId=res[c]['unit'])) for c in ('ROC FGM-148 Team', 'ROC Kestrel ATGM Team')}
    ok(all(v == ['T91'] * 4 for v in _at.values()), ('FGM-148 / Kestrel ATGM Teams 4 T91, no M4A1 (Tim 13 Dec)', _at))
    print('ROC AT TEAMS T91', {c: res[c]['unit'] for c in _at})
    print('ROC MOBILE AT TASK FORCE', _tw, U[_tw]['HUDName'], U[_tw]['Cost'], _twm, _twq, res['ROC TOW-2A Team'].get('transports'))
    ok(U[res['ROC SF Section']['unit']]['Cost'] == 75, ('SF Section 75 pts (Tim 5 Dec 06:4x)', U[res['ROC SF Section']['unit']]['Cost']))
    _sfw = sorted((t['WeaponsJson'][r['WeaponId']]['HUDName'].strip(), r['Quantity'] * (t['AmmunitionsJson'][r['AmmunitionId']].get('HUDMultiplier') or 1) * len([m for m in rows('SquadMembersJson', UnitId=_sfs['unit']) if r['WeaponId'] in (m['PrimaryWeaponId'], m['SpecialWeaponId'])]))
                  for r in rows('WeaponAmmunitionsJson', UnitId=_sfs['unit']))
    ok([w for w, _ in _sfw] == ['APILAS', 'T75 SFAW', 'T91 CQC'] and dict(_sfw)['APILAS'] == 5, ('SF Section T91 CQC x4, T75 SFAW x3, APILAS x5 (Tim 9 Dec)', _sfw))
    print('ROC SF SECTION / FROGMEN CARDS', U[res['ROC SF Section']['unit']]['Cost'], [r['MaxAvailabilityXp0'] for r in rows('SpecializationAvailabilitiesJson', UnitId=res['ROC Marine Frogmen']['unit'])])
    # Tim Gery 5 Dec 06:3x/06:4x: Humvee GMV seats 7; 08:4x: Recon-tab squads only. Every Recon-tab ROC squad of 7 men or fewer may ride it.
    _gmv = U[res['ROC Humvee GMV']['unit']]
    _gsq = sorted(k for k, v in res.items() if 'Humvee GMV' in v.get('transports', []))
    ok(_gmv['InfantrySlots'] == 7 and _gsq and _gsq == sorted(k for k, v in res.items() if v.get('transports') and v['men'] <= 7 and U[v['unit']]['CategoryType'] == 0),
       ('Humvee GMV 7 seats, Recon-tab squads only', _gmv['InfantrySlots'], _gsq))
    ok(not [r for r in TA.values() if r and r['UnitId'] == _gmv['Id'] and U[SA[r['SpecializationAvailabilityId']]['UnitId']]['CategoryType'] != 0],
       'no Infantry-tab card lists the Humvee GMV as a transport')
    print('ROC HUMVEE GMV', _gmv['InfantrySlots'], {k: res[k]['men'] for k in _gsq})
    # Tim Gery 5 Dec 06:1x: Marine Frogmen CQC 7 men (5 T91 CQC, 2 M1014, 2 MGL-140, 5 M72A10 LAW, no flashbang)
    _fcq = res['ROC Marine Frogmen CQC']
    _W = t['WeaponsJson']; _nm = lambda w: _W[w]['HUDName'].strip() if w else None
    _fm = rows('SquadMembersJson', UnitId=_fcq['unit'])
    _fcq_kit = sorted((_nm(m['PrimaryWeaponId']), _nm(m['SpecialWeaponId'])) for m in _fm)
    ok(_fcq['men'] == 7 and _fcq_kit == sorted([('T91 CQC', 'MGL-140')] * 2 + [('T91 CQC', 'M72A10 LAW')] * 3 + [('M1014', 'M72A10 LAW')] * 2),
       ('Marine Frogmen CQC 7 men: 5 T91 CQC, 2 M1014, 2 MGL-140, 5 LAW, no flashbang', _fcq_kit, _fcq.get('transports')))
    print('ROC FROGMEN CQC', _fcq_kit, _fcq.get('transports'), {_nm(r['WeaponId']): r['Quantity'] for r in rows('WeaponAmmunitionsJson', UnitId=_fcq['unit'])})
    ok(_sfs['men'] == 7 and sorted(_sfs['transports']) == ['AAV7A1', 'CM-21', 'CM-32 Clouded Leopard', 'CM-33 Clouded Leopard', 'CM-34 Clouded Leopard', 'Humvee GMV'],
       ('SF Section 7 men, its 5 transports plus the 7-seat Humvee GMV (Tim 5 Dec 06:4x)', _sfs['men'], _sfs.get('transports')))
    _W = t['WeaponsJson']; _as = sorted(_W[m['PrimaryWeaponId']]['HUDName'].strip() for m in rows('SquadMembersJson', UnitId=res['ROC ASSC Stand-off']['unit']))
    _ak = sorted((_W[m['PrimaryWeaponId']]['HUDName'].strip(), _W[m['SpecialWeaponId']]['HUDName'].strip() if m['SpecialWeaponId'] else None) for m in rows('SquadMembersJson', UnitId=res['ROC ASSC']['unit']))
    _akq = {_W[r['WeaponId']]['HUDName'].strip(): r['Quantity'] for r in rows('WeaponAmmunitionsJson', UnitId=res['ROC ASSC']['unit'])}
    ok(sorted(p for p, _ in _ak) == ['T75 SFAW'] * 2 + ['T91 CQC'] * 5 and sorted(x for _, x in _ak) == sorted(['M1014'] * 2 + ['M72A10 LAW'] * 4 + ['Flashbang'])
       and _akq.get('M72A10 LAW') == 1, ('ASSC 5 T91 CQC, 2 T75 SFAW, 2 M1014, 4 LAW, 1 flashbang (Tim 9 Dec)', _ak, _akq))
    _asx = sorted(_W[m['SpecialWeaponId']]['HUDName'].strip() for m in rows('SquadMembersJson', UnitId=res['ROC ASSC Stand-off']['unit']) if m['SpecialWeaponId'])
    ok(_as == ['REPR-20'] * 2 + ['T75 SFAW'] * 2 + ['T91K1'] * 3 and _asx == ['Javelin', 'M203', 'M203'],
       ('ASSC Stand-off 3 T91K1 / 2 T75 SFAW / 2 REPR-20 + 2 M203 (M320 later), 1 FGM-148 (Tim 13 Dec)', _as, _asx))
    ok(all(U[u]['DisplayInArmory'] for u in transport_only), 'CM-21/32/33/34 and AAV7 remain visible transport units')
    ok(not any(r and r.get('UnitId') in transport_only for r in SA.values()), 'CM-21/CM-32 absent from VEH cards')
    for u in transport_only:
        expected = {r['Id'] for r in SA.values() if r and r['SpecializationId'] == spec
                    and U[r['UnitId']]['Type'] == 2 and U[u]['InfantrySlots'] >= res[U[r['UnitId']]['Name']]['men']}
        actual = {r['SpecializationAvailabilityId'] for r in TA.values() if r and r.get('UnitId') == u}
        ok(bool(expected) and actual == expected, (u, 'all compatible ROC infantry retain transport', expected, actual))
    cm32 = res['ROC CM-32']['unit']
    variants = [o for m in rows('ModificationsJson', UnitId=cm32, Type=7) for o in rows('OptionsJson', ModificationId=m['Id'])]
    for name in ARMOR_KIT['cards']:
        kit = [o for m in rows('ModificationsJson', UnitId=res[name]['unit'], UIName='Custom_Slot_Armor')
               for o in rows('OptionsJson', ModificationId=m['Id']) if o.get('UIName') == ARMOR_KIT['label']]
        ok(len(kit) == 1 and kit[0]['Cost'] == 10, (name, 'add-on armour costs 10', kit))
    rec['roc'] = {'spec': spec, 'cards': res, 'transports': [U[c]['HUDName'] for c in cars], 'transport_links': links,
                  'dropped_swap_options': dropped, 'skipped_squad_weapons_without_ammo': unarmed, 'zero_round_rows': zero, 'stage2': stage2, 'stage3': stage3, 'live_edits': []}
    # Tim Gery 1 Dec: replace ROC fighter pylon choices with complete PDF packages.
    from importlib.util import spec_from_file_location, module_from_spec
    air_spec = spec_from_file_location('roc_aircraft_loadouts', Path(__file__).with_name('aircraft_loadouts.py'))
    air = module_from_spec(air_spec); air_spec.loader.exec_module(air)
    air_late = air.apply(t, g, ok, rec, res)
    full_load(t, g, ok, res, rows)
    coax(t, g, ok, res, rows)
    # Tim Gery 2 Dec 20:3x: the CM-32 keeps only the M2 station. Removed last: g.add takes the lowest free ID, so an earlier removal would move later rows.
    for base in VARIANTS_OFF:
        for m in rows('ModificationsJson', UnitId=res[base]['unit'], Type=7):
            for o in rows('OptionsJson', ModificationId=m['Id']): g.remove('OptionsJson', o['Id'])
            g.remove('ModificationsJson', m['Id'])
        res[base]['variants'] = []
        ok(not rows('ModificationsJson', UnitId=res[base]['unit'], Type=7), (base, 'unit-variant slot left'))
    for base in LOADOUT_OFF:
        for m in rows('ModificationsJson', UnitId=res[base]['unit'], Type=7):
            for o in rows('OptionsJson', ModificationId=m['Id']): g.remove('OptionsJson', o['Id'])
            g.remove('ModificationsJson', m['Id'])
        res[base]['loadouts'] = []
        ok(not rows('ModificationsJson', UnitId=res[base]['unit'], Type=7), (base, 'loadout slot left'))
    for var, (base, cost) in SPLIT.items():
        vu, bu = res[var]['unit'], res[base]['unit']
        ok(U[vu]['IsUnitModification'] and not rows('SpecializationAvailabilitiesJson', UnitId=vu) and U[vu]['Type'] == U[bu]['Type'] == 2
           and res[var]['men'] == res[base]['men'], (var, 'split from', base))
        g.put('Units', vu, {'IsUnitModification': False, 'Cost': cost})
        for sa in rows('SpecializationAvailabilitiesJson', UnitId=bu):
            nsa = g.add('SpecializationAvailabilitiesJson', sa, {'UnitId': vu})
            for ta in rows('TransportAvailabilitiesJson', SpecializationAvailabilityId=sa['Id']):
                g.add('TransportAvailabilitiesJson', ta, {'SpecializationAvailabilityId': nsa})
        res[var].pop('merged_into', None); res[var].update(split_from=base, cost=cost, transports=res[base]['transports'])
        ok(U[vu]['Cost'] == cost and not U[vu].get('OriginalCost'), (var, 'card price', cost, U[vu]['Cost'], U[vu].get('OriginalCost')))
        ok(len(rows('SpecializationAvailabilitiesJson', UnitId=vu)) == 1 and len(rows('TransportAvailabilitiesJson', SpecializationAvailabilityId=rows('SpecializationAvailabilitiesJson', UnitId=vu)[0]['Id'])) == len(res[base]['transports']), (var, 'own card'))
    wan = [r for r in t['WeaponAmmunitionsJson'].values() if r and t['WeaponsJson'][r['WeaponId']]['HUDName'].strip() == 'Wan Chien']
    ok(wan and {r['AmmunitionId'] for r in wan} == {477}, ('Wan Chien rows fire round 477', {r['AmmunitionId'] for r in wan}))
    wa_ = g.add('AmmunitionsJson', t['AmmunitionsJson'][477], {'Name': 'ROC Wan Chien', **WAN_AMMO})
    for r in wan: g.put('WeaponAmmunitionsJson', r['Id'], {'AmmunitionId': wa_})
    res['ROC F-CK-1']['wan_chien_ammo'] = {'id': wa_, 'rows': len(wan), **WAN_AMMO}
    ok(t['AmmunitionsJson'][wa_]['HealthAOERadius'] * 2 == 200 and t['AmmunitionsJson'][477]['HealthAOERadius'] == 65, ('Wan Chien 200 m card blast; Kh-59MK2 477 keeps 65', t['AmmunitionsJson'][wa_]['HealthAOERadius']))
    m39 = [r for r in t['WeaponAmmunitionsJson'].values() if r and t['WeaponsJson'][r['WeaponId']]['HUDName'].strip() == 'M39A2 20mm']
    ok(m39 and {r['AmmunitionId'] for r in m39} == {295}, ('M39A2 rows fire round 295', {r['AmmunitionId'] for r in m39}))
    ma_ = g.add('AmmunitionsJson', t['AmmunitionsJson'][295], {'Name': 'ROC M39A2 20x102mm', **M39_AMMO})
    for r in m39: g.put('WeaponAmmunitionsJson', r['Id'], {'AmmunitionId': ma_})
    res['ROC F-5F']['m39_ammo'] = {'id': ma_, 'rows': len(m39), **M39_AMMO}
    _mw = t['WeaponsJson'][m39[0]['WeaponId']]; _mr = 100 / (4 * 1.0 + 95 * _mw['TimeBetweenShotsInBurst'])   # real rounds a second (no reload)
    ok(abs(t['AmmunitionsJson'][ma_]['Damage'] * _mr - 6.4) < 0.005 and t['AmmunitionsJson'][295]['Damage'] == 2.25,
       ('M39A2 6.4 damage a second (Tim 13 Dec); round 295 unchanged', t['AmmunitionsJson'][ma_]['Damage'], round(_mr, 4)))
    k91 = [w for w in t['WeaponsJson'].values() if w and w.get('HUDName', '').strip() == 'T91K1' and w['Id'] >= 2900000]
    rate = lambda w: 60 * w['MagazineSize'] / ((w['MagazineSize'] - 1) * w['TimeBetweenBurstsMin'] + w['MagazineReloadTimeMin'])
    _hx = lambda w: {(A_['HUDMultiplier'] or 1, A_['Damage']) for r in t['WeaponAmmunitionsJson'].values() if r and r['WeaponId'] == w['Id'] for A_ in [t['AmmunitionsJson'][r['AmmunitionId']]]}
    _dps = lambda w: [(m, d, round(rate(w) * m, 2), round(rate(w) / 60 * d, 3)) for m, d in _hx(w)]   # (HUDx, damage, card rate, DPS)
    # Card rates here; the damage (Tim 9 Dec 13:xx, DPS 0.45 / 0.45 / 1 / 1 / 1.35) comes after every other ROC row: tools/roc/rifle_damage_1209.py.
    ok(len(k91) == 1 and [x[2] for x in _dps(k91[0])] == [45.0], ('T91K1 card rate 45 (Tim 9 Dec)', _dps(k91[0]) if k91 else k91))
    t112 = [w for w in t['WeaponsJson'].values() if w and w['Id'] >= 2900000 and w.get('HUDName', '').strip() in ('T-112', 'T112')]
    ok(len(t112) == 1 and [x[2] for x in _dps(t112[0])] == [45.0], ('T-112 card rate 45 (Tim 9 Dec)', [_dps(w) for w in t112]))
    rw = {w['HUDName'].strip(): w for w in t['WeaponsJson'].values() if w and w['Id'] >= 2900000 and w.get('HUDName', '').strip() in ('REPR-20', 'T75 SFAW')}
    ok(len(rw) == 2 and [x[2] for x in _dps(rw['REPR-20'])] == [17.0] and [x[2] for x in _dps(rw['T75 SFAW'])] == [87.0],
       ('REPR-20 card rate 17, T75 SFAW card rate 87 (Tim 9 Dec)', {k: _dps(w) for k, w in rw.items()}))
    m41 = [w for w in t['WeaponsJson'].values() if w and w['Id'] >= 2900000 and w.get('HUDName', '').strip() == 'M32K1 76mm']
    ok(m41 and all(w['CanShootOnTheMove'] is False for w in m41) and t['WeaponsJson'][321]['CanShootOnTheMove'] is True, ('M41D M32K1 stops to fire; PT-76 321 still fires on the move', [(w['Id'], w['CanShootOnTheMove']) for w in m41]))
    dmr = [w for w in t['WeaponsJson'].values() if w and w['Id'] >= 2900000 and w.get('HUDName', '').strip() == 'T112 DMR']
    ok(len(dmr) == 1 and [x[2] for x in _dps(dmr[0])] == [17.0], ('T112 DMR card rate 17 (Tim 9 Dec)', _dps(dmr[0]) if dmr else dmr))
    for c in ('ROC Reserve Marine', 'ROC SMAW Team'):
        _st = [(r['Quantity'], t['AmmunitionsJson'][r['AmmunitionId']]['HUDName'].strip()) for r in rows('WeaponAmmunitionsJson', UnitId=res[c]['unit'], WeaponId=65)]
        _cm = [m for m in rows('SquadMembersJson', UnitId=res[c]['unit']) if m['SpecialWeaponId'] == 65]
        ok(_st == [(2, 'FIM-92F Stinger')] and len(_cm) == 1 and _cm[0]['PrimaryWeaponId'] != 65, (c, 'one FIM-92F carrier, 2 rounds (Tim 9 Dec)', _st, len(_cm)))
    ok([t['Units'][res[c]['unit']]['Cost'] for c in ('ROC SF Snipers', 'ROC SF Snipers M107')] == [50, 65], ('ROC SF Snipers 50 / M107 65', [t['Units'][res[c]['unit']]['Cost'] for c in ('ROC SF Snipers', 'ROC SF Snipers M107')]))
    def _ammo(card, wname): return {r['AmmunitionId'] for r in rows('WeaponAmmunitionsJson', UnitId=res[card]['unit']) if t['WeaponsJson'][r['WeaponId']]['HUDName'].strip() == wname}
    _A = t['AmmunitionsJson']; _r = lambda ids: sorted({(_A[i]['HealthAOERadius'], _A[i]['StressAOERadius']) for i in ids})
    _tc1, _tc2 = _ammo('ROC Antelope', 'TC-1L'), _ammo('ROC Land Sword II', 'TC-2 SAM')
    _users = {r['UnitId'] for r in t['WeaponAmmunitionsJson'].values() if r and r['AmmunitionId'] in _tc1 | _tc2}
    ok(_r(_tc1) == [(17.5, 17.5)] and _r(_tc2) == [(22.5, 22.5)] and _users == {res['ROC Antelope']['unit'], res['ROC Land Sword II']['unit']}
       and (_A[464]['HealthAOERadius'], _A[465]['HealthAOERadius']) == (15.0, 15.0),
       ('TC-1L 35 m / TC-2 SAM 45 m card blast, own rows only; AMRAAM 464, AIM-9 465 unchanged', _r(_tc1), _r(_tc2), _users))
    ok(sorted({(_A[i]['MaxSpeed'], _A[i]['Acceleration']) for i in _tc2}) == [(1.25 * _A[464]['MaxSpeed'], 1.25 * _A[464]['Acceleration'])] == [(750.0, 375.0)],
       ('TC-2 SAM 25% faster than the SLAMRAAM AMRAAM 464 (Tim 5 Dec): 2700 vs 2160 on the card', sorted({(_A[i]['MaxSpeed'], _A[i]['Acceleration']) for i in _tc2})))
    lt = [t['AmmunitionsJson'][r['AmmunitionId']] for r in rows('WeaponAmmunitionsJson', UnitId=res['ROC Thunderbolt-2000']['unit']) if t['WeaponsJson'][r['WeaponId']]['HUDName'] == 'MK30 180mm']
    ok([(a['HUDName'], a['GroundRange'], a['SupplyCost'], a['ResupplyTime']) for a in lt] == [('180mm HE', 2300.0, 280.0, 18.0)], ('Thunderbolt-2000 180mm range / supply / resupply time', lt))
    mk30 = [t['WeaponsJson'][r['WeaponId']] for r in rows('WeaponAmmunitionsJson', UnitId=res['ROC Thunderbolt-2000']['unit']) if t['WeaponsJson'][r['WeaponId']]['HUDName'] == 'MK30 180mm']
    ok([(w['MagazineSize'], w['TimeBetweenBurstsMin'], w['TimeBetweenBurstsMax'], w['ShortGroundAttackBurst'], w['NormalGroundAttackBurst'], w['LongGroundAttackBurst']) for w in mk30] == [(27, 1.0, 1.0, 9, 18, 27)]
       and [(w['MagazineSize'], w['TimeBetweenBurstsMin'], w['TimeBetweenBurstsMax'], w['ShortGroundAttackBurst'], w['NormalGroundAttackBurst'], w['LongGroundAttackBurst'])
            for r in rows('WeaponAmmunitionsJson', UnitId=res['ROC Thunderbolt-2000']['unit']) for w in [t['WeaponsJson'][r['WeaponId']]] if w['HUDName'] == 'MK15 117mm'] == [(60, 1.0, 1.0, 20, 40, 60)]
       and t['WeaponsJson'][92]['TimeBetweenBurstsMin'] == 0.3 and t['WeaponsJson'][92]['LongGroundAttackBurst'] == 40
       and t['WeaponsJson'][263]['TimeBetweenBurstsMin'] == 2.0 and t['AmmunitionsJson'][15]['ResupplyTime'] == 30.0, ('MK30 180mm salvos 9/18/27 and MK15 117mm 20/40/60 at 1 s; Grad 92, M270 263 and 227mm HE 15 unchanged', mk30))
    ok(all([r['MaxAvailabilityXp0'] for r in rows('SpecializationAvailabilitiesJson', UnitId=res[c]['unit'])] == [n] for c, n in CARD_LIMIT.items() if c not in REMOVED), ('ROC card limits', CARD_LIMIT))
    _kf = [t['WeaponsJson'][r['WeaponId']] for r in rows('WeaponAmmunitionsJson', UnitId=res['ROC Kung Feng VI']['unit'])]
    _kv = [(w['MagazineSize'], w['TimeBetweenBurstsMin'], w['TimeBetweenBurstsMax'], w['ShortGroundAttackBurst'], w['NormalGroundAttackBurst'], w['LongGroundAttackBurst']) for w in _kf]
    ok(_kv == [(45, 1.0, 1.0, 15, 30, 45)] * 2 and t['WeaponsJson'][92]['LongGroundAttackBurst'] == 40, ('Kung Feng VI salvos 15/30/45 at 1 s, HE and WP (Tim 5 Dec); Grad 92 unchanged', _kv))
    ok({t['WeaponsJson'][r['WeaponId']]['AudioPreset'] for r in m39} == {t['WeaponsJson'][241]['AudioPreset']} == {'WEAPON_SOUND_PRESET_AIR_PLANEGUN_GSH301'} and t['WeaponsJson'][88]['AudioPreset'] == 'WEAPON_SOUND_PRESET_AIR_PLANEGUN_M61', 'M39A2 fires with the GSh-30-1 sound; vanilla M61 88 keeps its own')
    ok([(r['Quantity'], t['AmmunitionsJson'][r['AmmunitionId']].get('HUDMultiplier')) for r in m39] == [(56, 10)], ('F-5F M39A2 560 card rounds', [r['Quantity'] for r in m39]))
    ab = t['AbilitiesJson'][RESUPPLY['ability']]; ok(ab.get('ResupplyPoints') == 250, ('resupply row 109 = 250 points', ab.get('ResupplyPoints')))
    for card in RESUPPLY['cards']:
        u = res[card]['unit']
        aopts = [o for m in rows('ModificationsJson', UnitId=u) for o in rows('OptionsJson', ModificationId=m['Id'])]
        ok(aopts and all(not o.get('Ability3Id') for o in aopts), (card, 'ability slot 3 free on every option', [o.get('Ability3Id') for o in aopts]))
        for o in aopts: g.put('OptionsJson', o['Id'], {'Ability3Id': RESUPPLY['ability']})
        sup = [r for r in rows('UnitAbilitiesJson', UnitId=u) if t['AbilitiesJson'][r['AbilityId']].get('ResupplyPoints')]
        ok(len(sup) == 1, (card, 'one supply ability link', [r['AbilityId'] for r in sup]))
        g.put('UnitAbilitiesJson', sup[0]['Id'], {'AbilityId': RESUPPLY['ability']})
        res[card]['resupply'] = RESUPPLY['ability']
    a0, a1 = t['AbilitiesJson'][SPRINT['from']], t['AbilitiesJson'][SPRINT['to']]
    ok(a1.get('IsInfantrySprint') and [k for k in set(a0) | set(a1) if k not in ('Id', 'Name') and a0.get(k) != a1.get(k)] == ['IsInfantrySprint'],
       ('sprint row = smoke row + sprint only', SPRINT))
    for card in SPRINT['cards']:
        ua = [r for r in rows('UnitAbilitiesJson', UnitId=res[card]['unit']) if r['AbilityId'] == SPRINT['from']]
        ok(len(ua) == 1, (card, 'one no-sprint ability link', ua))
        for r in ua: g.put('UnitAbilitiesJson', r['Id'], {'AbilityId': SPRINT['to']})
        res[card]['sprint'] = True
    for card, sets in FUEL_SET.items():
        for key, f in sets.items():
            hit = [r['MobilityId'] for r in rows('UnitPropulsionsJson', UnitId=res[card]['unit']) if f' {key} ' in t['MobilityJson'][r['MobilityId']]['Name']]
            ok(len(hit) == 1 and hit[0] >= 2900000 and all(r['UnitId'] == res[card]['unit'] for r in t['UnitPropulsionsJson'].values() if r and r['MobilityId'] == hit[0]),
               (card, 'own mobility row', key, hit))
            for m in hit: g.put('MobilityJson', m, f)
            res[card].setdefault('fuel', {})[key] = f
    ls, uid = LIGHT_STRIKE, res[LIGHT_STRIKE['card']]['unit']
    ok(t['AmmunitionsJson'][ls['ammo']]['HUDName'] == 'Mk77 750lb', 'Mk77 round 300')
    opt = [o for m in rows('ModificationsJson', UnitId=uid, Type=3) for o in rows('OptionsJson', ModificationId=m['Id']) if o['UIName'].startswith('Light Strike:')]
    ok(len(opt) == 1, ('one F-5F Light Strike option', opt)); opt = opt[0]
    old_tids = {opt[f'Turret{s}Id'] for s in ls['slots']}
    ba = g.add('AmmunitionsJson', t['AmmunitionsJson'][ls['ammo']], {'Name': 'ROC Bomb 340kg BLU-1 Napalm', 'HUDName': 'BLU-1 750lb'})
    blu = {}
    for q, (wid, tid) in ls['packs'].items():
        tw = rows('TurretWeaponsJson', TurretId=tid); ok(len(tw) == 1 and tw[0]['WeaponId'] == wid, ('Mk77 pylon', q, tw))
        ok({r['AmmunitionId'] for r in t['WeaponAmmunitionsJson'].values() if r and r['WeaponId'] == wid} == {ls['ammo']}, ('Mk77 weapon fires 300', wid))
        nw = g.add('WeaponsJson', t['WeaponsJson'][wid], {'Name': f'ROC Bomb BLU-1 x{q}', 'HUDName': 'BLU-1 Firebomb'})
        nt = g.add('TurretsJson', t['TurretsJson'][tid], {'Name': f'ROC PylonTurret BLU-1 x{q}'})
        g.add('TurretWeaponsJson', tw[0], {'TurretId': nt, 'WeaponId': nw})
        g.add('TurretUnitsJson', rows('TurretUnitsJson', UnitId=uid)[0], {'UnitId': uid, 'TurretId': nt, 'Order': 0})
        g.add('WeaponAmmunitionsJson', rows('WeaponAmmunitionsJson', UnitId=uid)[0], {'UnitId': uid, 'WeaponId': nw, 'AmmunitionId': ba, 'Quantity': q})
        blu[q] = (nw, nt)
    g.put('OptionsJson', opt['Id'], {**{f'Turret{s}Id': blu[q][1] for s, q in ls['slots'].items()}, 'UIName': ls['ui'], 'OptionPicture': ls['picture'],
                                     'Cost': ls['aim9'] + sum(ls['slots'].values()) * ls['per_bomb']})
    # The Mk82 pylon and round were used only by this package: drop the F-5F's now-unused links.
    others = {o[f] for m in rows('ModificationsJson', UnitId=uid) for o in rows('OptionsJson', ModificationId=m['Id']) for f in o if f.startswith('Turret') and o[f]}
    for tid in old_tids - others:
        for r in rows('TurretUnitsJson', UnitId=uid, TurretId=tid): g.remove('TurretUnitsJson', r['Id'])
        for w in [r['WeaponId'] for r in rows('TurretWeaponsJson', TurretId=tid)]:
            if not any(r['WeaponId'] == w for x in others for r in rows('TurretWeaponsJson', TurretId=x)):
                for r in rows('WeaponAmmunitionsJson', UnitId=uid, WeaponId=w): g.remove('WeaponAmmunitionsJson', r['Id'])
    o2, got = t['OptionsJson'][opt['Id']], {}
    for f in [f for f in o2 if f.startswith('Turret') and o2[f]]:
        ok(bool(rows('TurretUnitsJson', UnitId=uid, TurretId=o2[f])), ('Light Strike turret on F-5F', f))
        for r in rows('TurretWeaponsJson', TurretId=o2[f]):
            wa = rows('WeaponAmmunitionsJson', UnitId=uid, WeaponId=r['WeaponId']); ok(len(wa) == 1, ('one ammo row', r['WeaponId']))
            hud = t['WeaponsJson'][r['WeaponId']]['HUDName']; got[hud] = got.get(hud, 0) + wa[0]['Quantity']
    ok(got == {'Sidewinder': 2, 'BLU-1 Firebomb': 4} and o2['Cost'] == 105, ('Light Strike readback', got, o2['Cost']))
    res[ls['card']]['light_strike'] = {'option': opt['Id'], 'stores': got, 'cost': o2['Cost'], 'ammo': ba, 'weapons': blu}
    for card, ab in RADAR_ADD.items():
        u = res[card]['unit']; A_ = t['AbilitiesJson'][ab]
        ok(A_['Name'] == 'Radar LongRange Static' and A_['IsRadar'] and not rows('UnitAbilitiesJson', UnitId=u), (card, 'radar', ab, rows('UnitAbilitiesJson', UnitId=u)))
        mse = [r['AbilityId'] for r in rows('UnitAbilitiesJson', UnitId=448)]; ok(mse == [ab], ('PAC-3 MSE radar', mse))
        g.add('UnitAbilitiesJson', rows('UnitAbilitiesJson', UnitId=448)[0], {'UnitId': u, 'AbilityId': ab})
        res[card]['radar'] = A_['Name']
    for card, src in SQUAD_MODELS_FROM.items():
        mine, theirs = rows('SquadMembersJson', UnitId=res[card]['unit']), rows('SquadMembersJson', UnitId=res[src]['unit'])
        ok(len(mine) == len(theirs), (card, 'same head count as', src))
        for m, r in zip(mine, theirs): g.put('SquadMembersJson', m['Id'], {'ModelFileName': r['ModelFileName'], 'DeathPriority': r['DeathPriority']})
    sm = SMOKE_ADD; M_, O_, AB_ = t['ModificationsJson'], t['OptionsJson'], t['AbilitiesJson']
    ok(M_[sm['mod']]['UIName'] == 'Custom_Slot_Smoke_launchers' and O_[sm['none']]['Ability1Id'] == 4 and O_[sm['smoke']]['Ability1Id'] == 2000209
       and AB_[sm['ability']]['IsSmoke'] and AB_[sm['ability']]['SmokeAmmunitionId'] == AB_[2000209]['SmokeAmmunitionId'], 'smoke slot donor')
    ua_t = next(r for r in t['UnitAbilitiesJson'].values() if r)
    for card in sm['cards']:
        u = res[card]['unit']
        ok(not rows('UnitAbilitiesJson', UnitId=u) and not any(m['UIName'] == 'Custom_Slot_Smoke_launchers' for m in rows('ModificationsJson', UnitId=u))
           and not any(o.get(f'Ability{i}Id') for m in rows('ModificationsJson', UnitId=u) for o in rows('OptionsJson', ModificationId=m['Id']) for i in (1, 2, 3)), (card, 'no abilities yet'))
        mid = g.add('ModificationsJson', M_[sm['mod']], {'UnitId': u, 'Name': f'ROC smoke {card}', 'Order': len(rows('ModificationsJson', UnitId=u))})
        g.add('OptionsJson', O_[sm['none']], {'ModificationId': mid, 'Name': f'ROC smoke {card} none', 'IsDefault': True})
        g.add('OptionsJson', O_[sm['smoke']], {'ModificationId': mid, 'Name': f'ROC smoke {card} smoke', 'Ability1Id': sm['ability'], 'Cost': sm['cost']})
        for a in (4, sm['ability']): g.add('UnitAbilitiesJson', ua_t, {'UnitId': u, 'AbilityId': a})
        res[card]['smoke_option'] = sm['cost']
    for card, hud in GUN_OFF.items():
        u = res[card]['unit']; tids = {r['TurretId'] for r in rows('TurretUnitsJson', UnitId=u)}
        tw_ = [r for r in t['TurretWeaponsJson'].values() if r and r['TurretId'] in tids and t['WeaponsJson'][r['WeaponId']]['HUDName'].strip() == hud]
        ok(len(tw_) == 1 and tw_[0]['TurretId'] >= 2900000 and all(r['UnitId'] == u for r in t['TurretUnitsJson'].values() if r and r['TurretId'] == tw_[0]['TurretId']), (card, 'own turret link', hud, tw_))
        g.remove('TurretWeaponsJson', tw_[0]['Id'])
        for r in rows('WeaponAmmunitionsJson', UnitId=u, WeaponId=tw_[0]['WeaponId']): g.remove('WeaponAmmunitionsJson', r['Id'])
        ok(not any(t['WeaponsJson'][r['WeaponId']]['HUDName'].strip() == hud for r in rows('WeaponAmmunitionsJson', UnitId=u)), (card, hud, 'left'))
    for card, pat in ARMOR_OFF.items():
        slot = [m for m in rows('ModificationsJson', UnitId=res[card]['unit']) if m['UIName'] == 'Custom_Slot_Armor']; ok(len(slot) == 1, (card, 'one armour slot'))
        os_ = rows('OptionsJson', ModificationId=slot[0]['Id']); gone = [o for o in os_ if pat in (o['UIName'] or '')]
        ok(len(gone) == 1 and len(os_) == 2, (card, 'armour options', [o['UIName'] for o in os_]))
        g.remove('OptionsJson', gone[0]['Id'])
        left = rows('OptionsJson', ModificationId=slot[0]['Id']); g.put('OptionsJson', left[0]['Id'], {'IsDefault': True})
        res[card]['armour_options'] = [left[0]['UIName']]
    for card, gun, tmpl, f, n in ROUND_ADD:
        u = res[card]['unit']; wa = [r for r in rows('WeaponAmmunitionsJson', UnitId=u) if t['WeaponsJson'][r['WeaponId']]['HUDName'].strip() == gun]
        ok(wa and len({r['WeaponId'] for r in wa}) == 1 and not any(t['AmmunitionsJson'][r['AmmunitionId']]['HUDName'].strip() == f['HUDName'] for r in wa)
           and (t['AmmunitionsJson'][tmpl].get('HUDMultiplier') or 1) == 1, (card, gun, 'one gun, no', f['HUDName'], 'yet'))
        aid = g.add('AmmunitionsJson', t['AmmunitionsJson'][tmpl], f)
        g.add('WeaponAmmunitionsJson', wa[0], {'AmmunitionId': aid, 'Quantity': n})
        res[card].setdefault('rounds_added', {})[f['HUDName']] = {'ammo': aid, 'rounds': n, **{k: v for k, v in f.items() if k not in ('Name', 'HUDName')}}
    for name, kit in ARMOR_ADD.items():
        u = res[name]['unit']; ua = rows('UnitArmorsJson', UnitId=u)
        slot = [m for m in rows('ModificationsJson', UnitId=u) if any(o.get('ArmorId') for o in rows('OptionsJson', ModificationId=m['Id']))]
        ok(len(slot) == 1 and len(rows('OptionsJson', ModificationId=slot[0]['Id'])) == 1, (name, 'one armour slot with one option', [m['UIName'] for m in slot]))
        cur = rows('OptionsJson', ModificationId=slot[0]['Id'])[0]; ok(cur['IsDefault'] and any(r['ArmorId'] == cur['ArmorId'] for r in ua), (name, 'default armour option'))
        b = t['ArmorsJson'][cur['ArmorId']]
        up = g.add('ArmorsJson', b, {'Name': b['Name'] + ' ' + kit['label'], **kit['values']})
        g.add('UnitArmorsJson', ua[0], {'UnitId': u, 'ArmorId': up})   # FA lists every option's armour row on the unit
        g.add('OptionsJson', cur, {'Name': name + ' ' + kit['label'], 'UIName': kit['label'], 'ArmorId': up, 'Cost': cur['Cost'] + kit['cost'],
                                   'IsDefault': False, 'Order': cur['Order'] + 1})
        res[name]['armor_add'] = {'slot': slot[0]['UIName'], 'base': cur['ArmorId'], 'kit': up, 'cost': f"+{kit['cost']} ({cur['Cost']} -> {cur['Cost'] + kit['cost']})", **kit['values']}
    tw2 = TWIN_GUN; u = res[tw2['card']]['unit']; T_, W_ = t['TurretsJson'], t['WeaponsJson']
    for r in rows('TurretUnitsJson', UnitId=u):
        tid = r['TurretId']; tw_ = rows('TurretWeaponsJson', TurretId=tid); gun = [x for x in tw_ if W_[x['WeaponId']]['HUDName'].strip() == tw2['gun']]
        if not gun: continue
        ok(len(gun) == 1 and len(tw_) == 2 and {x['UnitId'] for x in t['TurretUnitsJson'].values() if x and x['TurretId'] == tid} == {u}, (tw2['card'], 'own turret, one', tw2['gun'], tid))
        g.put('TurretsJson', tid, {'Name': T_[tid]['Name'] + COAX['tag']})
        g.add('TurretWeaponsJson', gun[0], {})
        ws = [W_[x['WeaponId']]['HUDName'].strip() for x in rows('TurretWeaponsJson', TurretId=tid)]
        ok(ws.count(tw2['gun']) == 2 and len(ws) == 3, (tw2['card'], 'turret guns', tid, ws))
        res[tw2['card']].setdefault('twin_gun', {})[tid] = ws
    ok(len(res[tw2['card']].get('twin_gun', {})) == 2, (tw2['card'], 'standard and Full Load turrets both get the second', tw2['gun']))
    for name in BASE_ARMOR['cards']:
        u = res[name]['unit']; kit = res[name]['armor_kit']; A_ = t['ArmorsJson']
        std = [o for m in rows('ModificationsJson', UnitId=u, UIName='Custom_Slot_Armor') for o in rows('OptionsJson', ModificationId=m['Id']) if o['ArmorId'] == kit['base']]
        ok(len(std) == 1 and std[0]['UIName'] == 'Custom_Option_Default' and std[0]['Order'] == 0 and A_[kit['base']]['Name'].endswith(name)
           and {x['UnitId'] for x in t['UnitArmorsJson'].values() if x and x['ArmorId'] == kit['base']} == {u}, (name, 'own default armour row', kit['base']))
        was = {k: A_[kit['base']][k] for k in BASE_ARMOR['values']}
        g.put('ArmorsJson', kit['base'], BASE_ARMOR['values'])
        ok({k: A_[kit['base']][k] for k in BASE_ARMOR['values']} == BASE_ARMOR['values'] and all(A_[kit['kit']][k] == v for k, v in ARMOR_KIT['values'].items()),
           (name, 'base armour readback, add-on kit unchanged'))
        res[name]['base_armor'] = {'row': kit['base'], 'was': was, 'now': BASE_ARMOR['values']}
    air_late()   # aircraft loadouts added after 1 Dec (F-16V Super Air Superiority): last, so no ROC option ID moves
    global AIR_STAGE; AIR_STAGE = air_late   # later loadout stages, called by roc_hook.py after every other ROC script (F-5E Strike, Tim 5 Dec)
    hg = UPGRADE_ADD; u = res[hg['card']]['unit']; M_, O_ = t['ModificationsJson'], t['OptionsJson']
    ok(M_[hg['mod']]['UIName'] == 'Custom_Slot_Modernization' and O_[hg['option']]['ModificationId'] == hg['mod'] and t['Units'][u]['Stealth'] == 1.0
       and not any(o.get('StealthOverride') for m in rows('ModificationsJson', UnitId=u) for o in rows('OptionsJson', ModificationId=m['Id'])), (hg['card'], 'upgrade slot template, stealth 1.0, no stealth option yet'))
    blank = {k: (False if isinstance(v, bool) else 0 if isinstance(v, (int, float)) else None) for k, v in O_[hg['option']].items() if k != 'Id'}
    mid = g.add('ModificationsJson', M_[hg['mod']], {'UnitId': u, 'Name': f"ROC {hg['label']} {hg['card']}", 'Order': 1 + max(m['Order'] for m in rows('ModificationsJson', UnitId=u))})
    g.add('OptionsJson', blank, {'ModificationId': mid, 'Name': f"ROC {hg['label']} {hg['card']} none", 'UIName': 'Custom_Option_Default', 'OptionPicture': 'EMPTY', 'Order': 0, 'IsDefault': True})
    up = g.add('OptionsJson', blank, {'ModificationId': mid, 'Name': f"ROC {hg['label']} {hg['card']}", 'UIName': hg['label'], 'OptionPicture': hg['picture'], 'Order': 1,
                                      'Cost': hg['cost'], **hg['fields']})
    ok(O_[up]['StealthOverride'] == 0.8 and O_[up]['Cost'] == 20 and not any(O_[up].get(f) for f in ('ArmorId', 'MobilityId', 'MainSensorId', 'Turret0Id', 'Ability1Id', 'Ability2Id', 'Ability3Id', 'ReplaceUnitId')),
       (hg['card'], hg['label'], 'option readback'))
    res[hg['card']]['upgrade_add'] = {'slot': mid, 'option': up, 'label': hg['label'], 'cost': hg['cost'], **hg['fields']}
    co = ECM_COATING; u = res[co['card']]['unit']; A_ = t['AbilitiesJson']
    slot = [m for m in rows('ModificationsJson', UnitId=u) if m['UIName'] == 'Custom_Slot_ECM']; ok(len(slot) == 1, (co['card'], 'one ECM slot'))
    os_ = rows('OptionsJson', ModificationId=slot[0]['Id']); pod = [o for o in os_ if o.get('Ability1Id')]; ua = rows('UnitAbilitiesJson', UnitId=u)
    base = [r['AbilityId'] for r in ua if A_[r['AbilityId']].get('IsDefault') and 0 < (A_[r['AbilityId']].get('ECMAccuracyMultiplier') or 0) < 1]
    ok(len(os_) == 2 and len(pod) == 1 and len(base) == 1 and t['Units'][u]['Stealth'] == 1.0, (co['card'], 'ECM slot: default + pod, one default ECM ability'))
    pa = A_[pod[0]['Ability1Id']]; shape = lambda a: {k: v for k, v in a.items() if k not in ('Id', 'Name', 'ECMAccuracyMultiplier')}
    def ecm_row(mult):   # ability-row reuse: an existing row equal to the pod's except for its ECM
        same = sorted(i for i, a in A_.items() if a and shape(a) == shape(pa) and abs(a['ECMAccuracyMultiplier'] - mult) < 1e-6)
        ok(same, (co['card'], 'existing ECM row', mult)); return same[0]
    mb, mp = A_[base[0]]['ECMAccuracyMultiplier'], pa['ECMAccuracyMultiplier']
    made = {}
    dflt = [o for o in os_ if not o.get('Ability1Id')]; ok(len(dflt) == 1, (co['card'], 'default ECM option'))
    for key, src, ab, cost in (('coating', dflt[0], ecm_row(round(mb - co['ecm'], 2)), co['cost']), ('coating_pod', pod[0], ecm_row(round(mp - co['ecm'], 2)), pod[0]['Cost'] + co['cost'])):
        o = g.add('OptionsJson', src, {'Name': f"ROC {co['card']} {key}", 'UIName': co['label'] if key == 'coating' else co['label'] + ' + ECM pod',
                                          'Ability1Id': ab, 'Cost': cost, 'StealthOverride': co['stealth'], 'Order': len(rows('OptionsJson', ModificationId=slot[0]['Id'])), 'IsDefault': False, 'OptionPicture': pod[0]['OptionPicture']})
        if not any(r['AbilityId'] == ab for r in rows('UnitAbilitiesJson', UnitId=u)): g.add('UnitAbilitiesJson', ua[0], {'UnitId': u, 'AbilityId': ab})
        made[key] = {'option': o, 'cost': cost, 'ecm': round(1 - A_[ab]['ECMAccuracyMultiplier'], 2), 'ability': ab, 'stealth_raw': co['stealth']}
    ok(made['coating']['ecm'] == 0.20 and made['coating_pod']['ecm'] == 0.30 and made['coating_pod']['cost'] == 55 and made['coating']['cost'] == 25
       and all(round(1 / O_[m['option']]['StealthOverride'], 2) == 1.25 for m in made.values()), (co['card'], 'coating readback', made))
    res[co['card']]['ecm_coating'] = {'base_ecm': round(1 - mb, 2), 'pod_ecm': round(1 - mp, 2), **made}
    fc = M41D_FCS; u = res[fc['card']]['unit']; T_, W_, O_ = t['TurretsJson'], t['WeaponsJson'], t['OptionsJson']
    slot = [m for m in rows('ModificationsJson', UnitId=u) if m['UIName'] == 'Custom_Slot_Weapon_package']
    std = [o for m in slot for o in rows('OptionsJson', ModificationId=m['Id'])]
    ok(len(slot) == 1 and len(std) == 1 and std[0]['IsDefault'] and std[0]['Turret0Id'] and not std[0]['MainSensorId'] and t['SensorsJson'][fc['sensor']]['Name'].startswith('Very Good'),
       (fc['card'], 'one weapon package option, sensor', fc['sensor']))
    main = std[0]['Turret0Id']; kids = [r['TurretId'] for r in rows('TurretUnitsJson', UnitId=u) if T_[r['TurretId']].get('ParentTurretId') == main]
    gun = [x for x in rows('TurretWeaponsJson', TurretId=main) if W_[x['WeaponId']]['HUDName'].strip() == fc['gun']]
    ok(len(gun) == 1 and W_[gun[0]['WeaponId']]['CanShootOnTheMove'] is False and len(kids) == 1, (fc['card'], 'main turret gun / cupola', main, kids))
    old_w = gun[0]['WeaponId']
    new_w = g.add('WeaponsJson', W_[old_w], {'Name': 'ROC M32K1 76mm FCS', 'CanShootOnTheMove': True, 'StabilizerQuality': 1.0})
    for r in rows('WeaponAmmunitionsJson', UnitId=u, WeaponId=old_w): g.add('WeaponAmmunitionsJson', r, {'WeaponId': new_w})
    nt = g.add('TurretsJson', T_[main], {'Name': T_[main]['Name'] + ' FCS'})
    for x in rows('TurretWeaponsJson', TurretId=main): g.add('TurretWeaponsJson', x, {'TurretId': nt, 'WeaponId': new_w if x['WeaponId'] == old_w else x['WeaponId']})
    nk = g.add('TurretsJson', T_[kids[0]], {'Name': T_[kids[0]]['Name'] + ' FCS', 'ParentTurretId': nt})
    for x in rows('TurretWeaponsJson', TurretId=kids[0]): g.add('TurretWeaponsJson', x, {'TurretId': nk})
    for tid, src in ((nt, main), (nk, kids[0])): g.add('TurretUnitsJson', rows('TurretUnitsJson', UnitId=u, TurretId=src)[0], {'TurretId': tid})
    up = g.add('OptionsJson', std[0], {'Name': f"ROC {fc['card']} {fc['label']}", 'UIName': fc['label'], 'Order': 1, 'IsDefault': False,
                                       'Cost': std[0]['Cost'] + fc['cost'], 'MainSensorId': fc['sensor'], 'Turret0Id': nt})
    ws = lambda tid: [(W_[x['WeaponId']]['HUDName'].strip(), W_[x['WeaponId']]['CanShootOnTheMove']) for x in rows('TurretWeaponsJson', TurretId=tid)]
    ok(O_[up]['Cost'] == 10 and O_[up]['MainSensorId'] == 26 and T_[nk]['ParentTurretId'] == nt and W_[old_w]['CanShootOnTheMove'] is False
       and ws(nt) == [(n, True if n == fc['gun'] else m) for n, m in ws(main)] and ws(nk) == ws(kids[0])
       and sorted(r['AmmunitionId'] for r in rows('WeaponAmmunitionsJson', UnitId=u, WeaponId=new_w)) == sorted(r['AmmunitionId'] for r in rows('WeaponAmmunitionsJson', UnitId=u, WeaponId=old_w)),
       (fc['card'], fc['label'], 'readback', ws(main), ws(nt)))
    res[fc['card']]['fcs_upgrade'] = {'option': up, 'cost': 10, 'sensor': 26, 'turret': nt, 'cupola': nk, 'weapon': new_w}
    ma = MQ9B_ARMS; u = res[ma['card']]['unit']; M_, O_, AM, TW_, WA_ = t['ModificationsJson'], t['OptionsJson'], t['AmmunitionsJson'], t['TurretWeaponsJson'], t['WeaponAmmunitionsJson']
    tf = [f'Turret{i}Id' for i in range(21)]
    left = rows('ModificationsJson', UnitId=u); lo = [o for m in left for o in rows('OptionsJson', ModificationId=m['Id'])]
    ok([m['UIName'] for m in left] == ['Custom_Slot_Outer_pylons'] and [o['UIName'] for o in lo] == ['Custom_Option_Empty'] and left[0]['Id'] not in (74, 122), (ma['card'], 'only the empty outer-pylon slot is left', left, lo))
    for o in lo: g.remove('OptionsJson', o['Id'])   # the leftover 'Empty' slot goes: one loadout list (Unarmed / Light Strike / Strike)
    g.remove('ModificationsJson', left[0]['Id'])
    ok(not rows('ModificationsJson', UnitId=u) and not rows('WeaponAmmunitionsJson', UnitId=u) and M_[ma['mod']]['UnitId'] == ma['parent'] and AM[ma['uav']]['HUDName'] == 'AGM-114M Hellfire'
       and AM[ma['k']]['HUDName'] == 'AGM-114K Hellfire' and t['WeaponsJson'][961]['MagazineSize'] == 2, (ma['card'], 'unarmed card, vanilla MQ-9 slot, UAV Hellfire, AGM-114K, rail magazine 2'))
    k = g.add('AmmunitionsJson', AM[ma['uav']], {'Name': 'ROC Missile AT Hellfire UAV AGM-114K', **{f: AM[ma['k']][f] for f in ma['warhead']}})
    mid = g.add('ModificationsJson', M_[ma['mod']], {'UnitId': u, 'Name': f"ROC Weapons {ma['card']}", 'Order': 0})
    g.add('OptionsJson', O_[ma['none']], {'ModificationId': mid, 'Name': f"ROC Weapons {ma['card']} unarmed", 'UIName': 'Unarmed', 'Order': 0, 'IsDefault': True, 'Cost': 0, **{f: 0 for f in tf}})
    made = []
    for i, (ui, tid, wid, n, cost, pic) in enumerate(ma['options'], 1):
        vt = [r for r in t['TurretUnitsJson'].values() if r and r['UnitId'] == ma['parent'] and r['TurretId'] == tid]
        va = [r for r in WA_.values() if r and r['UnitId'] == ma['parent'] and r['WeaponId'] == wid]
        ok(len(vt) == 1 and len(va) == 1 and [x['WeaponId'] for x in rows('TurretWeaponsJson', TurretId=tid)] == [wid], (ma['card'], ui, 'vanilla mount', tid, wid))
        g.add('TurretUnitsJson', vt[0], {'UnitId': u})
        g.add('WeaponAmmunitionsJson', va[0], {'UnitId': u, **({'AmmunitionId': k} if wid == 961 else {})})
        o = g.add('OptionsJson', O_[ma['none']], {'ModificationId': mid, 'Name': f"ROC Weapons {ma['card']} {ui}", 'UIName': ui, 'Order': i, 'IsDefault': False, 'Cost': cost,
                                                  'OptionPicture': pic, **{f: (tid if j < n else 0) for j, f in enumerate(tf)}})
        wa = rows('WeaponAmmunitionsJson', UnitId=u, WeaponId=wid)
        made.append({'option': o, 'ui': ui, 'cost': cost, 'mounts': n, 'per_mount': wa[0]['Quantity'], 'rounds': n * wa[0]['Quantity'], 'ammo': AM[wa[0]['AmmunitionId']]['HUDName']})
    ok([(m['rounds'], m['ammo'], m['cost']) for m in made] == [(8, 'AGM-114K Hellfire', 35), (4, 'GBU-54 500lb', 15)] and made[0]['per_mount'] == 2
       and AM[k]['PenetrationAtMinRange'] == 900.0 and AM[k]['LaunchMarginAngle'] == AM[ma['uav']]['LaunchMarginAngle'] == 85.0, (ma['card'], 'weapons readback', made))
    res[ma['card']]['weapons'] = {'slot': mid, 'ammo_114k': k, 'options': made}
    me = MQ9B_ECM; u = res[me['card']]['unit']; M_, O_, A_ = t['ModificationsJson'], t['OptionsJson'], t['AbilitiesJson']
    mine = rows('ModificationsJson', UnitId=u); ua = rows('UnitAbilitiesJson', UnitId=u)
    ok(M_[me['mod']]['UIName'] == 'Custom_Slot_ECM' and O_[me['none']]['ModificationId'] == O_[me['pod']]['ModificationId'] == me['mod'] and not O_[me['none']]['Ability1Id']
       and not any(o.get(f'Ability{i}Id') for m in mine for o in rows('OptionsJson', ModificationId=m['Id']) for i in (1, 2, 3))
       and [A_[r['AbilityId']]['IsDefault'] for r in ua] == [True] and not A_[ua[0]['AbilityId']]['IsDecoy'] and not 0 < A_[ua[0]['AbilityId']]['ECMAccuracyMultiplier'] < 1,
       (me['card'], 'ECM slot template; no option ability yet; one default ability, no flares, no ECM'))
    mid = g.add('ModificationsJson', M_[me['mod']], {'UnitId': u, 'Name': f"ROC ECM {me['card']}", 'Order': 1 + max((m['Order'] for m in mine), default=-1)})
    g.add('OptionsJson', O_[me['none']], {'ModificationId': mid, 'Name': f"ROC ECM {me['card']} none", 'Order': 0, 'IsDefault': True, 'Turret9Id': 0})   # F-16 slot 9 helper 160: the MQ-9 body has no slot 9 (check_mount_weapons)
    zero = {k: 0 for k in A_[31] if k.startswith('Decoy') and isinstance(A_[31][k], (int, float))}
    made = []
    for i, (ui, src, cost) in enumerate(me['options'], 1):
        want = {**{k: v for k, v in A_[src].items() if k not in ('Id', 'Name')}, 'IsDecoy': False, 'DecoyFXPreset': None, **zero}
        same = sorted(j for j, a in A_.items() if a and {k: v for k, v in a.items() if k not in ('Id', 'Name')} == want)
        ab = same[0] if same else g.add('AbilitiesJson', A_[src], {**want, 'Name': f"ECM Plane {round((1 - want['ECMAccuracyMultiplier']) * 100):02d} Not Default No Decoy"})
        g.add('UnitAbilitiesJson', ua[0], {'UnitId': u, 'AbilityId': ab})
        o = g.add('OptionsJson', O_[me['pod']], {'ModificationId': mid, 'Name': f"ROC ECM {me['card']} {ui}", 'UIName': ui, 'Order': i, 'IsDefault': False, 'Cost': cost, 'Ability1Id': ab, 'Turret9Id': 0})   # no F-16 ALQ-131 pod model (turret 539, not linked to the MQ-9B; audit_mp_equipment)
        made.append({'option': o, 'ui': ui, 'cost': cost, 'ability': ab, 'ecm': round(1 - A_[ab]['ECMAccuracyMultiplier'], 2), 'decoy': A_[ab]['IsDecoy'], 'reused': bool(same)})
    ok([(m['ecm'], m['cost'], m['decoy']) for m in made] == [(0.10, 30, False), (0.15, 45, False)] and not A_[made[0]['ability']]['IsDefault']
       and len(rows('OptionsJson', ModificationId=mid)) == 3 and not any(O_[m['option']].get('Turret9Id') for m in made), (me['card'], 'ECM options readback', made))
    res[me['card']]['ecm_options'] = {'slot': mid, 'options': made}
    if os.environ.get('ROC_REPORT'):                    # optional: write the ROC record for review (check runs write nothing else)
        Path(os.environ['ROC_REPORT']).write_text(json.dumps(rec['roc'], indent=1, ensure_ascii=False, default=list))
    print('ROC', len(res), 'cards; units', min(v['unit'] for v in res.values()), '-', max(v['unit'] for v in res.values()),
          '; transport links', links, '; dropped swap options', len(dropped))



def full_load(t, g, ok, res, rows):
    """FULL_LOAD: a weapon slot on the CM-34 with the standard turret (default, 0) and a Full Load copy of it (+5)."""
    U, T, W, A, O = t['Units'], t['TurretsJson'], t['WeaponsJson'], t['AmmunitionsJson'], t['OptionsJson']
    card = FULL_LOAD['card']; uid = res[card]['unit']
    ok(not rows('ModificationsJson', UnitId=uid, Type=3), (card, 'already has a weapon slot'))
    tu = [r for r in rows('TurretUnitsJson', UnitId=uid) if T[r['TurretId']].get('ParentTurretId') is None]
    ok(len(tu) == 1 and T[tu[0]['TurretId']]['IsDefault'], (card, 'one default top-level turret', [r['TurretId'] for r in tu]))
    base = tu[0]['TurretId']
    gun = [r for r in rows('TurretWeaponsJson', TurretId=base) if W[r['WeaponId']]['HUDName'].strip() == FULL_LOAD['weapon']]
    ok(len(gun) == 1, (card, 'one', FULL_LOAD['weapon'], 'on the turret'))
    old_w = gun[0]['WeaponId']
    new_w = g.add('WeaponsJson', W[old_w], {'Name': f"ROC {FULL_LOAD['weapon']} Full Load"})
    new_t = g.add('TurretsJson', T[base], {'Name': T[base]['Name'] + ' Full Load', 'IsDefault': False})   # option turret (option_turret_default_1128)
    for r in rows('TurretWeaponsJson', TurretId=base):
        g.add('TurretWeaponsJson', r, {'TurretId': new_t, 'WeaponId': new_w if r['WeaponId'] == old_w else r['WeaponId']})
    g.add('TurretUnitsJson', tu[0], {'TurretId': new_t})
    want = dict(FULL_LOAD['card_rounds'])
    for r in rows('WeaponAmmunitionsJson', UnitId=uid, WeaponId=old_w):
        hud = A[r['AmmunitionId']]['HUDName'].strip(); m = A[r['AmmunitionId']].get('HUDMultiplier') or 1
        ok(hud in want and want[hud] % m == 0, (card, 'Full Load round', hud, m))
        g.add('WeaponAmmunitionsJson', r, {'WeaponId': new_w, 'Quantity': want.pop(hud) // m})
    ok(not want, (card, 'Full Load rounds without a row', want))
    tm, to = t['ModificationsJson'][4], O[15]   # Stryker ICV weapon slot, Dragoon option
    ok(tm['UIName'] == 'Custom_Slot_Weapon_package' and tm['UnitId'] == 22 and to['Turret0Id'] == 29, 'Stryker ICV weapon slot template')
    keep = {r['AbilityId'] for r in rows('UnitAbilitiesJson', UnitId=uid)}
    a3 = to.get('Ability3Id') if to.get('Ability3Id') in keep else 0   # the default ability the unit already has (flatten kept it)
    nm = g.add('ModificationsJson', tm, {'UnitId': uid, 'Name': 'Weapons ' + card})
    common = {'ModificationId': nm, 'ReplaceUnitName': None, 'ThumbnailOverride': None, 'ConcatenateWithUnitName': None, 'Ability3Id': a3}
    g.add('OptionsJson', to, {**common, 'Name': card + ' standard load', 'UIName': 'Custom_Option_Default', 'Turret0Id': base, 'Cost': 0, 'Order': 0, 'IsDefault': True})
    g.add('OptionsJson', to, {**common, 'Name': card + ' full load', 'UIName': FULL_LOAD['label'], 'Turret0Id': new_t, 'Cost': FULL_LOAD['cost'], 'Order': 1,
                              'IsDefault': False})
    card_r = lambda w: {A[r['AmmunitionId']]['HUDName'].strip(): r['Quantity'] * (A[r['AmmunitionId']].get('HUDMultiplier') or 1)
                        for r in rows('WeaponAmmunitionsJson', UnitId=uid, WeaponId=w)}
    ok(card_r(new_w) == FULL_LOAD['card_rounds'], (card, 'Full Load card rounds', card_r(new_w)))
    res[card]['full_load'] = {'weapon': new_w, 'turret': new_t, 'cost': FULL_LOAD['cost'], 'standard': card_r(old_w), 'full': card_r(new_w),
                              'ability3': a3, 'unit_cost': U[uid]['Cost']}
    print('ROC FULL LOAD', card, res[card]['full_load'])


def coax(t, g, ok, res, rows):
    """COAX: the CM-34's T74 on the CM-32 / CM-33 stations, on a ' [shared mount]' turret row of each card's own."""
    T, W = t['TurretsJson'], t['WeaponsJson']
    top = lambda uid: [r for r in rows('TurretUnitsJson', UnitId=uid) if T[r['TurretId']].get('ParentTurretId') is None and T[r['TurretId']]['IsDefault']]
    src_u = res[COAX['from']]['unit']; src_t = top(src_u)
    ok(len(src_t) == 1, (COAX['from'], 'one default turret', [r['TurretId'] for r in src_t]))
    gun = [r for r in rows('TurretWeaponsJson', TurretId=src_t[0]['TurretId']) if W[r['WeaponId']]['HUDName'].strip() == COAX['gun']]
    ok(len(gun) == 1, (COAX['from'], COAX['gun'], 'row')); gun = gun[0]; w = gun['WeaponId']
    ammo = rows('WeaponAmmunitionsJson', UnitId=src_u, WeaponId=w); ok(ammo, (COAX['from'], COAX['gun'], 'rounds'))
    for card in COAX['cards']:
        uid = res[card]['unit']; tu = top(uid)
        ok(len(tu) == 1 and len(rows('TurretWeaponsJson', TurretId=tu[0]['TurretId'])) == 1, (card, 'one default one-gun station', [r['TurretId'] for r in tu]))
        tid = tu[0]['TurretId']; name = T[tid]['Name'] + COAX['tag']
        others = {r['UnitId'] for r in t['TurretUnitsJson'].values() if r and r['TurretId'] == tid} | {
            t['ModificationsJson'][o['ModificationId']]['UnitId'] for o in t['OptionsJson'].values() if o and any(o.get(f'Turret{i}Id') == tid for i in range(21))}
        if others != {uid}:   # shared row (the CM-32 mounts vanilla turret 19): the card gets its own copy
            nt = g.add('TurretsJson', T[tid], {'Name': name})
            for r in rows('TurretWeaponsJson', TurretId=tid): g.add('TurretWeaponsJson', r, {'TurretId': nt})
            g.put('TurretUnitsJson', tu[0]['Id'], {'TurretId': nt}); tid = nt
        else: g.put('TurretsJson', tid, {'Name': name})
        g.add('TurretWeaponsJson', gun, {'TurretId': tid})
        for r in ammo: g.add('WeaponAmmunitionsJson', r, {'UnitId': uid})
        ws = [(W[r['WeaponId']]['HUDName'].strip(), r['Order']) for r in rows('TurretWeaponsJson', TurretId=tid)]
        ok(len(ws) == 2 and ws[1] == (COAX['gun'], 0) and T[tid]['Name'].endswith(COAX['tag']), (card, 'station guns', ws))
        res[card]['coax'] = {'turret': tid, 'guns': ws, 'rounds': {t['AmmunitionsJson'][r['AmmunitionId']]['HUDName'].strip(): r['Quantity'] * (t['AmmunitionsJson'][r['AmmunitionId']].get('HUDMultiplier') or 1) for r in ammo}}
        print('ROC COAX', card, res[card]['coax'])

# ---------- Stage 2 (25 Nov 03:3x): ROC squads from Shawn's ba-recard card files (work/roc-20261125/cards; SF Scout / SF Section from the card
# pictures; SF Snipers from the sheet). Every man carries one main gun; launchers, grenade launchers and MANPADS ride on top (vanilla pattern).
# A ROC gun with no game model of its own is a renamed copy of the closest base-game US gun (no DLC guns), so it looks and shoots like that gun.
# Shawn 25 Nov 03:3x: "Kestrel-1 is actually Taiwanese version of M72A4, can duplicate the data from M72A4" (the game has no M72A4; vanilla M72A3,
# FA name M72A7, 66 mm HEAT, base game); "T74 is Taiwan's licensed version of the Belgian FN MAG" (vanilla Ksp 58B = FN MAG, base-game model).
# AXMC 764 (ROC audit 28 Nov): the deck AXMC (Snaiperu komanda, .338 LM round 389, 60 rounds); 640 was an off-deck 7.62 variant (round 343).
DONOR = {'M4A1': 50, 'T91': 50, 'T91 CQC': 67, 'T91K1': 70, 'T-112': 70, 'T65K2': 362, 'T75': 60, 'T75 SFAW': 53, 'T74': 643, 'M203': 58,
         'T85': 58, 'MGL-140': 68, 'Kestrel-1': 1019, 'Kestrel-2': 59, 'M72A3 LAW': 1019, 'M72A4 LAW': 1019, 'M72A10 LAW': 212, 'APILAS': 631, 'Javelin': 62,
         'Javelin LWCLU': 659, 'TOW-2A': 205, 'Mk19 AGL': 75, 'SMAW': 61, 'DMS FIM-92K': 65, 'REPR-20': 57, 'AXMC': 764, 'M107': 56, 'M1014': 45, 'Flashbang': 590,
         # ROC checklist 30 Nov (Osama, #roc): Spike LR = the base-game Estonian Spike LR team's launcher (unit 438); Carl Gustaf M4 = the base-game
         # M3E1 MAAWS (weapon 505, "CarlGustavM4 (MAAWS)"; the game's own 'Carl Gustaf M4' 766 is a DLC unit's gun); Kestrel ATGM ("fnf direct fire
         # low AT") = a copy of the base-game Spike SR (644: fire-and-forget, direct attack, 500 m; Eesti Scouts 468).
         'Spike LR': 697, 'Carl Gustaf M4': 505, 'Kestrel ATGM': 644,
         # Tim Gery 2 Dec (#roc): "Replace one T112 in the ROC Riflemen T112 unit with a T112 DMR (similar to the M38)" = a copy of the
         # base-game M38 DMR (57, 'DMR 5.56 M38 Silenced', round 39, the REPR-20 donor too)
         'T112 DMR': 57,
         # Tim Gery 9 Dec 14:3x (#roc): "Add one FIM-92F (with two rounds of ammunition) to the Reserve Marine ... to the SMAW Team": the vanilla
         # Stinger team's own weapon 65 'FIM-92F Stinger' (same HUDName, so no ROC copy and no weapon ID moves), round FIM-92F, 2 rounds.
         'FIM-92F Stinger': 65}
# Shawn 27 Nov 18:0x: "make the damage, penetration and accuracy of Kestrel-1 a bit better than M72A3": its own copy of the 66mm HEAT round
# (M72A3 6.5 damage, 300 penetration, 2.0 m dispersion). The M72A3 LAW cards keep the shared vanilla round.
# ROC audit 28 Nov: a gun kept for its model but firing a standard round (shared row, no copy). T-112 (M4A1 Mod. II model) fires the plain
# 5.56 round 16 (1.2) like Shawn's card, not the Mod. II special-forces round 357 (1.5).
# Tim Gery 2 Dec 01:0x (#roc): "The REPR-20 should use 7.62x51 ammunition, such as the M110": the M110's T2 DMR round 370 (same tier as the
# M38's 5.56 round 39 it fired before); the gun itself stays the M38 copy.
AMMO_ROW = {'T-112': 16, 'REPR-20': 370}
# Tim Gery 30 Nov 02:4x (#roc): "Increase the DPS of the ROC Mech Riflemen's T112 Rifle to 0.45" (was 0.30: T1 round 1.2, a shot every 4 s).
# T1 round kept; shot gap 4.0 -> 2.62 s: card rate 60*30/(29*2.62+4) = 22.5/min, x 1.2 / 60 = 0.45 damage a second. Own weapon row (2900007).
# Tim Gery 2 Dec 01:0x (#roc): "T112 DMR should not be silenced" (the M38 copy: Silent True -> False; flash per shot stays 0.6, as the 5.56 M4A1).
# Tim Gery 2 Dec 20:5x: "set its rate of fire to 30" (card rate, RateOfFireSecond x 60 = 60 x mag / ((mag - 1) x gap + reload)): mag 10, reload 4,
# gap 3-4 s (16.9/min) -> 16/9 s = 1.778: 600 / 20.0 = 30.0/min.
# Tim Gery 3 Dec 22:3x (#roc): "Reduced the DPS of the T112 DMR from 1.55/s to 1/s" (round 39 3.1 x 30/min / 60 = 1.55). Round kept;
# gap 1.778 -> 3.0 s: 600 / (9 x 3.0 + 4) = 19.35/min, x 3.1 / 60 = 1.000 a second. Magazine 10, reload 4 s unchanged.
# Tim Gery 9 Dec 12:0x (#roc): "Change the fire rate of the T91K1 and T112 to 45. ... REPR-20 to 17. ... T112DMR to 17" (card rate, as above).
# T91K1 / T-112: mag 30, reload 4: gap -> 36/29 = 1.2414 s: 1800 / (29 x 1.2414 + 4) = 45.0/min (T-112 0.90 a second, T91K1 1.125).
# Correction 9 Dec 13:xx: rifle cards show the rate x the round's HUDMultiplier (docs/engine/infantry-ammo.md); rounds 16 and 357 are x3, so
# 1.2414 s showed 135 on the card. Card 45 = 15/min real: gap 4.0 s, 1800 / (29 x 4 + 4) = 15.0 (the donors' own gap). Never built (dev.4 was earlier).
# REPR-20 / T112 DMR: mag 10, reload 4: gap -> (600/17 - 4)/9 = 3.4771 s: 600 / (9 x 3.4771 + 4) = 17.0/min (DMR 3.1 x 17 / 60 = 0.878 a second).
WEAPON_EDIT = {'T-112': {'TimeBetweenBurstsMin': 4.0, 'TimeBetweenBurstsMax': 4.0},
               'T112 DMR': {'Silent': False, 'TimeBetweenBurstsMin': 3.4771, 'TimeBetweenBurstsMax': 3.4771},
               # Tim Gery 2 Dec 23:0x (#roc): "Adjusted the DPS of the T91K1 from 0.4/s to 0.45/s" (card 0.375: SF round 357 1.5, a shot every 4 s,
               # 60*30/(29*4+4) = 15/min). Round kept; gap 4.0 -> 96/29 = 3.3103 s: 60*30/(29*3.3103+4) = 18.0/min, x 1.5 / 60 = 0.45. Own row 2900004.
               'T91K1': {'TimeBetweenBurstsMin': 4.0, 'TimeBetweenBurstsMax': 4.0},
               # Tim Gery 3 Dec 10:2x (#roc): "Changed the Rate of Fire for the REPR20 ... to 24" (card 16.9: mag 10, gap 3-4 s, reload 4). Gap -> 21/9 s:
               # 600 / (9 x 2.3333 + 4) = 24.0/min (round 370, HUDMultiplier 1). Own row 2900005.
               'REPR-20': {'TimeBetweenBurstsMin': 3.4771, 'TimeBetweenBurstsMax': 3.4771},
               # Tim Gery 3 Dec 10:2x: "Increased the DPS of the T75SFAW ... from 1.1/s to 1.35/s" (calc 1.16: round 360 2.4, mag 30, gap 2 s, reload 4:
               # 30/62 x 2.4). Gap -> 1.7011 s: 30 / (29 x 1.7011 + 4) x 2.4 = 1.350 a second; card rate 87 -> 101/min (x HUDMultiplier 3). Own row 2900015.
               # Tim Gery 9 Dec 12:0x (#roc): "Change the rate of fire of the T75SFAW to 87": gap 1.7011 -> 2.0024 s: 3 x 1800 / (29 x 2.0024 + 4)
               # = 87.0/min on the card (back near the donor's 2.0 s, 87.1); 30 / 62.07 x 2.4 = 1.16 a second.
               'T75 SFAW': {'TimeBetweenBurstsMin': 2.0024, 'TimeBetweenBurstsMax': 2.0024},
               # Tim Gery 3 Dec 00:1x (#roc): "DMS FIM92K has been renamed FIM92K" (shown name only; the key below stays 'DMS FIM-92K').
               'DMS FIM-92K': {'HUDName': 'FIM-92K'}}
# Tim Gery 30 Nov 06:5x (#roc): "Change Kestrel-1 to affect only vehicles and helicopters": TargetType 47 (the M72 HEDP mask, infantry
# bit 2 set) -> 45, the vanilla AT-rocket mask (Kestrel-2 / AT4: ground position, vehicle, helicopter, ship; no infantry).
# Tim Gery 3 Dec 04:5x (#roc): "Change the armor penetration depth of the Kestrel-1 to 350mm" (325 -> 350, close and long range)
# Tim Gery 9 Dec 14:4x (#roc): "The range of the Kestrel-1 has been adjusted as follows: Range against ground units: 20-400 m; against helicopters:
# 20-150 m; against low-altitude targets: 20-150 m; Infantry added as a target type." Card m = raw x 2: MinimalRange 0 -> 10 (20 m); GroundRange 200
# (400 m) and LowAltRange 75 (150 m; helicopters are the low-altitude targets) already the M72A3 round's. TargetType 45 -> 47 (+ infantry bit 2,
# the M72 HEDP mask again; reverses the 30 Nov vehicles-and-helicopters-only change).
AMMO_EDIT = {'Kestrel-1': {'HUDName': '66mm HEAT (Kestrel)', 'Damage': 7.0, 'PenetrationAtMinRange': 350.0, 'PenetrationAtGroundRange': 350.0,
                           'DispersionHorizontalRadius': 1.7, 'DispersionVerticalRadius': 1.7, 'TargetType': 47,
                           'MinimalRange': 10.0, 'GroundRange': 200.0, 'LowAltRange': 75.0},
             # ROC checklist 30 Nov: "Kestrel 2 to 600mm penetration" (its own copy of the AT4-CS RS 84mm HEAT round, 450 -> 600)
             'Kestrel-2': {'HUDName': '84mm HEAT (Kestrel-2)', 'PenetrationAtMinRange': 600.0, 'PenetrationAtGroundRange': 600.0},
             'Kestrel ATGM': {'HUDName': 'Kestrel ATGM'}}   # Spike SR stats (10.5 damage, 550 mm, 500 m, direct attack), own round name
# Tim Gery 3 Dec 00:1x (#roc): "Cancel the previous modifications to the DMS TEAM ... 4-man squad equipped with 4x M4A1s and 2x FIM-92Ks,
# carrying a total of 6 rounds": the twin mount / RBS 70 tripod / carrier model of 2-3 Dec are gone.
PARENT_MODELS = {'ROC SMAW Team'}   # squads whose men take the parent's per-role soldier models (squads())
# Tim Gery 3 Dec 00:1x: "The soldier models use the FGM148 Team models": each DMS man takes the FGM-148 Team's model and death priority, in order.
SQUAD_MODELS_FROM = {'ROC DMS Team': 'ROC FGM-148 Team'}
# main guns whose gunner uses a crew model (squads()): the parent's own gunner (None), or the gunner of the named vanilla unit. Mk19 AGL = the
# vanilla infantry Mk19 on its tripod (75, shared row: same HUDName), gunner model from the Mk19 AGL team 149 (US_Army_M2), Tim Gery 13 Dec.
CREW_WEAPONS = {'TOW-2A': None, 'Mk19 AGL': 149}
WEAPON_ORDER = ['DMS FIM-92K', 'T75', 'Kestrel-1', 'T91 CQC', 'T91K1', 'REPR-20', 'APILAS', 'T-112', 'T74', 'MGL-140', 'T91', 'T85', 'M72A4 LAW',
                'M72A3 LAW', 'T65K2', 'T75 SFAW', 'Kestrel-2', 'Carl Gustaf M4', 'Kestrel ATGM', 'T112 DMR']   # new guns last: earlier weapon IDs stay
# name: (men, armour points, [main guns (name, men)], [extra weapons (name, men)], {weapon: rounds for the whole squad, from the card})
SQUADS = {
    'ROC DMS Team': (4, 8, [('M4A1', 4)], [('DMS FIM-92K', 2)], {'M4A1': 1800, 'DMS FIM-92K': 6}),   # Tim 3 Dec 00:1x: 2 carriers x 3   # Shawn 28 Nov 19:5x: FA MANPADS standard 6 (Stinger team 2x3, Mech. Riflemen AA 1x6)
    # ROC checklist 30 Nov: "Marine AT replace Javelin with Kestral ATGM (fnf direct fire low AT)": the Javelin carrier and its 2 rounds
    # Tim Gery 3 Dec 02:2x (#roc): Kestrel ATGM "reconfigured to feature two launchers", "A but 2 in total": 2 carriers, 1 missile each (was 1 x 2)
    # Tim Gery 9 Dec 06:4x (#roc): "The ROC Marine AT variant has been upgraded with the addition of an M203": M203 2 -> 3 (48 each).
    # (06:4x he also moved both Marine squads' T75 to the T74; 06:4x later: "changed back to the T75".)
    'ROC Marine AT': (9, 8, [('M4A1', 6), ('T75', 3)], [('M203', 3), ('Kestrel-2', 3), ('Kestrel ATGM', 2)],   # Shawn 27 Nov 18:0x: Kestrel-2 = AT4-CS RS data
                      {'M4A1': 3600, 'T75': 3600, 'M203': 144, 'Kestrel-2': 3, 'Kestrel ATGM': 2}),
    # the card lists T91 CQC x6 and M1014 x2 on 6 men: as the vanilla parent, 4 rifles + 2 shotguns; the flashbang takes one LAW slot
    # Tim Gery 5 Dec 06:1x (#roc): "Adjust the Marine Frogmen CQC unit to 7 personnel, with the following weapon loadout: 5x T91CQC, 2x MGL140,
    # 2x M1014, and 5x M72A10": 6 -> 7 men, T91 CQC 4 -> 5 (480 a man), MGL-140 added as 2 extras (120 a launcher, as the Riflemen T112),
    # flashbang dropped (not in his list). Extras fill men in order: the 2 MGL-140 on T91 CQC men 1-2, the 5 LAWs on men 3-7 (one LAW a man, as before).
    'ROC Marine Frogmen CQC': (7, 10, [('T91 CQC', 5), ('M1014', 2)], [('MGL-140', 2), ('M72A10 LAW', 5)],
                               {'T91 CQC': 2400, 'M1014': 80, 'MGL-140': 240, 'M72A10 LAW': 5}),
    # ROC checklist 30 Nov: "Marine Frogman AT swapped to CGM4": the 3 disposable APILAS -> one reusable Carl Gustaf M4 (the MAAWS rounds:
    # 5 tandem + 6 HEAT, the FA count; no count given)
    'ROC Marine Frogmen': (6, 8, [('T91K1', 3), ('REPR-20', 2), ('M107', 1)], [('Carl Gustaf M4', 1)],
                           {'T91K1': 1440, 'REPR-20': 200, 'M107': 40}),   # Shawn 28 Nov 19:5x: M107 60 -> 40, the FA M107 count
    # Shawn 28 Nov 21:5x: 'equip one of its existing rifles with an UGL': M203 2 -> 3 (the one man without a launcher; 48 grenades each).
    # ROC checklist 30 Nov: "Marines split, Multipurpose replace Kestrel 1 with APILAS" (the base Marine loadout; same 6 carriers)
    'ROC Marine': (9, 8, [('M4A1', 6), ('T75', 3)], [('M203', 3), ('APILAS', 6)], {'M4A1': 3600, 'T75': 3600, 'M203': 144, 'APILAS': 6}),   # Tim 9 Dec 06:4x: T75 -> T74, then back to T75
    # Tim Gery 2 Dec: one T-112 -> T112 DMR (100 rounds a man, as the REPR-20); T-112 stays 600 a man
    # Tim Gery 3 Dec 04:4x (#roc): "Change the ROC Rifleman T112 ... to carry 5 Kestrel-1": 4 -> 5 carriers, 1 each (MGL-140 + 5 = 6 men)
    # Tim Gery 5 Dec 19:2x (#roc): "ROC Riflemen loadout changed to: 3x T112, 1x T112 DMR, 2x T74, 1x MGL140, 5x Kestrel-1": the T75 man
    # takes a T74 (1200 rounds a man, as the other T74); still 6 men.
    # Tim Gery 9 Dec 06:4x (#roc): "Add 1 member to the ROC Riflemen unit, equipped with 1x T91 and 1x M72A4. Add 1 member to the ROC Riflemen
    # (T112) unit, equipped with 1x T112 and 1x Kestrel-1": both 6 -> 7 men; the new man has 600 rifle rounds (as the others) and one launcher.
    'ROC Mech. Riflemen T112': (7, 8, [('T-112', 4), ('T112 DMR', 1), ('T74', 2)], [('MGL-140', 1), ('Kestrel-1', 6)],
                                {'T-112': 2400, 'T112 DMR': 120, 'T74': 2400, 'MGL-140': 120, 'Kestrel-1': 6}),   # Tim Gery 2 Dec 20:5x: DMR 100 -> 120
    # Tim Gery 9 Dec 06:5x (#roc): "ROC Riflemen will retain only the T112 configuration; the T112 will be the standard": the base card now
    # carries the T112 squad (as the Reserver, 3 Dec) and its loadout slot goes (LOADOUT_OFF). Was 5 T91, 2 T75, 2 T85, 5 M72A4 LAW.
    'ROC Mech. Riflemen': (7, 8, [('T-112', 4), ('T112 DMR', 1), ('T74', 2)], [('MGL-140', 1), ('Kestrel-1', 6)],
                           {'T-112': 2400, 'T112 DMR': 120, 'T74': 2400, 'MGL-140': 120, 'Kestrel-1': 6}),
    # Tim Gery 3 Dec 02:2x (#roc): "the Reserve Marine's M72A3 has been changed to the Kestrel-1" (same 3 carriers, 1 each)
    # Tim Gery 9 Dec 15:0x (#roc): "Added one Kestrel-1 to the Reserve Marine loadout": Kestrel-1 3 -> 4 (1 a carrier, men 1-4; the FIM-92F moves to man 5).
    'ROC Reserve Marine': (10, 6, [('M4A1', 7), ('T74', 3)], [('Kestrel-1', 4), ('FIM-92F Stinger', 1)],
                           {'M4A1': 3600, 'T74': 3600, 'Kestrel-1': 4, 'FIM-92F Stinger': 2}),   # Tim Gery 9 Dec 14:3x: + 1 FIM-92F, 2 rounds
    # Tim Gery 3 Dec 02:1x (#roc): "Remove the "Reserver" multi-purpose option ..., retaining only the Kestrel upgrade, and reduce the cost to 45
    # points": the base card now carries the Kestrel loadout (was 3 M72A3 LAW) at its 45; the loadout slot goes (LOADOUT_OFF).
    # Tim Gery 9 Dec 15:0x (#roc): "Removed two T85 grenade launchers from the Reserve loadout": T85 3 -> 1 (48 rounds, as before a man). The
    # off-deck Kestrel swap unit is kept the same. Reserve T75 at 0.6 a second: its own weapon copy, tools/roc/rifle_damage_1209.py.
    # Tim Gery 13 Dec 17:4x UTC (#roc): "Added 2 T85 grenade launchers to the Reserver": T85 1 -> 3 (48 rounds a launcher, as before), on T65K2 men 4-6.
    'ROC Reserver': (9, 6, [('T65K2', 6), ('T75', 3)], [('Kestrel-1', 3), ('T85', 3)], {'T65K2': 3600, 'T75': 3600, 'Kestrel-1': 3, 'T85': 144}),
    'ROC Reserver Kestrel': (9, 6, [('T65K2', 6), ('T75', 3)], [('Kestrel-1', 3), ('T85', 3)], {'T65K2': 3600, 'T75': 3600, 'Kestrel-1': 3, 'T85': 144}),
    # ROC checklist 30 Nov: "SF scout change loadout to Scout (something simple)": rifles only (was 1 Javelin, 3 rounds)
    # Tim Gery 30 Nov 02:2x (#roc): "Convert SF Scout to Reserve Scout: 3 personnel, 3 T65K2 rifles, 3 M72A3 LAWs" (T65K2 600 rounds a man, as the Reserver)
    # Tim Gery 30 Nov 21:2x (#roc): "The ROC Reserve Scout's M72A3 has been changed to the Kestrel-1" (same 3 carriers, 1 round each)
    'ROC SF Scout': (3, 6, [('T65K2', 3)], [('Kestrel-1', 3)], {'T65K2': 1800, 'Kestrel-1': 3}),   # Tim Gery 30 Nov 02:3x: armour 6   # Osama 29 Nov 03:3x: regular Javelin, 3 rounds (swapped with the FGM-148 Team; was Javelin LWCLU x4)
    # ROC checklist 30 Nov: "SF Section remove AXMC": its man takes a T91 CQC (480 rounds like the others)
    # Tim Gery 3 Dec 00:2x (#roc): "Change the SF section ... to: 4x T91 CQC, 2x T75 SFAW, 2x M1014, 1x Flashbang" (was 5 T91 CQC, 1 T75 SFAW,
    # 4 APILAS, 1 M1014). Still 6 men: 6 main guns; the shotguns and flashbang are extras on 3 different men (as the ASSC). APILAS gone.
    # Rounds as before: T91 CQC 480 a man, T75 SFAW 1200 a man, M1014 80 a gun.
    # Tim Gery 3 Dec 00:3x: "Retain 4 APILAS", then option C (00:4x): each man has one extra slot and APILAS is one round a carrier, so with 3
    # slots taken by the shotguns and flashbang the other 3 men carry 1 APILAS each (3; 4 does not fit 6 men).
    # Tim Gery 5 Dec 04:4x (#roc): "The SF section has been expanded to 7 members; the new seventh member is equipped with a T75SFAW and an
    # APILAS": 6 -> 7 men, T75 SFAW 2 -> 3 (1200 a man), APILAS 3 -> 4 (1 a carrier). Extras fill men in order, so man 7 (a T75 SFAW) takes the 4th APILAS.
    # Tim Gery 9 Dec 14:4x (#roc): "SF Section weapons and equipment changed to: T91CQC x4, T75SFAW x3, APILAS x5": M1014 x2 and the
    # flashbang go, APILAS 4 -> 5 (1 a carrier, men 1-5). Same 7 men, same main guns and rounds.
    'ROC SF Section': (7, 10, [('T91 CQC', 4), ('T75 SFAW', 3)], [('APILAS', 5)],
                       {'T91 CQC': 1920, 'T75 SFAW': 3600, 'APILAS': 5}),
    'ROC SF Snipers': (3, 8, [('T91K1', 1), ('REPR-20', 1), ('AXMC', 1)], [], {}),
    'ROC SF Snipers M107': (3, 8, [('T91K1', 1), ('REPR-20', 1), ('M107', 1)], [], {}),
    # ASSC (Shawn's equipment sheet: M4A1 / T91 carbines, Remington 870 / Mossberg shotguns, AXMC precision rifle, CQB and hostage rescue):
    # 6 men, SOF armour 10; 4 M4A1, 1 shotgun (M1014, the FA SOF shotgun), 1 AXMC; 2 M72A10 LAW (one per carrier) and a flashbang.
    # TOW-2A Team: the TOW is a crew weapon, the gunner's main weapon in every vanilla TOW team (414, 147), so 3 M4A1 + the gunner; M4A1 2400 and
    # TOW-2A 6 from Shawn's card. SMAW Team: 4 M4A1, 1 SMAW carrier with 4 thermobaric + 4 anti-tank (card). FGM-148 Team: 4 M4A1, 1 Javelin carrier, 4 rounds.
    # Tim Gery 13 Dec 16:41 UTC (#roc) Mobile AT Task Force: 8 men, 4 T91, 1 T75, 1 TOW-2A, 1 MK19, then "B" for the 8th man (a 2nd Mk19 gunner,
    # as the vanilla Mk19 AGL team's 2 tripods). Rounds a man as before: T91 800 (the M4A1's), T75 1200 (ROC squads), TOW-2A 6; Mk19 the FA Mk19 AGL team's 192 a gunner (vanilla 96).
    # Tim Gery 13 Dec 17:5x UTC (#roc): one T91 fewer, 7 men (3 T91, 1 T75, 1 TOW-2A, 2 Mk19); T91 800 a man as before.
    # Tim Gery 20 Dec 04:1x PST (#roc): "Mobile AT Task Force changed to 4x T91, 1x T74, 1x TOW-2A and 1x Mk19": still 7 men; the T75 gunner takes
    # the infantry T74 (1200 a gunner, as the SMAW Team's), one Mk19 gunner takes a T91 (800 a man as before); Mk19 192 a gunner as before.
    'ROC TOW-2A Team': (7, 8, [('T91', 4), ('T74', 1), ('TOW-2A', 1), ('Mk19 AGL', 1)], [], {'T91': 3200, 'T74': 1200, 'TOW-2A': 6}),
    # Lateralus 28 Nov 09:25: "SMAW is not a disposable launcher they should only get 1 launcher" (Shawn: "I will fix it"): one carrier again.
    # Tim Gery 2 Dec (#roc): 6-man squad, 4 M4A1 + 2 T75 + 1 SMAW (T75 1,200 rounds a gunner, as the Mech. Riflemen); SMAW 6 thermobaric + 6 anti-tank
    # (each SMAW ammo row gets the same count)
    # Tim Gery 9 Dec 06:4x (#roc): "An additional member, equipped with an M4A1, has been added to the SMAW Team ... The T75 machine gun within
    # the ... SMAW Team has been changed to a T74": 6 -> 7 men, M4A1 4 -> 5 (600 a man), both T75 gunners -> T74 (1,200 a gunner, as before).
    'ROC SMAW Team': (7, 8, [('M4A1', 5), ('T74', 2)], [('SMAW', 1), ('FIM-92F Stinger', 1)],
                      {'M4A1': 3000, 'T74': 2400, 'SMAW': 6, 'FIM-92F Stinger': 2}),   # Tim Gery 9 Dec 14:3x: + 1 FIM-92F, 2 rounds
    # Tim Gery 13 Dec 17:1x UTC (#roc): FGM-148 Team and Kestrel ATGM Team M4A1 -> T91 rifles (same card rounds, 600 a man).
    'ROC FGM-148 Team': (4, 8, [('T91', 4)], [('Javelin LWCLU', 1)], {'T91': 2400, 'Javelin LWCLU': 4}),
    'ROC Spike Team': (4, 8, [('M4A1', 4)], [('Spike LR', 1)], {'M4A1': 2400, 'Spike LR': 4}),
    'ROC Kestrel ATGM Team': (4, 8, [('T91', 4)], [('Kestrel ATGM', 4)], {'T91': 2400, 'Kestrel ATGM': 4}),   # Tim Gery 30 Nov 21:4x: 1 Kestrel ATGM a man   # ROC checklist 30 Nov: FGM-148 Team Spike loadout   # Osama 29 Nov 03:3x: Javelin LWCLU (swapped with the SF Scout; was Javelin)
    # Shawn 28 Nov 21:5x: one M4A1 -> a T75 SFAW close-range LMG 'similar to the MK46' (FA has no Mk46; T75 SFAW = M249 Para, the SF 5.56 LMG, 2.4).
    # ROC checklist 30 Nov: "ASSC cqc loadout remove AXMC" (its man takes an M4A1, 480 rounds); Shawn makes a stand-off loadout
    # Tim Gery 30 Nov 03:2x (#roc), correcting 03:1x (M870): "Update the ASSC CQC loadout to 4 T91 CQC, 2 T75 SFAW, and 2 M1014 (for 7 personnel)"
    # (was 6: 4 M4A1, 1 T75 SFAW, 1 M1014). 8 guns on 7 men: the 7th man's main gun is an M1014 and a T91 CQC man carries the second M1014 as his
    # extra weapon, as in the SF Section. LAWs and flashbang kept. T91 CQC 480 a man, T75 SFAW 1200 a man, M1014 80 a gun.
    # Tim Gery 30 Nov 03:2x, second correction: "5 T91 CQC, 2 T75 SFAW, and 2 M1014, 3 M72A10LAW, 1 flashbang (for 7 personnel)":
    # 7 main guns (5 T91 CQC, 2 T75 SFAW); the shotguns, LAWs and flashbang are extras on 6 different men.
    # Tim Gery 9 Dec 14:5x (#roc): "ASSC Standard Loadout: T91CQC x5, T75SFAW x2, M1014 x2, M72A10 LAW x4, Flashbang x1": LAW 3 -> 4,
    # so all 7 men carry one extra (2 M1014, 4 LAW, 1 flashbang). Everything else as before.
    'ROC ASSC': (7, 10, [('T91 CQC', 5), ('T75 SFAW', 2)], [('M1014', 2), ('M72A10 LAW', 4), ('Flashbang', 1)],
                 {'T91 CQC': 2400, 'T75 SFAW': 2400, 'M1014': 160, 'M72A10 LAW': 4, 'Flashbang': 1}),
    # Tim Gery 30 Nov 03:1x: ASSC stand-off loadout, 7 men: 4 T91K1, 2 T75 SFAW, 1 REPR-20; one man also carries an FGM-148 (regular Javelin, 2 rounds
    # as the old Marine AT). Rounds as the other ROC squads: T91K1 480 a man, T75 SFAW 1200 a man, REPR-20 100 a man.
    # Tim Gery 30 Nov 03:2x: "Change ASSC stand-off armor to 8" (was 10, the CQC value).
    # Tim Gery 5 Dec 04:4x (#roc): "ASSC Standoff configuration changed to: 3x T91K1, 2x T75SFAW, 2x REPR-20, 1x FGM148": one T91K1 -> REPR-20
    # (still 7 men; 480 / 100 a man as before); the FGM-148 (Javelin) man and its 2 rounds unchanged.
    # Tim Gery 9 Dec 14:5x (#roc): "ASSC Standoff Equipment Change: T91K1 x 4, T75SFAW x 3, MGL140 x 2, FGM148 x 1": REPR-20 x2 go;
    # 7 main guns (4 T91K1, 3 T75 SFAW), extras on men 1-3: 2 MGL-140 (120 a man, as the Riflemen), 1 Javelin (2 rounds). Price 80 kept.
    # Tim Gery 13 Dec 16:1x UTC (#roc): "ASSC Stand-off Equipment Configuration: 3x T91K1, 2x T75 SFAW, 2x REPR-20, 2x M320, 1x FGM-148 (2 ammo)":
    # MGL-140 x2 go; 7 main guns (3 T91K1, 2 T75 SFAW, 2 REPR-20; 480 / 1200 / 100 a man as before); extras on the T91K1 men: 2 M320 (here the
    # vanilla M203 58, 48 rounds a man as the ROC Marine; tools/roc/assc_standoff_m320_1213.py swaps it to the ROC M320 copy) and the Javelin (2).
    'ROC ASSC Stand-off': (7, 8, [('T91K1', 3), ('T75 SFAW', 2), ('REPR-20', 2)], [('M203', 2), ('Javelin', 1)],
                           {'T91K1': 1440, 'T75 SFAW': 2400, 'REPR-20': 200, 'M203': 96, 'Javelin': 2}),
}


def squads(t, g, ok, res, rows):
    moved = {}
    W, WA = t['WeaponsJson'], t['WeaponAmmunitionsJson']
    made, out, made_ammo = {}, {}, {}

    def weapon(name):
        donor = DONOR[name]
        if name not in made:
            made[name] = donor if W[donor]['HUDName'].strip() == name else g.add('WeaponsJson', W[donor], {'Name': 'ROC ' + name, 'HUDName': name})
        return made[name], donor
    # Weapon copies keep the IDs they had when the cards first shipped (the FAModels weapon rules and saved decks point at them); a gun added
    # later (Kestrel-2, 27 Nov) takes the next free ID.
    for name in WEAPON_ORDER: weapon(name)
    for name, f in WEAPON_EDIT.items():
        wid, donor = weapon(name); ok(wid != donor, (name, 'WEAPON_EDIT on a shared vanilla weapon row', wid)); g.put('WeaponsJson', wid, f)
    for card, (men, armour, mains, extras, rounds) in SQUADS.items():
        uid = res[card]['unit']
        ok(sum(n for _, n in mains) == men and all(n <= men for _, n in extras) and sum(n for _, n in extras) <= men, (card, 'men vs weapons'))
        tmpl = rows('SquadMembersJson', UnitId=uid)[0]
        for tab in ('SquadMembersJson', 'SquadWeaponsJson', 'WeaponAmmunitionsJson'):
            for r in rows(tab, UnitId=uid): g.remove(tab, r['Id'])
        members = [{**tmpl, 'UnitId': uid, 'PrimaryWeaponId': 0, 'SpecialWeaponId': 0} for _ in range(men)]
        i = 0
        for name, n in mains:
            for m in members[i:i + n]:
                m['PrimaryWeaponId'] = weapon(name)[0]
                # Shawn 28 Nov 12:2x: "TOW-2A needs to be on ground, refer to the US TOW-2A group": a crew weapon's gunner takes the parent's
                # gunner model (US_Army_TOW: kneeling, launcher on its tripod); the rifleman model held the TOW in the air.
                if name in CREW_WEAPONS:
                    _cu = CREW_WEAPONS[name] or int(res[card]['parent'].rsplit('(', 1)[1][:-1])
                    g_ = next(r for r in rows('SquadMembersJson', UnitId=_cu) if r['PrimaryWeaponId'] == weapon(name)[1])
                    m.update({'ModelFileName': g_['ModelFileName'], 'DeathPriority': g_['DeathPriority']})
            i += n
        i = 0
        for name, n in extras:
            for m in members[i:i + n]: m['SpecialWeaponId'] = weapon(name)[0]
            i += n
        # Shawn 28 Nov 12:3x: "fix the pose of other soldiers, especially their hands. Following the vanilla SMAW group": every man had the
        # template row's model (the SMAW carrier's US_Marine_Weapon, a hand raised to the launcher). Squads in PARENT_MODELS take the parent's own
        # model per role: a launcher carrier the parent carrier's, the others the parent's riflemen (rifle models first), in order.
        if card in PARENT_MODELS:
            prow = rows('SquadMembersJson', UnitId=int(res[card]['parent'].rsplit('(', 1)[1][:-1]))
            plain = sorted([r for r in prow if not r['SpecialWeaponId']], key=lambda r: ('rifle' not in r['ModelFileName'].lower(), r['Id']))
            k = 0
            for m in members:
                if m['SpecialWeaponId']:
                    c_ = [r for r in prow if r['SpecialWeaponId'] and r['SpecialWeaponId'] == next((d for nm, d in DONOR.items() if weapon(nm)[0] == m['SpecialWeaponId']), None)]
                    if c_: m.update({'ModelFileName': c_[0]['ModelFileName'], 'DeathPriority': c_[0]['DeathPriority']})
                elif k < len(plain): m.update({'ModelFileName': plain[k]['ModelFileName'], 'DeathPriority': plain[k]['DeathPriority']}); k += 1
        for m in members: m.pop('Id', None); g.add('SquadMembersJson', m)
        sw = next(iter(t['SquadWeaponsJson'].values()))
        # One squad-weapon and ammo row per gun: a gun that is both a main gun and an extra (ASSC M1014, Tim Gery 30 Nov) counts its carriers once.
        merged = {}
        for name, n in mains + extras: merged[name] = merged.get(name, 0) + n
        for order, (name, n) in enumerate(merged.items()):
            wid, donor = weapon(name)
            g.add('SquadWeaponsJson', sw, {'UnitId': uid, 'WeaponId': wid, 'Order': order})
            # The donor gun's own ammo rows, as the PLA designer. Audit 28 Nov: from a carrier with the round set MOST carriers use; the lowest
            # carrier can be an off-deck unit with a hidden tier round (T74/Ksp 58B: unit 434 round 76 at 2.25; units 506/507 round 153 at 1.8;
            # Lateralus 26 Nov 'one name, one set of stats'). Ties keep the lowest carrier, as before.
            sets = {}
            for r in WA.values():
                if r and r['WeaponId'] == donor: sets.setdefault(r['UnitId'], set()).add(r['AmmunitionId'])
            freq = {}
            for u_, a_ in sets.items(): freq[frozenset(a_)] = freq.get(frozenset(a_), 0) + 1
            src = min(sets, key=lambda u_: (-freq[frozenset(sets[u_])], u_))
            if src != min(sets) and name not in moved: moved[name] = (donor, min(sets), src); print(f'ROC DONOR AMMO {name}: weapon {donor} rows from unit {src} (the common round set), not unit {min(sets)}')
            for r in sorted(rows('WeaponAmmunitionsJson', UnitId=src, WeaponId=donor), key=lambda r: (r['Order'], r['Id'])):
                # Shawn's counts are what the card shows = Quantity x carriers x HUDMultiplier (3 on rifle/MG rounds): his Mech. Riflemen 'T75 2400'
                # with 2 gunners = 400 per carrier, the FA M249 standard. ROC audit 28 Nov: dividing by carriers only gave 3x the ammo.
                aid = AMMO_ROW.get(name, r['AmmunitionId'])
                q = max(1, round(rounds[name] / n / (t['AmmunitionsJson'][aid].get('HUDMultiplier') or 1))) if name in rounds else r['Quantity']
                if name in AMMO_EDIT:
                    if name not in made_ammo:
                        made_ammo[name] = g.add('AmmunitionsJson', t['AmmunitionsJson'][aid], {'Name': 'ROC ' + AMMO_EDIT[name]['HUDName'], **AMMO_EDIT[name]})
                    aid = made_ammo[name]
                g.add('WeaponAmmunitionsJson', r, {'UnitId': uid, 'WeaponId': wid, 'Quantity': q, 'AmmunitionId': aid})
        for ua in rows('UnitArmorsJson', UnitId=uid):
            g.put('ArmorsJson', ua['ArmorId'], {'MaxHealthPoints': men * 5, 'ArmorValue': armour})
        res[card]['men'] = men
        out[card] = {'men': men, 'hp': men * 5, 'armour': armour, 'weapons': [f'{x} x{n}' for x, n in mains + extras], 'models': [m['ModelFileName'] for m in members]}
    return {'squads': out, 'weapons': {k: v for k, v in made.items()}}


# ---------- Stage 3 (26 Nov 01:xx): ROC vehicle and aircraft weapons, from Shawn's sheet and tools/roc/WEAPONS-PROPOSAL.md. Shawn 26 Nov 00:5x
# answered the proposal: MQ-9B unarmed and a bit cheaper; Wan Chien initially copied AGM-154 JSOW (superseded by Tim 1 Dec: Kh-59MK2); 76 mm, rockets: change only the round counts;
# missiles keep the copied ranges. A ROC weapon is a renamed copy of a vanilla weapon. The ROC cards share their parents' turret rows, so every
# turret that changes is copied for the ROC card first (with its child turrets): the live US units keep their rows.
# rename: {old weapon: new name | (new name, donor weapon)}; ammo: {old ammo HUDName: new}; drop: weapons whose options go; rounds: {new name: n}
J = {'weapon': 633, 'turret': 868}   # Tim 1 Dec: Wan Chien uses the plane Kh-59MK2 (round 477), not JSOW
# Tim Gery 2 Dec 21:0x (#roc): "Adjust the lethal radius of the Wan Chien missile ... to 200m": own copy of round 477 (shared with the Russian
# planes), HealthAOERadius 65 -> 200; StressAOERadius follows (equal in vanilla). Made last in apply so no other ROC ID moves.
# Tim Gery 4 Dec 00:5x (#roc): "Change the explosion radius of the Wan Chien missile to 200": the card shows twice the stored radius
# (docs/engine/damage-falloff.md), so 200 stored showed 400 m. Stored 200 -> 100 = 200 m on the card.
WAN_AMMO = {'HUDName': 'Wan Chien', 'HealthAOERadius': 100.0, 'StressAOERadius': 100.0}
# Tim Gery 2 Dec 21:0x (#roc): "the aircraft fuel capacity for the Mirage 2000-5 has been changed to 360": LoiteringTime of the card's own
# base mobility row ('Plane F16 Base ...', was 180 from the F-16C template). The 2x fuel-tank row (360) is left as it is.
FUEL_SET = {'ROC Mirage 2000-5': {'Base': {'LoiteringTime': 360.0}}}
# Tim Gery 2 Dec 21:1x (#roc): "Added a ground-attack capability (against vehicles and infantry) to the M39A2 cannon ... and reduced its rate of
# fire to 3,200". Card rate = 60 x HUDMultiplier (10) x mag / cycle, cycle = (100/20 - 1) x 1.0 + (100 - 5) x TimeBetweenShotsInBurst (no reload):
# 0.1 s -> 4,444/min; 0.15526 s -> 3,200/min. Ground attack: own copy of the 20x102 mm round (295, shared by 25 aircraft), TargetType 25 (ground
# position, helicopter, plane) + infantry 2 + vehicle 4 = 31. Made last in apply so no other ROC ID moves.
# Tim Gery 10 Dec 02:4x (#roc): "The rate of fire for the M39A2 cannon has been changed to 1500": cycle = 60 x 10 x 100 / 1500 = 40 s =
# 4 x 1.0 + 95 x gap -> gap 0.378947 s (60,000 / (4 + 95 x 0.378947) = 1,500.0/min). Bursts of 20, 0.8-1.2 s between bursts, unchanged.
M39_SHOT_GAP = 0.378947
# Tim Gery 13 Dec 17:0x UTC (#roc): "Adjusted the M39A2's damage to 6.4/s": DPS = damage x real rate; real rate = card 1,500/min / HUDMultiplier 10
# = 150 rounds/min = 2.5/s -> Damage 6.4 / 2.5 = 2.56 (the FA 20x102 mm round 295 has 2.25 = 5.625/s; vanilla 1.25). Own round only; the other 25 aircraft keep 295.
M39_AMMO = {'TargetType': 31, 'Damage': 2.56}
# Tim Gery 2 Dec 21:2x (#roc): "Add 250 kg of vehicle supplies to the CM32 and CM33", then "What I'm looking for is on-board resupply - something
# like the CM34". The CM-34 resupplies through ability slot 3 = vanilla row 109 'Supply Light' (250 points; Full Load slot options). The CM-32 /
# CM-33 armour-slot options leave slot 3 empty, so they set it to the same row (ability-row reuse), and their unit list carries 109 instead of 108.
RESUPPLY = {'cards': ['ROC CM-32', 'ROC CM-33'], 'ability': 109}
# Tim Gery 2 Dec 21:2x (#roc): "Add a dash skill to ROC Marine and ROC Marine AT". Both copied Troopers AT's 2000198 'Sprint Smoke' (sprint off, the
# 4 Nov ATGM-infantry rule); vanilla 11 is the same row with IsInfantrySprint on (ROC Riflemen / Reserver use it). Link 11 (ability-row reuse).
# Tim Gery 2 Dec 21:3x: "Remove the sprint skill from the ROC Marine AT" -> Marines only; Marines AT keep 2000198 (no sprint).
SPRINT = {'cards': ['ROC Marine'], 'from': 2000198, 'to': 11}
# Tim Gery 2 Dec 23:0x (#roc): "Remove the armor component options for the Antelope": the B-kit armour + smoke option goes; standard armour
# stays as the only (default) choice. Removed last in apply: an earlier removal would move every later ROC option ID (saved decks).
# Tim Gery 2 Dec 23:1x: "Remove the armor component options for the Land Sword 2": its Uparmored option (+10) goes the same way.
ARMOR_OFF = {'ROC Antelope': 'Bkit', 'ROC Land Sword II': 'Uparmored'}
# Tim Gery 3 Dec 02:4x (#roc): "Add an Explosive Reactive Armor (ERA) upgrade option for the CM11 (cost: 10 points). This increases frontal
# protection against chemical energy (CE) to 700, and side protection to 450." The CM-11 takes its armour from the M60A1 'Unit variant' slot
# (vanilla: M60A1 default / M728 CEV, each with its own ArmorId); a second armour slot would fight it (the CM-32 add-on armour problem). So the
# ERA is a second option in that slot: a copy of the default armour row with these HEAT values, priced default + 10. Added last in apply.
# Tim Gery 3 Dec 02:4x: "Provide an upgrade option for the CM11's Explosive Reactive Armor (ERA), increasing frontal kinetic energy protection
# to 350 and side protection to 200": the same ERA option now also sets KE (was 250 / 100). Price unchanged.
ARMOR_ADD = {'ROC CM-11': {'label': 'ERA', 'cost': 10, 'values': {'HeatArmorFront': 700, 'HeatArmorSides': 450, 'KinArmorFront': 350, 'KinArmorSides': 200}}}
# Tim Gery 3 Dec 02:3x (#roc): "Add a 76mm APFSDS ... round to the M41D. Range: 1200m; Penetration: 225mm at close range, 175mm at long range;
# Damage: 8; Ammo capacity: 25 rounds." New round = copy of the vanilla 105 mm M900A1 (ammo 23, raw range 600 = 1,200 m on the card) with
# these values, loaded in the M32K1 next to its 20 HEAT / 20 HE. (card, gun HUD name, template round, round fields, rounds). Added last in apply.
ROUND_ADD = [('ROC M41D', 'M32K1 76mm', 23, {'Name': 'ROC 76mm APFSDS', 'HUDName': '76mm APFSDS', 'Damage': 8.0, 'GroundRange': 600.0,
                                              'PenetrationAtMinRange': 225.0, 'PenetrationAtGroundRange': 175.0}, 25)]
# Tim Gery 2 Dec 23:3x (#roc): "The Tien Kung III is adding a long-range radar, similar to the PAC-3 MSE": vanilla 59 'Radar LongRange Static'
# (PAC-2 / PAC-3 / PAC-3 MSE). The TK-III's PAC-2 copy had it, but flatten keeps only option abilities, so it was dropped. Added last.
RADAR_ADD = {'ROC Tien Kung III': 59}
# Tim Gery 3 Dec 00:0x (#roc): "Remove the M3P for the Antelope": the M3P .50 leaves the Antelope's own Avenger turret copy (weapon link and
# its ammo row). Removed last in apply so no other ROC ID moves. The turret model is unchanged.
GUN_OFF = {'ROC Antelope': 'M3P Browning'}
# Tim Gery 3 Dec 00:5x (#roc): "Provide a 10-point smoke grenade upgrade for the CM11, M60A3, and CM12": the vanilla Humvee TOW-2 smoke slot
# (modification 565 'Custom_Slot_Smoke_launchers': 1990 none / 1991 smoke pods +10) copied onto each tank, with the no-model smoke row 2000195
# (same smoke round 2000194 as the Humvee's 2000209, which also draws a pod model). Ability links 4 and 2000195 added. Added last in apply.
# Tim Gery 3 Dec 02:1x (#roc): "Add a 10-point smoke grenade option for the M41D": same slot, appended last so no earlier ROC ID moves.
# Tim Gery 3 Dec 10:5x (#roc): IDF (F-CK-1) upgrade "Experimental Advanced Stealth Coating" (25 points): stealth +0.25 to 1.25 (raw 0.8) and ECM +5 %.
# ECM comes from the ECM slot's Ability1 (default 15 %, ECM pod +30 = 25 %); a second slot setting Ability1 would fight it, so the coating is two more
# options in that slot: coating 20 % (+25, the default option's mounts: no pod model) and coating + pod 30 % (+55, the pod option's), each linking an existing ECM row equal to the pod's but for the ECM
# (46 = 0.8, 2001401 = 0.7; ability-row reuse). Added last in apply: no ROC ID moves.
# Tim Gery 5 Dec 21:3x (#roc) set +0.35 (raw 0.7407); Osama 6 Dec 01:33 (#roc): "Silent Eagle is 1.25 stealth ... FCK coating doesn't have
# internal pylons ... maybe we can do 1.25", Tim 01:3x: "Reverted ... back to 1.25". Card stealth 1.0 -> 1.25 = raw 0.8. Cost 25 / 55, ECM +5 % unchanged.
ECM_COATING = {'card': 'ROC F-CK-1', 'label': 'Experimental Advanced Stealth Coating', 'cost': 25, 'ecm': 0.05, 'stealth': 0.8}
SMOKE_ADD = {'cards': ['ROC CM-11', 'ROC M60A3 TTS', 'ROC CM-12', 'ROC M41D'], 'mod': 565, 'none': 1990, 'smoke': 1991, 'ability': 2000195, 'cost': 10}
# Tim Gery 3 Dec 10:4x (#roc): "Add an upgrade option called "Have Glass V" for the F-16V ... Cost: 20 points. Increases the stealth value by 0.25,
# bringing it to 1.25." Card stealth 1.25 = raw 0.8 (the card shows 1 / raw; F-16V raw 1.0), set by the option's StealthOverride (vanilla: Stryker RV,
# BRM-3K, MDP-01). Its own slot (copy of the vanilla M7 BFIST 'Custom_Slot_Modernization' 494) with a free default, so it adds to the weapon,
# ECM and designator choices. Options copy 1777 with every field blank except these. Made last in apply (no ROC ID moves).
# Tim Gery 4 Dec 06:5x (#roc): "Give the M41D a 10-point upgrade option called "Fire Control and Optics Upgrade." Once applied, the view range
# becomes "Very Good," and the vehicle gains the ability to fire accurately while on the move." A second option in the M41D's weapon package slot,
# as vanilla does turret alternatives (M60A1 12 / 895): own copies of the main turret, its M32K1 (CanShootOnTheMove True, StabilizerQuality 1.0,
# as the PT-76 D-56TS) and the cupola child; MainSensorId 26 (Very Good Optics NonDefault Model), the sensor vanilla optronic upgrades use
# (T-90M Razvedchik, BRDM-2M). The standard option keeps Good optics and the stop-to-fire gun (8db25e0b). Made last, so no other ROC ID moves.
M41D_FCS = {'card': 'ROC M41D', 'label': 'Fire Control and Optics Upgrade', 'cost': 10, 'sensor': 26, 'gun': 'M32K1 76mm'}
# Tim Gery 5 Dec 09:3x (#roc): "Upgrade options for the ROC's MQ-9B: ECM pod (+10 ECM) and DRICM (+15 ECM)" (DIRCM). The MQ-9B is unarmed, so
# it has no modification left: one ECM slot (copy of the vanilla F-16C 'Custom_Slot_ECM' 302: options 872 none / 873 pod) with none, ECM pod 10 %
# and DIRCM 15 %, one or the other. Abilities.AddAbility (0x2B7D90, BA 27085931) copies ECM when > 0 and copies flares when the row's IsDecoy is
# set; the vanilla pod rows 31 (0.9) and 52 (0.85) set IsDecoy (25 flares), and the MQ-9 has none, so the options link ECM-only rows (copies with
# IsDecoy off and no decoy values; reused if one exists). Prices are my pick: 30 = the vanilla F-16C pod (+10 %), 45 = the same rate for +15 %.
# Tim Gery 5 Dec 09:4x (#roc): "MQ-9B Loadout: Default (Unarmed); Light Strike: 4x AGM-114K (Magazine Capacity = 2); Strike: 4x GBU-54 JDAM".
# The card stays unarmed by default (VEH 'unarmed' strips the vanilla pylons) and gets one weapons slot (copy of the vanilla MQ-9 inner-pylon slot
# 74; the leftover outer-pylon slot holding only its 'Empty' option goes) made from the vanilla MQ-9's own mounts: Light Strike = 2x 'PylonTurret Hellfire x2 UAV' 1252 (weapon 961, MagazineSize 2, 2 a rail) on
# Turret0/1 as vanilla option 207; Strike = 4x 'PylonTurret GBU54 x1' 531 on Turret0-3 as vanilla 1555 + 1557. AGM-114K = the MQ-9's UAV
# Hellfire 47 (steep launch from altitude: LaunchMarginAngle 85, loft) with the warhead of the vanilla AGM-114K 164 (helicopter round). Prices
# are my pick: 20 = vanilla MQ-9 4x Hellfire (option 207), 15 = vanilla 2x GBU-54 inner 10 + outer 5.
# Tim Gery 5 Dec 19:5x (#roc): "Light Strike: 8x AGM-114K (Magazine Capacity = 2)" (was 4x): the Hellfire x2 rail 1252 on all four pylons
# (Turret0-3, as vanilla inner option 207 + outer option 331, 8 Hellfires); price 35 = vanilla 20 + 15. Strike and the option IDs stay.
MQ9B_ARMS = {'card': 'ROC MQ-9B', 'parent': 103, 'mod': 74, 'none': 332, 'uav': 47, 'k': 164,
             'warhead': ('HUDName', 'Damage', 'TargetType', 'PenetrationAtMinRange', 'PenetrationAtGroundRange', 'HealthAOERadius', 'StressAOERadius'),
             'options': [('Light Strike: 8x AGM-114K', 1252, 961, 4, 35, 'HELLFIRE_X2'), ('Strike: 4x GBU-54 LJDAM', 531, 375, 4, 15, 'GBU54')]}
MQ9B_ECM = {'card': 'ROC MQ-9B', 'mod': 302, 'none': 872, 'pod': 873,
            'options': [('Custom_Option_ECM_pod', 31, 30), ('DIRCM', 52, 45)]}
UPGRADE_ADD = {'card': 'ROC F-16V', 'label': 'Have Glass V', 'cost': 20, 'mod': 494, 'option': 1777, 'picture': 'ECM', 'fields': {'StealthOverride': 0.8}}
# Tim Gery 2 Dec 22:3x (#roc): "Change the F-5E's light strike loadout to 2 AIM-9s and 5 BLU-1 fire bombs (similar to MK-77 fire bombs)".
# Tim Gery 2 Dec 22:5x: "... 2 AIM-9s and 4 BLU-1 fire bombs" (final; 5 before).
# BLU-1 = renamed copy of the vanilla Mk77 (ammo 300; weapon 404 x1 on pylon 563), same stats. One bomb on each of the F-16 frame's four bomb
# stations (1-4). Price = vanilla Mk77 pair 40 (AV-8B 919) -> 20 a bomb: 2x AIM-9 25 + 4 x 20 = 105 (was 65 with 4x Mk82). Replaces the Light
# Strike stores from aircraft-loadouts-20261201.json. Made last so no other ROC ID moves.
LIGHT_STRIKE = {'card': 'ROC F-5F', 'ammo': 300, 'packs': {1: (404, 563)}, 'slots': {3: 1, 4: 1, 1: 1, 2: 1}, 'per_bomb': 20, 'aim9': 25,
                'ui': 'Light Strike: 2x AIM-9, 4x BLU-1', 'picture': 'MK77_FIREBOMB'}
# Tim Gery 2 Dec 20:1x (#roc): "Change the ammunition for the M60A3 and CM12 ... to DM63, and adjust their penetration to 300-350":
# one shared DM63 copy of the M900A1 (375/325) (was CM-12 DM63 300/250, M60A3 DM33 300/250). Tim 2 Dec 20:2x: "300 at long range and 350 at
# close range" (final; his 20:2x message before it had them reversed). Tim 3 Dec 04:3x: "Change the DM63 ammunition ... to 300mm-375mm"
# -> 375 close / 300 long (higher at close range, as his 20:2x order).
DM63_PEN = {'PenetrationAtMinRange': 375 / 375, 'PenetrationAtGroundRange': 300 / 325}
# Tim Gery 2 Dec 20:3x (#roc): "Change the main gun reload time for the M60A3, CM12, and CM11 ... to 3-5 seconds" (vanilla M68 5-6 s).
# weapon_set: fields on the card's own weapon copies, by new name. The CM-11 gets its own M68E1 copy for this (weapon 11 is shared by the K1,
# M48A5K, M60A1, M728 CEV and Type 74).
# Tim Gery 4 Dec 01:5x (#roc): "Change the penetration of the KE-W A1 APFSDS to 475mm - 525mm" (525 close / 475 long), replaced by
# Tim Gery 4 Dec 03:4x (#roc): "update its ammunition penetration values to match those of the M829A1": pen_from copies both penetration
# fields from the M829A1 APFSDS rows (M1A2 / M1A1HC, which must agree) at build time, so the KE-W A1 follows any later M829A1 change.
# Tim Gery 9 Dec 04:1x (#roc): "Change the reload time for the CM11, CM12, and M60A3 TTS to 3.5-5 seconds" (was 3-5 s).
M68_RELOAD = {'MagazineReloadTimeMin': 3.5, 'MagazineReloadTimeMax': 5.0}
VEH = {
    # Shawn 28 Nov 12:2x: "No weapons for MTWV" (the MTV's self-defence weapon and armour-kit slots go).
    'ROC MTWV': {'drop_options': '.', 'unarmed': True},
    'ROC F-CK-1': {'rename': {113: 'TC-1', 118: 'TC-2'}, 'ammo': {'AIM-9': 'TC-1 Sky Sword I', 'AMRAAM': 'TC-2 Sky Sword II'},
                   'drop': {230, 387, 393, 394, 373}, 'standoff': 'Wan Chien',
                   'ui': [('AIM-9 Sidewinder', 'TC-1 Sky Sword I'), ('AIM-120 AMRAAM', 'TC-2 Sky Sword II'), ('AIM-9', 'TC-1'), ('AIM-120', 'TC-2')]},
    # ROC checklist 30 Nov (Tim Gery 02:1x, #roc: "F5E remove ECM"): no ECM pod slot, and the default ECM becomes the x1.0 row with the same flares.
    # Tim Gery 2 Dec 22:5x (#roc): "Adjust the F-5E's M39A2 cannon ammunition to 560 rounds": 56 x HUDMultiplier 10 (was 51, the F-16C's M61 load).
    # Tim Gery 4 Dec 00:4x (#roc): "Change the sound effects of the M39A2 cannon to those of the GSh-30-1": firing sound = weapon AudioPreset
    # (M61 -> the GSh-30-1's, vanilla rows 120 / 241). Round 295 impact sound and all visual effects unchanged.
    'ROC F-5F': {'rename': {88: 'M39A2 20mm'}, 'weapon_set': {'M39A2 20mm': {'TimeBetweenShotsInBurst': M39_SHOT_GAP, 'AudioPreset': 'WEAPON_SOUND_PRESET_AIR_PLANEGUN_GSH301'}}, 'rounds': {'M39A2 20mm': 56},
                 'drop': {118, 393, 394, 373}, 'no_ecm': True},
    'ROC F-16A': {'rename': {118: ('Sparrow', 371)}, 'drop': {230, 387, 393, 394, 373},
                  'ui': [('AIM-120 AMRAAM', 'AIM-7 Sparrow'), ('AIM-120', 'AIM-7')]},
    'ROC Mirage 2000-5': {'rename': {88: ('DEFA 554 30mm', 241), 118: 'MICA EM', 113: 'MICA IR'}, 'turret_rename': {'Wingtip': {113: 'Magic II'}}, 'ui_auto': True,
                          'ammo': {'AMRAAM': 'MICA EM', 'AIM-9': 'MICA IR'}, 'ammo_by_weapon': {'Magic II': {'AIM-9': 'Magic II'}}, 'drop': {230, 387, 393, 394, 385, 389, 373},
                          },
    # Tim Gery 3 Dec 00:0x (#roc): "Change Antelope to allow firing while moving" (own TC-1L copy; was False, the SLAMRAAM AIM-9 donor's).
    'ROC Antelope': {'rename': {26: ('TC-1L', 621)}, 'drop': {16}, 'ammo': {'AIM-9': 'TC-1L Sky Sword I'}, 'rounds': {'TC-1L': 4}, 'ui_auto': True,   # 4 missiles: one pod option
                     # Tim Gery 3 Dec 19:5x: radar back (mobile 60), so the option B Sosna ranges go: TC-1L 1050 / 775 raw again (2100 / 1550 m, 3150 m with the radar).
                     'weapon_set': {'TC-1L': {'CanShootOnTheMove': True}},
                     # Tim Gery 4 Dec 06:4x (#roc): "Set the blast radius of the TC-1L to 40m": the card shows 2x the stored radius (as the
                     # Wan Chien), so HealthAOERadius / StressAOERadius 15 -> 20. Own 'TC-1L Sky Sword I' copy only; AIM-9 ground 465 unchanged.
                     # Tim Gery 8 Dec 04:1x (#roc): "Reduce the explosion radius of Antelope's TC1L to 35m": 20 -> 17.5 stored (35 m card).
                     'ammo_scale': {'TC-1L Sky Sword I': {'HealthAOERadius': 17.5 / 15, 'StressAOERadius': 17.5 / 15}}},
    'ROC Land Sword II': {'rename': {619: 'TC-2 SAM', 620: 'TC-2 SAM'}, 'ammo': {'AMRAAM': 'TC-2 Sky Sword II'}, 'drop': {621, 620},   # 19:1x: only 4x TC-2
                          'ui': [('AIM-120', 'TC-2')],
                          # Tim Gery 3 Dec 20:3x (#roc): "Change the TC2 SAM speed to 2400": the card shows 2x MaxSpeed (HJ-10 150 = 300 m/s),
                          # so MaxSpeed 600 -> 1200. Acceleration 300 -> 600 too: 300/s for BurnTime 3.35 s tops out at 1005 and never reaches
                          # 1200; at 600/s it reaches top speed after 2 s, as before. Table ranges (1100 / 900 raw) unchanged.
                          # Tim Gery 4 Dec 06:4x (#roc): "set the blast radius of the TC-2 SAM to 60m": card = 2x stored, so 15 -> 30 (health and
                          # stress). Own ground copy only: AMRAAM ground 464 and the F-CK-1's air TC-2 are unchanged.
                          # Tim Gery 5 Dec 04:5x (#roc, with SLAMRAAM / Land Sword II v2 Armory cards): "only 25% faster than the SLAMRAAM's
                          # AIM-120". The cards show MaxSpeed x 3.6 (km/h), not 2x: AMRAAM ground 464 MaxSpeed 600 = 2160, the 3 Dec x2 = 4320.
                          # So x1.25: MaxSpeed 750 = 2700 on the card; Acceleration 375 (top speed after 2 s, inside the 3.35 s burn).
                          # Tim Gery 8 Dec 04:2x (#roc): "The explosion radius of the TC2SAM on the Land Sword 2 has been changed to 45m": 30 -> 22.5 stored (45 m card).
                          'ammo_scale': {'TC-2 Sky Sword II': {'MaxSpeed': 1.25, 'Acceleration': 1.25, 'HealthAOERadius': 1.5, 'StressAOERadius': 1.5}}},
    # Shawn 27 Nov 19:1x: "No M240 on Tien Kung III", "Duplicate this to Tien Kung III" (PAC-3 MSE: no self-defence weapon, default armour)
    # Shawn 28 Nov 02:3x: "Duplicate the data of PAC-2 to TK-III but with Final Homing", "TK-III only has 4 x Missiles, no other options",
    # "The Price of Tien Kung III becomes 240": PAC-2 4-missile launcher, the PAC-2 round with the PAC-3 round's seeker, no option rows, 240 pts.
    'ROC Tien Kung III': {'rename': {236: 'TK-III'}, 'ammo': {'MIM-104E GEM+': 'TK-III'}, 'ammo_from': {'TK-III': {'Seeker': 263}},
                          'drop': {238, 27, 18, 21}, 'drop_options': 'Bkit', 'default': 236, 'flatten': True, 'set_cost': 240},
    'ROC Kung Feng VI': {'rename': {92: 'Kung Feng VI', 712: 'Kung Feng VI'}, 'ammo': {'122mm HE': '117mm HE', '122mm SMOKE': '117mm WP'},
                         'drop': {571, 573}, 'rounds': {'Kung Feng VI': 45}, 'ui_auto': True,
                         # Tim Gery 5 Dec 04:5x (#roc): "Changed the volley duration of the Kung Feng 6 to 15/30/45", read as the Thunderbolt-2000
                         # salvo change (4 Dec): salvos of 15 / 30 / 45 rockets 1 s apart (was 10 / 20 / 40 at 0.3 s, the Grad's); magazine 40 -> 45
                         # so the long salvo empties the 45 rounds. Both own copies (117mm HE and 117mm WP); Grad 92 untouched.
                         'weapon_set': {'Kung Feng VI': {'MagazineSize': 45, 'TimeBetweenBurstsMin': 1.0, 'TimeBetweenBurstsMax': 1.0,
                                                         'ShortGroundAttackBurst': 15, 'NormalGroundAttackBurst': 30, 'LongGroundAttackBurst': 45}}},
    'ROC Thunderbolt-2000': {'rename': {263: 'MK45 230mm', 264: ('MK15 117mm', 92), 265: ('MK30 180mm', 263)},
                             'ammo': {'227mm HE': '230mm HE', '122mm HE': '117mm HE'}, 'ammo_by_weapon': {'MK30 180mm': {'227mm HE': '180mm HE'}},
                             'rounds': {'MK45 230mm': 12, 'MK15 117mm': 60, 'MK30 180mm': 27}, 'ui_auto': True,
                             # Tim Gery 2 Dec 22:5x (#roc): "the maximum range of the 180mm configuration ... adjusted to 4,600m, and the resupply
                             # value for a single rocket has been changed from 580kg to 280kg": the card shows 2x the stored range
                             # (docs/engine/missile-flight.md), so GroundRange 2900 -> 2300; SupplyCost 580 -> 280. Own '180mm HE' copy only.
                             # Tim Gery 4 Dec 06:3x (#roc): "the ammunition replenishment time has been adjusted from 30 seconds per round to
                             # 18 seconds per round. The duration for a full salvo has been changed to 9, 18, and 27 seconds": ResupplyTime 30 -> 18;
                             # salvos of 9 / 18 / 27 rockets (one pod, two, all three) at 1 s apart (was 4 / 6 / 12 at 2 s, the M270's); the
                             # magazine holds all 27 so the long salvo is not cut at 12.
                             'ammo_scale': {'180mm HE': {'GroundRange': 2300 / 2900, 'SupplyCost': 280 / 580, 'ResupplyTime': 18 / 30}},
                             'weapon_set': {'MK30 180mm': {'MagazineSize': 27, 'TimeBetweenBurstsMin': 1.0, 'TimeBetweenBurstsMax': 1.0,
                                                           'ShortGroundAttackBurst': 9, 'NormalGroundAttackBurst': 18, 'LongGroundAttackBurst': 27},
                                            # Tim Gery 4 Dec 06:3x (#roc): "Adjust the salvo duration for the 117mm configuration ... to 20/40/60", read as
                                            # for the 180mm: salvos of 20 / 40 / 60 rockets 1 s apart (was 10 / 20 / 40 at 0.3 s, the Grad's); magazine 40 -> 60.
                                            'MK15 117mm': {'MagazineSize': 60, 'TimeBetweenBurstsMin': 1.0, 'TimeBetweenBurstsMax': 1.0,
                                                           'ShortGroundAttackBurst': 20, 'NormalGroundAttackBurst': 40, 'LongGroundAttackBurst': 60}},
                             # Tim Gery 3 Dec 20:0x (#roc): the 27x 180mm option renamed the card "M270A1 ATACMS" (the M270A1 ATACMS option's
                             # ReplaceUnitName); "change it back to Thunderbolt-2000": no rename (None, as on 1858 vanilla options).
                             'option_set': {'27x 180mm HE': {'ReplaceUnitName': None, 'OptionPicture': 'MLRS_HE'}}},
    # Shawn 27 Nov 19:0x: "数据参考PT-76主炮的数据" - the gun is a copy of the PT-76 D-56TS 76mm (weapon 321) and fires the PT-76's own rows
    # (76mm HEAT / 76mm HE, shared, not copied); was a 105mm M68E1 copy with renamed rounds.
    # Tim Gery 4 Dec 00:3x (#roc): "M41D Main Gun: Firing While Moving Prohibited" (own M32K1 copy; the PT-76 donor row 321 is untouched).
    'ROC M41D': {'rename': {579: ('M32K1 76mm', 321)}, 'drop': {257}, 'ui_auto': True, 'hp': 10,   # no Shillelagh: one gun option; Osama 29 Nov 03:3x: 10 HP
                 'weapon_set': {'M32K1 76mm': {'CanShootOnTheMove': False}}},
    'ROC M110A2': {'rename': {636: 'M201 203mm'}, 'drop': {710}},
    # Shawn 27 Nov 19:0x: "Armor of CM-11 and CM-12 changed to similar to M10 Booker, and the price can be reduced by 10 for both."
    # Osama 29 Nov 04:0x ("look up the CM-11, CM-12 and M60A3 TTS ... War Thunder ... convert into our system", "apply those changes", "the tanks",
    # "CM-11 let's give it the 375 ke penetration"; work/roc-wt-20261129/REPORT.md): War Thunder values on our scale.
    # - CM-11 / CM-12: M60 hull + M48 turret, no ERA in WT -> the M48A5K's armour (1281: KE 250/100/60/60, HEAT 300/150/60/60, HP 14).
    #   CM-11 keeps the M900A1 (375/325). CM-12 (not in WT; CM-11 analogue) fires DM63-class 430 mm x 0.72 = 300/250 (own round copy).
    # - M60A3 TTS: same WT armour as the M60A1 but no ERA -> both armour rows KE 300/100/60/60, HEAT 250/200/60/80 (the M60A1 base row);
    #   DM33 421 mm x 0.72 = 300/250 (own round copy). Prices unchanged. Both now fire DM63 375 close / 300 long (DM63_PEN, Tim Gery 3 Dec).
    'ROC CM-11': {'drop': {649}, 'armor_from': 1281, 'cost_delta': -10, 'rename': {11: 'M68E1 105mm'}, 'weapon_set': {'M68E1 105mm': M68_RELOAD}},
    'ROC CM-12': {'drop': {649}, 'armor_from': 1281, 'cost_delta': -10, 'rename': {11: 'M68A1 105mm'}, 'weapon_set': {'M68A1 105mm': M68_RELOAD}, 'ammo': {'M900A1 APFSDS': 'DM63 APFSDS'},
                  'ammo_scale': {'DM63 APFSDS': DM63_PEN}, 'need_round': 'DM63 APFSDS'},
    'ROC M60A3 TTS': {'drop': {649}, 'rename': {11: 'M68 105mm'}, 'weapon_set': {'M68 105mm': M68_RELOAD}, 'ammo': {'M900A1 APFSDS': 'DM63 APFSDS'},
                      'ammo_scale': {'DM63 APFSDS': DM63_PEN}, 'need_round': 'DM63 APFSDS',
                      'armor_set': {'KinArmorFront': 300, 'KinArmorSides': 100, 'KinArmorRear': 60, 'KinArmorTop': 60,
                                    'HeatArmorFront': 250, 'HeatArmorSides': 200, 'HeatArmorRear': 60, 'HeatArmorTop': 80}},
    'ROC CM-32': {'drop': {76, 23, 21}, 'default': 18, 'flatten': True},   # Shawn 27 Nov 18:4x: base CM-32 = Stryker M2 station only (VARIANTS)
    'ROC CM-33': {'rename': {21: 'T91 40mm AGL'}, 'drop': {76, 23, 18}, 'default': 21, 'flatten': True},
    'ROC CM-34': {'rename': {27: 'T74'}, 'drop': {76, 21, 18}, 'default': 23, 'flatten': True,   # Shawn 27 Nov 14:4x: no option rows; 30mm fixed, no SRAT/Trophy
                  # Tim Gery 1 Dec: "70 armor-piercing rounds and 140 high-explosive rounds" (card = Quantity x HUDMultiplier 2; Stryker ICV 52 / 104)
                  'card_rounds': {'30x173mm API': 70, '30x173mm HEI-T': 140}},
    # Shawn 26 Nov 02:3x: "CM-22 just keeps the data as 120mm but rename the weapon by 107mm and reduce the damage value by around 20%"
    'ROC CM-22': {'rename_hud': {'M121': 'M30 107mm'}, 'ammo': {'120mm HE': '107mm HE', '120mm smoke': '107mm smoke'},
                  'ammo_scale': {'107mm HE': {'Damage': 0.8}}, 'ui_auto': True},
    # Hsiung Feng IIE (sheet: "HF-IIE Land-Attack Cruise Missile", Iskander as the ground-strike proxy): the Iskander-K cruise options only,
    # renamed; the ballistic Iskander-M HE and cluster options go. Ranges and round counts stay the Iskander-K's (the stage 3 missile rule).
    'ROC Hsiung Feng IIE': {'rename': {317: 'HF-IIE', 318: 'HF-IIE'}, 'ammo': {'9M728': 'HF-IIE'}, 'drop': {316, 711}, 'ui_auto': True},
    # Shawn's sheet row 30: "M1A2 SEP v3 (no APS)" - the Trophy / TUSK APS options go; Default, TUSK armor and TUSK2 armor stay.
    'ROC M1A2T': {'drop_options': r'APS', 'rename': {266: 'M256 120mm'}, 'ammo': {'M829A3 APFSDS': 'KE-W A1 APFSDS'}, 'need_round': 'KE-W A1 APFSDS',
                  'pen_from': {'KE-W A1 APFSDS': 'M829A1 APFSDS'}},   # Osama 29 Nov 03:3x: 'Its ammo is KE-W A1 apfsds' (own copy of the SEP v2's APFSDS, stats unchanged)
    'ROC Chung Hsiang II': {'unarmed': True},
    # ROC checklist 30 Nov (Osama, #roc): "JLTV ... split into 2 units. JLTV and JLTV AT. JLTV AT replace the sniper with Javelin, and then another
    # loadout with the Carl Gustav M4", "JLTV keep the one with no one on top as a separate unit (just the mg)". The M-ATV frame puts a sniper
    # (M107 turret 961) on top in every weapon option: 'strip' takes it off the options. JLTV: M2 only (the Mk19 option goes). JLTV AT (M-ATV
    # Javelin frame): M2 + Javelin, and a cloned option with the Javelin swapped for a Carl Gustaf M4 (copy of the M3E1 MAAWS 505).
    'ROC JLTV': {'strip': {692}, 'drop': {21}},
    'ROC JLTV AT': {'strip': {692}, 'drop': {21}, 'clone_option': {'from': 'Custom_Option_M2_HMG_Javelin', 'ui': 'M2 HMG + Carl Gustaf M4',
                                                                  'swap': {76: ('Carl Gustaf M4', 505)}}},
    'ROC MQ-9B': {'unarmed': True, 'cost_factor': 0.8},
}


def vehicles(t, g, ok, res, rows):
    W, A, T, TW = t['WeaponsJson'], t['AmmunitionsJson'], t['TurretsJson'], t['TurretWeaponsJson']
    made_w, made_a, out = {}, {}, {}
    tfields = [f'Turret{i}Id' for i in range(21)]

    def wcopy(src, name):
        if (src, name) not in made_w: made_w[(src, name)] = g.add('WeaponsJson', W[src], {'Name': 'ROC ' + name, 'HUDName': name})
        return made_w[(src, name)]

    def acopy(src, name, scale=None):
        if (src, name) not in made_a:
            made_a[(src, name)] = g.add('AmmunitionsJson', A[src], {'Name': 'ROC ' + name, 'HUDName': name,
                                        **{k: round(A[src][k] * f, 3) for k, f in (scale or {}).items()}})
        return made_a[(src, name)]

    def donor_rows(w):
        src = min(r['UnitId'] for r in t['WeaponAmmunitionsJson'].values() if r and r['WeaponId'] == w)
        return sorted(rows('WeaponAmmunitionsJson', UnitId=src, WeaponId=w), key=lambda r: (r['Order'], r['Id']))

    def opts(uid):
        return [o for m in rows('ModificationsJson', UnitId=uid) for o in rows('OptionsJson', ModificationId=m['Id'])]

    def tw(tid): return [r['WeaponId'] for r in rows('TurretWeaponsJson', TurretId=tid)]
    for card, spec in VEH.items():
        uid = res[card]['unit']; before = sorted({W[w]['HUDName'] for r in rows('WeaponAmmunitionsJson', UnitId=uid) for w in [r['WeaponId']]})
        drop = set(spec.get('drop', set())) | set(spec.get('strip', set()))
        if spec.get('unarmed'): drop = {r['WeaponId'] for r in rows('WeaponAmmunitionsJson', UnitId=uid)}
        # 0. strip: turrets that carry only stripped weapons leave every option (the option itself stays)
        for o in opts(uid):
            cut = {f: 0 for f in tfields if o.get(f) and tw(o[f]) and set(tw(o[f])) <= set(spec.get('strip', ()))}
            if cut: g.put('OptionsJson', o['Id'], cut)
        # 1. options: drop those carrying a dropped weapon; keep a default in every modification
        for m in rows('ModificationsJson', UnitId=uid):
            os_ = rows('OptionsJson', ModificationId=m['Id'])
            gone = [o for o in os_ if any(w in drop for f in tfields if o.get(f) for w in tw(o[f]))]
            if spec.get('drop_options'): gone += [o for o in os_ if o not in gone and re.search(spec['drop_options'], o['UIName'] or '')]
            for o in gone: g.remove('OptionsJson', o['Id'])
            left = [o for o in os_ if o not in gone]
            if not left: g.remove('ModificationsJson', m['Id']); continue
            want = spec.get('default')
            if want: [g.put('OptionsJson', o['Id'], {'IsDefault': any(w == want for f in tfields if o.get(f) for w in tw(o[f]))}) for o in left]
            elif gone and not any(o['IsDefault'] for o in left): g.put('OptionsJson', left[0]['Id'], {'IsDefault': True})
        # 2. base turrets: drop those that carry a dropped weapon and no option uses any more (and their child turrets)
        used = {o[f] for o in opts(uid) for f in tfields if o.get(f)}
        tu = rows('TurretUnitsJson', UnitId=uid)
        dead = {r['TurretId'] for r in tu if r['TurretId'] not in used and any(w in drop for w in tw(r['TurretId']))}
        dead |= {r['TurretId'] for r in tu if T[r['TurretId']].get('ParentTurretId') in dead}
        for r in tu:
            if r['TurretId'] in dead: g.remove('TurretUnitsJson', r['Id'])
        # 3. renames: copy every turret that carries a renamed weapon (children follow their copied parent)
        ren = dict(spec.get('rename', {}))
        for hud, new in spec.get('rename_hud', {}).items():   # every weapon row of that name the card carries
            for r in rows('WeaponAmmunitionsJson', UnitId=uid):
                if W[r['WeaponId']]['HUDName'].strip() == hud: ren[r['WeaponId']] = new
        newid = {}                                   # (old weapon, new name) -> new weapon id
        for w, v in ren.items():
            name, src = (v if isinstance(v, tuple) else (v, w))
            newid[(w, name)] = wcopy(src, name)
        for name, fields in spec.get('weapon_set', {}).items():   # own copies only: a renamed weapon is a new ROC row
            hit = [nw for (w, nm), nw in newid.items() if nm == name]; ok(hit, (card, 'weapon_set: no own copy named', name))
            for nw in hit: g.put('WeaponsJson', nw, fields)
        tmap = {}
        refs = [(r, 'TurretId') for r in rows('TurretUnitsJson', UnitId=uid)] + [(o, f) for o in opts(uid) for f in tfields if o.get(f)]
        for tid in sorted({row[f] for row, f in refs}):
            ws = tw(tid)
            over = next((m for k, m in spec.get('turret_rename', {}).items() if k in T[tid]['Name']), {})
            if not any(w in ren or w in over for w in ws): continue
            nt = g.add('TurretsJson', T[tid], {}); tmap[tid] = nt
            for r in rows('TurretWeaponsJson', TurretId=tid):
                w = r['WeaponId']
                if w in over: nw = newid.setdefault((w, over[w]), wcopy(w, over[w]))
                elif w in ren: nw = newid[(w, ren[w][0] if isinstance(ren[w], tuple) else ren[w])]
                else: nw = w
                g.add('TurretWeaponsJson', r, {'TurretId': nt, 'WeaponId': nw})
        for r in rows('TurretUnitsJson', UnitId=uid):         # children of a copied parent turret
            p = T[r['TurretId']].get('ParentTurretId')
            if p in tmap and r['TurretId'] not in tmap: tmap[r['TurretId']] = g.add('TurretsJson', T[r['TurretId']], {})
        for c, nc in tmap.items():
            if T[c].get('ParentTurretId') in tmap:
                g.put('TurretsJson', nc, {'ParentTurretId': tmap[T[c]['ParentTurretId']]})
                for r in rows('TurretWeaponsJson', TurretId=c):
                    if not rows('TurretWeaponsJson', TurretId=nc, WeaponId=r['WeaponId']): g.add('TurretWeaponsJson', r, {'TurretId': nc})
        for row, f in refs:
            if row[f] in tmap: g.put('TurretUnitsJson' if f == 'TurretId' else 'OptionsJson', row['Id'], {f: tmap[row[f]]})
        # 3b. clone_option: a copy of one option whose turret carries a swapped weapon (JLTV AT: Javelin -> Carl Gustaf M4)
        if spec.get('clone_option'):
            co = spec['clone_option']; src_o = [o for o in opts(uid) if o['UIName'] == co['from']]
            ok(len(src_o) == 1, (card, 'clone_option source', co['from'])); src_o = src_o[0]
            fields = {}
            for f in tfields:
                tid = src_o.get(f)
                if not tid or not any(w in co['swap'] for w in tw(tid)): continue
                nt = g.add('TurretsJson', T[tid], {})
                for r in rows('TurretWeaponsJson', TurretId=tid):
                    w = r['WeaponId']
                    if w in co['swap']: nm_, sw_ = co['swap'][w]; nw = newid.setdefault((sw_, nm_), wcopy(sw_, nm_))
                    else: nw = w
                    g.add('TurretWeaponsJson', r, {'TurretId': nt, 'WeaponId': nw})
                g.add('TurretUnitsJson', rows('TurretUnitsJson', UnitId=uid, TurretId=tid)[0], {'TurretId': nt}); fields[f] = nt
            ok(fields, (card, 'clone_option swapped no turret'))
            os_ = rows('OptionsJson', ModificationId=src_o['ModificationId'])
            g.add('OptionsJson', src_o, {'UIName': co['ui'], 'Name': f"{card} {co['ui']}", 'IsDefault': False, 'Order': max(o['Order'] for o in os_) + 1, **fields})
        # 4. Wan Chien: Kh-59MK2 launcher/pylon copy (Tim 1 Dec), replacing the earlier JSOW equivalent.
        if spec.get('standoff'):
            name = spec['standoff']; nw = wcopy(J['weapon'], name)
            nt = g.add('TurretsJson', T[J['turret']], {})
            for r in rows('TurretWeaponsJson', TurretId=J['turret']): g.add('TurretWeaponsJson', r, {'TurretId': nt, 'WeaponId': nw if r['WeaponId'] == J['weapon'] else r['WeaponId']})
            g.add('TurretUnitsJson', rows('TurretUnitsJson', TurretId=J['turret'])[0], {'UnitId': uid, 'TurretId': nt})   # option turrets are linked too
            mid = next(m for m in rows('ModificationsJson', UnitId=uid) if 'Middle' in m['Name'])
            base = next(o for o in rows('OptionsJson', ModificationId=mid['Id']) if o.get('Turret3Id'))
            g.add('OptionsJson', base, {'UIName': f'2x {name}', 'Name': f'ROC 2x {name}', 'IsDefault': False, 'Turret3Id': nt, 'Turret4Id': nt,
                                         'Order': max(o['Order'] for o in rows('OptionsJson', ModificationId=mid['Id'])) + 1})
            newid[(J['weapon'], name)] = nw
        # 5. ammunition rows follow the weapons the card can now fire
        reach = {w for tid in {r['TurretId'] for r in rows('TurretUnitsJson', UnitId=uid)} | {o[f] for o in opts(uid) for f in tfields if o.get(f)} for w in tw(tid)}
        wa = rows('WeaponAmmunitionsJson', UnitId=uid)
        for (w, name), nw in newid.items():
            if nw not in reach or rows('WeaponAmmunitionsJson', UnitId=uid, WeaponId=nw): continue
            src = ren.get(w, name)
            srcw = src[1] if isinstance(src, tuple) else w
            own = [r for r in wa if r['WeaponId'] == srcw]
            amap = {**spec.get('ammo', {}), **spec.get('ammo_by_weapon', {}).get(name, {})}
            for r in (own or donor_rows(srcw)):
                hud = A[r['AmmunitionId']]['HUDName'].strip()
                aid = acopy(r['AmmunitionId'], amap[hud], spec.get('ammo_scale', {}).get(amap[hud])) if hud in amap else r['AmmunitionId']
                g.add('WeaponAmmunitionsJson', r, {'UnitId': uid, 'WeaponId': nw, 'AmmunitionId': aid,
                      'Quantity': spec.get('rounds', {}).get(name, r['Quantity'])})
        for r in rows('WeaponAmmunitionsJson', UnitId=uid):
            if r['WeaponId'] not in reach: g.remove('WeaponAmmunitionsJson', r['Id'])
        missing = sorted(reach - {r['WeaponId'] for r in rows('WeaponAmmunitionsJson', UnitId=uid)})
        ok(not missing, (card, 'weapons without ammo rows', missing))
        for hud, n in spec.get('card_rounds', {}).items():   # rounds as the card shows them: Quantity x HUDMultiplier
            hit = [r for r in rows('WeaponAmmunitionsJson', UnitId=uid) if A[r['AmmunitionId']]['HUDName'].strip() == hud]
            ok(hit, (card, 'card_rounds: no row for', hud))
            for r in hit:
                m = A[r['AmmunitionId']].get('HUDMultiplier') or 1; ok(n % m == 0, (card, 'card_rounds not a multiple of', m, hud))
                g.put('WeaponAmmunitionsJson', r['Id'], {'Quantity': n // m})
            res[card].setdefault('card_rounds', {})[hud] = n
        for name, fields in spec.get('ammo_from', {}).items():   # copy single fields from another (FA) round, e.g. the seeker
            for (src_a, nm), aid in made_a.items():
                if nm == name: g.put('AmmunitionsJson', aid, {f: A[src][f] for f, src in fields.items()})
        # 6. option names and price
        for o in opts(uid):
            ui = o.get('UIName') or ''
            for a, b in spec.get('ui', []):
                if a in ui and b not in ui: ui = ui.replace(a, b)
            if ui != (o.get('UIName') or ''): g.put('OptionsJson', o['Id'], {'UIName': ui})
        if spec.get('ui_auto'):   # name a changed option from what it loads: count x round name, new weapons only
            new = set(newid.values())
            for o in opts(uid):
                n = {}
                for f in tfields:
                    for w in (tw(o[f]) if o.get(f) else []):
                        if w not in new: continue
                        for r in rows('WeaponAmmunitionsJson', UnitId=uid, WeaponId=w):
                            h = A[r['AmmunitionId']]['HUDName'].strip(); n[h] = n.get(h, 0) + r['Quantity']
                if n: g.put('OptionsJson', o['Id'], {'UIName': ', '.join(f'{q}x {h}' for h, q in n.items())})
        for ui, fields in spec.get('option_set', {}).items():   # fields on an option, found by its final UIName
            hit = [o for o in opts(uid) if (t['OptionsJson'][o['Id']].get('UIName') or '') == ui]
            ok(len(hit) == 1, (card, 'option_set: option not found once', ui, len(hit)))
            for o in hit: g.put('OptionsJson', o['Id'], dict(fields))
        if spec.get('cost_factor'):
            c = int(round(t['Units'][uid]['Cost'] * spec['cost_factor'] / 5) * 5); g.put('Units', uid, {'Cost': c}); res[card]['cost'] = c
        # 6b. armour from another unit (CM-11 / CM-12 = M10 Booker, Shawn 27 Nov 19:0x): the card's own armour copies take the donor's values, and
        #     options that pointed at the parent's vanilla armour row point at the card's copy of it. Price change in whole points.
        if spec.get('armor_from'):
            src = t['ArmorsJson'][rows('UnitArmorsJson', UnitId=spec['armor_from'])[0]['ArmorId']]
            vals = {k: src[k] for k in src if k == 'ArmorValue' or k == 'MaxHealthPoints' or k.startswith(('HeatArmor', 'KinArmor'))}
            mine = {t['ArmorsJson'][r['ArmorId']]['Name']: r['ArmorId'] for r in rows('UnitArmorsJson', UnitId=uid)}
            for o in opts(uid):
                if o.get('ArmorId') and o['ArmorId'] not in mine.values():
                    c = mine.get(t['ArmorsJson'][o['ArmorId']]['Name'] + ' ' + card); ok(c, (card, 'armour copy for option', o['Id'])); g.put('OptionsJson', o['Id'], {'ArmorId': c})
            for a_ in mine.values(): g.put('ArmorsJson', a_, vals)
            res[card]['armor'] = f"{src['Name']}: KE {src['KinArmorFront']}/{src['KinArmorSides']}/{src['KinArmorRear']}/{src['KinArmorTop']}, HEAT {src['HeatArmorFront']}/{src['HeatArmorSides']}/{src['HeatArmorRear']}/{src['HeatArmorTop']}"
        if spec.get('armor_set'):   # Osama 29 Nov 04:0x (M60A3 TTS War Thunder armour): values on every armour row that is the card's own copy
            for r in rows('UnitArmorsJson', UnitId=uid):
                ok(t['ArmorsJson'][r['ArmorId']]['Name'].endswith(card), (card, 'armor_set on a shared armour row', r['ArmorId']))
                g.put('ArmorsJson', r['ArmorId'], dict(spec['armor_set']))
            res[card]['armor'] = 'set ' + json.dumps(spec['armor_set'])
        if spec.get('no_ecm'):   # every ECM modification goes; the default ECM ability -> the same ability at ECM x1.0 (flares, laser etc. kept)
            AB = t['AbilitiesJson']; ecm = lambda a: a and (AB[a].get('ECMAccuracyMultiplier') or 1) < 1
            for m in rows('ModificationsJson', UnitId=uid):
                os_ = rows('OptionsJson', ModificationId=m['Id'])
                if m['UIName'] == 'Custom_Slot_ECM' or any(ecm(o.get(f'Ability{i}Id')) for o in os_ for i in (1, 2, 3)):
                    ok(not any(o.get(f) and tw(o[f]) for o in os_ for f in tfields), (card, 'no_ecm: ECM slot carries a weapon', m['Id'], [(o['UIName'], {f: (o[f], T[o[f]]['Name'], tw(o[f])) for f in tfields if o.get(f)}) for o in os_]))
                    for o in os_: g.remove('OptionsJson', o['Id'])
                    g.remove('ModificationsJson', m['Id'])
            same = lambda a, b: all(a.get(k) == b.get(k) for k in a if k not in ('Id', 'Name', 'ECMAccuracyMultiplier'))
            for r in rows('UnitAbilitiesJson', UnitId=uid):
                a = AB[r['AbilityId']]
                if not ecm(r['AbilityId']): continue
                if not a['IsDefault']: g.remove('UnitAbilitiesJson', r['Id']); continue
                to = sorted(b['Id'] for b in AB.values() if b and b.get('ECMAccuracyMultiplier') == 1.0 and same(a, b))
                ok(to, (card, 'no_ecm: no x1.0 twin of', a['Name']))
                g.put('UnitAbilitiesJson', r['Id'], {'AbilityId': to[0]})
                res[card]['ecm'] = f"{a['Name']} -> {AB[to[0]]['Name']}"
        if spec.get('hp'):   # Osama 29 Nov 03:3x (M41D 10 HP): every armour row of the card is its own copy (Name ends with the card name)
            for r in rows('UnitArmorsJson', UnitId=uid):
                ok(t['ArmorsJson'][r['ArmorId']]['Name'].endswith(card), (card, 'hp on a shared armour row', r['ArmorId']))
                g.put('ArmorsJson', r['ArmorId'], {'MaxHealthPoints': spec['hp']})
            res[card]['hp'] = spec['hp']
        if spec.get('need_round'):
            ok(any(A[r['AmmunitionId']]['HUDName'].strip() == spec['need_round'] for r in rows('WeaponAmmunitionsJson', UnitId=uid)), (card, 'round missing', spec['need_round']))
        PEN = ('PenetrationAtMinRange', 'PenetrationAtGroundRange')
        for hud, src in spec.get('pen_from', {}).items():
            want = {tuple(a[k] for k in PEN) for a in A.values() if a and a['HUDName'].strip() == src}
            ok(len(want) == 1, (card, hud, 'pen_from source rows disagree or missing', src, want))
            mine = {r['AmmunitionId'] for r in rows('WeaponAmmunitionsJson', UnitId=uid) if A[r['AmmunitionId']]['HUDName'].strip() == hud}
            ok(mine and all(A[i]['Name'].startswith('ROC ') for i in mine), (card, hud, 'pen_from needs the card own round copy', mine))
            for i in mine: g.put('AmmunitionsJson', i, dict(zip(PEN, next(iter(want)))))
            spec.setdefault('need_pen', {})[hud] = next(iter(want)); res[card].setdefault('pen_from', {})[hud] = (src, next(iter(want)))
        for hud, (pmin, pgr) in spec.get('need_pen', {}).items():
            got = {(A[r['AmmunitionId']]['PenetrationAtMinRange'], A[r['AmmunitionId']]['PenetrationAtGroundRange'])
                   for r in rows('WeaponAmmunitionsJson', UnitId=uid) if A[r['AmmunitionId']]['HUDName'].strip() == hud}
            ok(got == {(pmin, pgr)}, (card, hud, 'penetration', got))
            res[card].setdefault('pen', {})[hud] = sorted(got)
        if spec.get('cost_delta'):
            c = t['Units'][uid]['Cost'] + spec['cost_delta']; g.put('Units', uid, {'Cost': c}); res[card]['cost'] = c
        # 7. flatten (Shawn 27 Nov 14:4x, CM-34: "Remove both of them"): no custom-option rows at all. Each modification's default option
        #    becomes the unit itself, like vanilla units without modifications (M1A2 SEP v2 TUA): its price joins the card cost, its abilities
        #    stay, its armour and mobility are the unit's only armour/mobility rows, and the renaming option text (M1296 Dragoon) goes.
        if spec.get('flatten'):
            extra, keep, base, guns = 0, set(), {}, set()
            for m in rows('ModificationsJson', UnitId=uid):
                os_ = rows('OptionsJson', ModificationId=m['Id']); d = next((o for o in os_ if o['IsDefault']), os_[0])
                extra += d.get('Cost') or 0; keep |= {d.get(f'Ability{i}Id') for i in (1, 2, 3)} - {None, 0}
                guns |= {d[f] for f in tfields if d.get(f) and tw(d[f])}   # an empty slot turret (TK-III 'no MG') is not mounted
                for f, tab in (('ArmorId', 'ArmorsJson'), ('MobilityId', 'MobilityJson')):
                    if d.get(f): base[f] = t[tab][d[f]]['Name'] + ' ' + card
                for o in os_: g.remove('OptionsJson', o['Id'])
                g.remove('ModificationsJson', m['Id'])
            for tab, f, target in (('UnitArmorsJson', 'ArmorId', 'ArmorsJson'), ('UnitPropulsionsJson', 'MobilityId', 'MobilityJson')):
                rs = rows(tab, UnitId=uid)
                if base.get(f) is None:   # no option picks this row (TK-III mobility): the unit keeps its own single row
                    ok(len(rs) == 1, (card, 'flatten', tab, 'rows without an option choice', len(rs))); continue
                hit = [r for r in rs if t[target][r[f]]['Name'] == base.get(f)]
                ok(len(hit) == 1, (card, 'flatten base', tab, base.get(f)))
                for r in rs:
                    if r not in hit: g.remove(tab, r['Id'])
            for r in rows('UnitAbilitiesJson', UnitId=uid):
                if r['AbilityId'] not in keep: g.remove('UnitAbilitiesJson', r['Id'])
            # Shawn 27 Nov 18:3x (roc7: "Bring back the previous weapon back to CM-34"): with no options, the unit mounts its default
            # top-level turrets (IsDefault, like the M1A2 SEP v2 TUA). The default option's turret (the copied 30 mm Dragoon turret) becomes
            # the default turret; the other top-level turrets and their children go.
            if guns:
                for tid in guns:
                    if not T[tid]['IsDefault']: ok(tid >= 2900000, (card, 'flatten turret is a vanilla row', tid)); g.put('TurretsJson', tid, {'IsDefault': True})
                    if not rows('TurretUnitsJson', UnitId=uid, TurretId=tid): g.add('TurretUnitsJson', {'UnitId': uid, 'TurretId': tid, 'Order': 0})
                top = lambda tid: tid if T[tid].get('ParentTurretId') is None else top(T[tid]['ParentTurretId'])
                for r in rows('TurretUnitsJson', UnitId=uid):
                    if top(r['TurretId']) not in guns: g.remove('TurretUnitsJson', r['Id'])
                ok(all(T[r['TurretId']]['IsDefault'] or T[r['TurretId']].get('ParentTurretId') for r in rows('TurretUnitsJson', UnitId=uid)), (card, 'flatten turrets'))
                res[card]['turrets'] = sorted(W[w]['HUDName'] for r in rows('TurretUnitsJson', UnitId=uid) for w in tw(r['TurretId']))
            c = t['Units'][uid]['Cost'] + extra; g.put('Units', uid, {'Cost': c}); res[card]['cost'] = c
        if spec.get('set_cost'): g.put('Units', uid, {'Cost': spec['set_cost']}); res[card]['cost'] = spec['set_cost']
        after = sorted({W[r['WeaponId']]['HUDName'] for r in rows('WeaponAmmunitionsJson', UnitId=uid)})
        out[card] = {'before': before, 'after': after, 'options': [o.get('UIName') for o in opts(uid)], 'cost': t['Units'][uid]['Cost'],
                     'turrets_copied': len(tmap)}
    return {'cards': out, 'new_weapons': {f'{n} (copy of {s})': i for (s, n), i in made_w.items()},
            'new_ammo': {f'{n} (copy of {s})': i for (s, n), i in made_a.items()}}
