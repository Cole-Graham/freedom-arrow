"""Pacific Union: the 32 Korean and Japanese squads (Osama 30 Dec 2026 01:37, Virgil V423 and V430: "weapons as copies of base-game rows under their real names, nothing made up; stealth 3 at most"). Dev builds only.
Weapons (WEAPONS): each is one row of the base game with its rounds, number for number; only name and picture are new. The parent is the American weapon of the same kind; the stat tier follows the squad, as in Europe
(eurocorp_infantry_1224.py): line squads fire the T1 round, shock squads T2, elite T3, and one name has one set of numbers. So the Korean line carries the K2 and K3, its shock squads and marines the newer
K2C1 and K15; the Japanese line the Type 89, its shock squads the Type 20. REUSE: weapons the country really has that stand in the data already.
- Korea: K2 / K2C1 rifles, K201 grenade launcher, K3 and K15 light machine guns, K14 sniper rifle, K4 automatic grenade launcher, K6 heavy machine gun, AT-1K Raybolt (their fire-and-forget missile: the Javelin),
  KP-SAM Shingung (the Stinger), Panzerfaust 3, M72 LAW, and the Metis-M that came from Russia with the T-80U and BMP-3. Since 31 Dec also the K11 (our QTS-11: a rifle with a 20 mm airburst launcher, special forces only), USAS-12 shotgun,
  silenced K7, K13 carbine and K16 machine gun.
- Japan: Type 89 and Type 20 rifles, GLX160 (the launcher that was bought with the Type 20), Minimi and its Mk3, M24, Type 01 LMAT (the Javelin), Type 91 (the Stinger), Panzerfaust 3, Carl Gustaf M3 and M4, M2;
  the Special Operations Group the HK416 family and Minimi Para (what it really carries is not published: an assumption).
Tier, armour, optics, stealth and abilities as the base game's squads of the same kind; prices as the squad named in LIKE. Bodies: American soldiers, no Korean or Japanese ones exist.
Pictures: the unit card is a plain placeholder (V430, 4), the icon that of the squad named in LIKE; a weapon shows its parent's picture until its own four files stand in runtime-qa/icons (V467, 6b). Rides: the vehicles of the spec that seat the squad; they are made later (rides())."""
import collections
from pathlib import Path
from pacific_union_1230 import ARMORED, COUNTRY, MARINES, MECH, PUBLIC, SOG
ICONS = Path(__file__).resolve().parents[2] / 'mod/source/runtime-qa/icons'
# key: (parent weapon, its HUDName, new HUDName, fields, [(parent round, its new HUDName or None = the row itself)], quantity)
WEAPONS = {
    'K2': (50, 'M4A1', 'K2', {}, [(16, None)], 160), 'K2C1': (50, 'M4A1', 'K2C1', {}, [(357, None)], 160), 'K201': (58, 'M203', 'K201', {}, [(29, None)], 48),
    'K3': (60, 'M249E3', 'K3', {}, [(51, None)], 400), 'K15': (739, 'Minimi', 'K15', {}, [(360, None)], 400), 'K14': (64, 'M40A5', 'K14', {}, [(369, None)], 60),
    'K4': (75, 'Mk19 AGL', 'K4', {}, [(50, None)], 192), 'K6': (206, 'M2 Browning', 'K6', {}, [(19, None)], 400),
    'RAYBOLT': (62, 'Javelin', 'AT-1K Raybolt', {}, [(2000149, 'AT-1K Raybolt')], 4), 'SHINGUNG': (65, 'FIM-92F Stinger', 'KP-SAM Shingung', {}, [(462, 'KP-SAM Shingung')], 4),
    'T89': (50, 'M4A1', 'Type 89', {}, [(16, None)], 160), 'T20': (50, 'M4A1', 'Type 20', {}, [(357, None)], 160), 'MK3': (739, 'Minimi', 'Minimi Mk3 5.56', {}, [(360, None)], 400), 'M24': (64, 'M40A5', 'M24', {}, [(369, None)], 60),
    'LMAT': (62, 'Javelin', 'Type 01 LMAT', {}, [(2000149, 'Type 01 LMAT')], 4), 'T91': (65, 'FIM-92F Stinger', 'Type 91', {}, [(462, 'Type 91')], 4),
    # Osama 30 Dec 2026, 20:53: "Yeah all of these weapons should be added in. Except loitering munition"; 31 Dec, 22:05: "Korea needs some interesting weapons" (Virgil V565, V806). At the end, so that no row above gets another number. A parent or a round by its name = one of our European rows
    'K11': (2004004, 'QTS-11', 'K11', {}, [(2004005, '5.56x45mm')], 160), 'USAS': (161, 'KS-K', 'USAS-12', {}, [(363, None)], 100), 'K7': (508, 'MP5SD6', 'K7', {}, [(341, None)], 160), 'K13': (50, 'M4A1', 'K13', {}, [(357, None)], 160), 'K16': (63, 'M240L', 'K16', {}, [(390, None)], 400),
    'T06': ('APAV40', 'APAV40', 'Type 06', {}, [('APAV40 rifle grenade', 'Type 06 rifle grenade')], 6), 'G28E2': ('G28', 'G28', 'G28 E2', {}, [(40, None)], 100), 'T96': (75, 'Mk19 AGL', 'Type 96', {}, [(50, None)], 192),
    # Virgil V814: the base game's SMGs all have a silencer, so the PM-9 is our QCQ-05 (the MP5SD6's numbers, silencer flag off) with the 9 mm round; the Chu-MAT is the M47 Dragon III
    'PM9': ('QCQ-05', 'QCQ-05', 'PM-9', {}, [(341, None)], 160), 'CHUMAT': (506, 'M47 Dragon III', 'Type 87 Chu-MAT', {}, [(345, 'Type 87 Chu-MAT')], 4),
    # Osama 1 Jan 2027, 02:06: "K-11 is a QTS-11 clone, you forgot the rifle component, it should be an sf weapon" (Virgil V859): two rows as the QTS-11, the rifle (K11, above, in the place of the first K11, a copy of the MTL-30) and its 20 mm launcher; one picture for both
    'K11GL': (2019270, 'QTS-11 grenade launcher', 'K11 20 mm airburst', {'HUDIcon': 'FA_PLA_WP_PU_K11'}, [(2019271, '20x30 mm airburst')], 48),
    # Osama 1 Jan 2027, 02:06: "I felt like the weapons you gave to the singaporians and korean marines aren't interesting enoguh, really nothing unique for small arms? hypo and even near-fantasy is fine"; 02:2x: "YES SNT MOTIV 6.8 STUFF LIKE THAT, PIKE, K4 THIS IS INTERESTING", "ADD ALL THAT WHACKY SHIT"
    # (Virgil V860 B, V861 C, V864): parents that play unlike an M4A1, an M249 or an M240. SNT68 and PIKE get the Navy SEALs' rows at the end (seals()), which are made after this block
    'SNT68': (2021560, 'Sig Spear Shorty', 'SNT 6.8 mm', {}, [(129, None)], 160), 'K17': (67, 'Mk18 CQBR', 'K17', {}, [(143, None)], 160), 'STSM21': (522, 'Kord 6P68', 'STSM21', {}, [(620, '9x19mm')], 160), 'STSR23': (54, 'M110', 'STSR23', {}, [(40, None)], 100), 'DAR21': (527, 'AN-94', 'DAR-21', {}, [(568, '5.56x45mm NATO')], 180),
    'K4AB': (203, 'Mk 47 ALGL', 'K4 air-burst', {}, [(279, None)], 192), 'BIGUNG': (536, 'Fletcher', 'Bigung 70 mm', {}, [(327, 'Bigung')], 8), 'BUNKER': (539, 'RPO-M', 'Bunkerfaust', {}, [(396, 'Bunkerfaust')], 4), 'K16S': (629, 'MG 338', 'K16 .338', {}, [(473, None)], 300), 'AW50': (56, 'M107', 'AW50', {}, [(275, None)], 40),
    # Virgil V893 (C808 B, C, D), by the same words: a man with our 51 mm LGI (fire mission, direct fire from the same pool, smoke), the base game's SPG-9M as the Marines' 106 mm recoilless gun, our T-148/B as their flamethrower
    'KM181': ('LGI Mle F1', 'LGI Mle F1', 'KM181', {}, [('51mm HE', '60mm HE'), ('51mm HE direct', '60mm HE direct'), ('51mm smoke', '60mm smoke')], (20, 20, 6)), 'M6C': ('LGI Mle F1', 'LGI Mle F1', 'M6C-210', {}, [('51mm HE', '60mm HE'), ('51mm HE direct', '60mm HE direct'), ('51mm smoke', '60mm smoke')], (20, 20, 6)),
    'M40A1': (159, 'SPG-9M', 'M40A1', {}, [(105, '106mm HEAT'), (525, '106mm HE')], (6, 12)), 'M2A17': ('T-148/B', 'T-148/B', 'M2A1-7', {}, [('Flame', None)], 16),
}
# weapons that are there already: key: (HUDName, [rounds by HUDName or None = the ones it is carried with], quantity). By name, because the European rows have no fixed number
REUSE = {'PZF3': ('Panzerfaust 3-IT', 6), 'LAW': ('M72A10 LAW', 1), 'METISM': ('Metis-M', 6), 'MINIMI': (739, 51, 400), 'GLX': ('GLX160', 48), 'CG3': (36, 2000129, 6), 'CG4': ('Carl Gustaf M4', 6), 'M2': ('M2 Browning', 400),
         'HK': ('HK 416A5', 240), 'PARA': ('Minimi Para', 400), 'FLASH': ('Flashbang', 1), 'SCARH': (71, 376, 160), 'MK13': (116, 529, 48), 'MK20': (532, 391, 100), 'PIKE': (2014236, 2014237, 8), 'M202': (698, 550, 12), 'TOW2A': (205, 5, 6)}
LINE, SHOCK, ELITE = 6, 8, 10
WALK, DROP, SWIM, RUN = 11, 190, 191, 'Infantry 24kmh Bersaglieri'   # movement rows: on foot, + airdrop, + amphibious; the Bersaglieri's by its name
GRENADE, SMOKE4, HEAVY, AIRDEF, SCOUT = 11, 81, 2000208, 90, 28   # abilities of the base game's squads of the same kind
ARMY, WEAPONTEAM, CREW, RECON, SNIPER, DELTA, AIRBORNE = 'US_Army_rifle', 'US_Army_Weapon', 'US_Army_M2', 'US_ForceRecon_rifle', 'US_ArmySniper_Rifle1', 'Delta_Rifle1', 'US_Airborne_rifle1'
# name: (card name, spec, LIKE = unit whose row, icon and optics it takes, price, cards, armour, stealth on the card, ability, movement, body, [(men, main weapon, second weapon)], {weapon: another quantity})
S = {
    'KR Marine Riflemen': ('ROKMC Riflemen', MARINES, 59, 80, 8, SHOCK, 2, GRENADE, SWIM, ARMY, [(2, 'K2C1', 'K201'), (1, 'K2C1', 'PZF3'), (1, 'K2C1', 'KM181'), (3, 'K2C1', None), (1, 'K15', None), (1, 'K16', None)], {}),
    'KR Marine Assault': ('ROKMC Assault', MARINES, 63, 65, 4, SHOCK, 2, SMOKE4, SWIM, ARMY, [(2, 'USAS', 'LAW'), (2, 'DAR21', 'LAW'), (2, 'K2C1', 'K201'), (1, 'K15', None)], {}),   # the K11 is a special forces weapon; 70 with it, 60 before (V859)
    'KR Marine Recon': ('ROKMC Recon', MARINES, 61, 60, 4, SHOCK, 2.5, SCOUT, SWIM, RECON, [(2, 'K13', 'K201'), (1, 'K13', 'PZF3'), (1, 'K7', None), (1, 'STSM21', None), (1, 'K15', None)], {'PZF3': 3}),
    'KR Marine Snipers': ('ROKMC Snipers (K14)', MARINES, 68, 60, 4, SHOCK, 3, SCOUT, SWIM, SNIPER, [(1, 'STSR23', None), (1, 'K14', None)], {}),
    'KR Marine Raybolt': ('ROKMC Raybolt Team', MARINES, 408, 90, 4, SHOCK, 2, HEAVY, SWIM, ARMY, [(3, 'K2C1', None), (1, 'K2C1', 'RAYBOLT')], {}),
    'KR Marine Metis-M': ('ROKMC Metis-M Squad', MARINES, 59, 85, 4, SHOCK, 2, GRENADE, SWIM, ARMY, [(2, 'K2C1', 'K201'), (1, 'K2C1', 'METISM'), (4, 'K2C1', None), (2, 'K15', None)], {}),   # the Riflemen with a Metis-M for their Panzerfaust (Osama 30 Dec 2026 20:19 "it should be a full rifle squad with the metis", Virgil V561); 85 = our Riflemen 70 + the 15 the base game asks for an ATGM in the same squad (Virgil V570)
    'KR Marine Shingung': ('ROKMC Shingung Team', MARINES, 69, 50, 6, SHOCK, 2, AIRDEF, SWIM, ARMY, [(2, 'K2C1', None), (2, 'K2C1', 'SHINGUNG')], {}),
    'KR Marine K6': ('ROKMC K6 HMG Team', MARINES, 148, 35, 4, SHOCK, 2, HEAVY, SWIM, ARMY, [(2, 'K2C1', None), (2, 'K6', None)], {}),
    'KR Marine K4': ('ROKMC K4 AGL Team', MARINES, 149, 45, 4, SHOCK, 2, HEAVY, SWIM, ARMY, [(2, 'K2C1', None), (2, 'K4AB', None)], {}),
    'KR Mech Riflemen': ('Mech. Riflemen (ROK)', ARMORED, 57, 45, 8, LINE, 2, GRENADE, WALK, ARMY, [(1, 'K2', 'K201'), (1, 'K2', 'PZF3'), (3, 'K2', None), (2, 'K3', None)], {'PZF3': 4}),
    'KR Shock Infantry': ('Assault Infantry (ROK)', ARMORED, 64, 70, 4, SHOCK, 2, GRENADE, WALK, ARMY, [(2, 'K2C1', 'K201'), (1, 'K2C1', 'PZF3'), (2, 'K2C1', None), (1, 'K15', None), (1, 'K16', None)], {'K16': 300}),
    'KR Reservists': ('Reservists (ROK)', ARMORED, 407, 35, 8, LINE, 2, GRENADE, WALK, ARMY, [(2, 'K2', 'LAW'), (4, 'K2', None), (1, 'K3', None)], {}),
    'KR Recon': ('Recon Patrol (ROK)', ARMORED, 726, 35, 8, LINE, 2.5, GRENADE, WALK, ARMY, [(1, 'K2', 'PZF3'), (1, 'K2', 'K201'), (1, 'K3', None)], {'PZF3': 3}),
    'KR Raybolt': ('Raybolt Team (ROK)', ARMORED, 66, 90, 4, LINE, 2, HEAVY, WALK, ARMY, [(3, 'K2', None), (1, 'K2', 'RAYBOLT')], {}),
    'KR Shingung': ('Shingung Team (ROK)', ARMORED, 371, 50, 6, LINE, 2, AIRDEF, WALK, ARMY, [(2, 'K2', None), (2, 'K2', 'SHINGUNG')], {}),
    'KR K6': ('K6 HMG Team (ROK)', ARMORED, 148, 35, 4, LINE, 2, HEAVY, WALK, ARMY, [(2, 'K2', None), (2, 'K6', None)], {}),
    'JP Riflemen': ('Riflemen (JGSDF)', MECH, 57, 50, 8, LINE, 2, GRENADE, WALK, ARMY, [(1, 'T89', 'PZF3'), (2, 'T89', 'T06'), (2, 'T89', None), (2, 'MINIMI', None)], {'PZF3': 4}),
    'JP Rapid Deployment': ('Rapid Deployment Infantry', MECH, 64, 65, 6, SHOCK, 2, GRENADE, WALK, ARMY, [(2, 'T20', 'GLX'), (1, 'T20', 'PZF3'), (2, 'T20', None), (2, 'MK3', None)], {}),
    'JP Recon': ('Recon Patrol (JGSDF)', MECH, 726, 35, 8, LINE, 2.5, GRENADE, WALK, ARMY, [(1, 'T89', 'PZF3'), (1, 'T89', None), (1, 'MINIMI', None)], {'PZF3': 3}),
    'JP Carl Gustaf M3': ('84 mm Carl Gustaf Team', MECH, 707, 45, 4, LINE, 2, GRENADE, WALK, ARMY, [(2, 'T89', None), (2, 'T89', 'CG3')], {}),
    'JP Type 01': ('Type 87 Chu-MAT Team', MECH, 66, 70, 4, LINE, 2, HEAVY, WALK, ARMY, [(6, 'T89', None), (1, 'T89', 'CHUMAT'), (1, 'M2', None)], {}),   # Osama 1 Jan 2027 02:18: "chumat team should get 8 man and get a browning, remove the japanese browning team" (Virgil V862); the base game's CAAT Dragon is this squad, eight men, M2 and Dragon III, with an M240L more: 75. Before: Osama 31 Dec 2026 22:38: "chumat replaces Lmat on Japan 2nd division" (Virgil V817): same unit number; 45 as the base game's four-man Milan team
    'JP Type 91': ('Type 91 Team', MECH, 371, 50, 6, LINE, 2, AIRDEF, WALK, ARMY, [(2, 'T89', None), (2, 'T89', 'T91')], {}),
    'JP M2': ('M2 HMG Team (JGSDF)', MECH, 148, 35, 4, LINE, 2, HEAVY, WALK, ARMY, [(2, 'T89', None), (2, 'M2', None)], {}),
    'JP SOG Assault': ('SOG Assault', SOG, 150, 90, 2, ELITE, 2, SMOKE4, DROP, DELTA, [(1, 'HK', 'CG4'), (4, 'HK', None), (1, 'HK', 'FLASH'), (2, 'PARA', None)], {}),
    'JP SOG Recon': ('SOG Recon', SOG, 177, 60, 3, ELITE, 3, SCOUT, DROP, DELTA, [(3, 'HK', None), (1, 'PARA', None)], {}),
    'JP Rangers': ('Rangers (JGSDF)', SOG, 74, 70, 4, SHOCK, 2, GRENADE, DROP, AIRBORNE, [(2, 'T20', 'GLX'), (1, 'T20', 'CG4'), (2, 'T20', None), (2, 'MK3', None)], {}),
    'JP ARDB': ('Amphibious Brigade', SOG, 59, 70, 8, SHOCK, 2, GRENADE, SWIM, ARMY, [(2, 'T20', 'GLX'), (1, 'T20', 'PZF3'), (1, 'T20', 'M6C'), (2, 'T20', None), (2, 'MK3', None)], {}),
    'JP Paratroopers': ('1st Airborne Brigade', SOG, 64, 60, 6, SHOCK, 2, GRENADE, DROP, AIRBORNE, [(1, 'T20', 'GLX'), (1, 'T20', 'PZF3'), (1, 'T20', None), (2, 'PM9', None), (2, 'MK3', None)], {'PZF3': 4}),
    'JP Snipers': ('Snipers (JGSDF)', SOG, 278, 60, 4, SHOCK, 3, SCOUT, DROP, SNIPER, [(1, 'G28E2', None), (1, 'M24', None)], {}),
    'JP Carl Gustaf M4': ('Carl Gustaf M4 Team', SOG, 74, 55, 4, SHOCK, 2, GRENADE, SWIM, ARMY, [(2, 'T20', None), (2, 'T20', 'CG4')], {}),
    'JP ARDB Type 01': ('Amphibious LMAT Team', SOG, 408, 90, 3, SHOCK, 2, HEAVY, SWIM, ARMY, [(3, 'T20', None), (1, 'T20', 'LMAT')], {}),
    'JP ARDB Type 91': ('Amphibious Type 91 Team', SOG, 69, 50, 4, SHOCK, 2, AIRDEF, SWIM, ARMY, [(2, 'T20', None), (2, 'T20', 'T91')], {}),
}
# teams added after dev builds had the squads above: a call of its own, after pacific_union_1230.LATER, so that no unit gets another number (saved decks)
LATER = {
    # The 707th Special Mission Group, a placeholder: "a placeholder sf unit in the korean marines thats the 707th Group that uses all SCARS" (Osama 31 Dec 2026 22:09), "they all have SCAR-H not L" (22:25): the base game's SCAR-H, its Mk13 launcher and its marksman version Mk.20. Since 1 Jan 2027 no flashbang, a Raybolt that flies straight and SCAR-H rounds of their own: pacific_toys_1231.special_707.
    'KR 707th SMG': ('707th Special Mission Group', MARINES, 150, 80, 2, ELITE, 2, SMOKE4, DROP, DELTA, [(3, 'SCARH', None), (1, 'SCARH', 'RAYBOLT'), (2, 'SCARH', 'MK13'), (2, 'MK20', None)], {}),
    'JP Type 96': ('Amphibious Type 96 Team', SOG, 149, 40, 4, SHOCK, 2, HEAVY, SWIM, ARMY, [(2, 'T20', None), (2, 'T96', None)], {}),   # special forces spec, not Mechanized (Osama 31 Dec 2026 22:27: "marines and Japan SF they need all the hypotheical shit and cool toys"; Virgil V813)
    # Cards of their own for the Korean weapons (Osama 31 Dec 2026 22:17: "I told you to build them into units, do it"; Virgil V810). Names and sizes are Virgil's; prices 75, 60 and 65: V814.
    'KR Marine K11': ('ROKMC Special Search Team', MARINES, 177, 45, 2, ELITE, 2.5, GRENADE, SWIM, DELTA, [(1, 'K11', 'K11GL'), (2, 'K11', None)], {}),   # V859: the Marines' special reconnaissance, built as our QTS-11 Digital Scouts (1014): three men, each with the rifle, one with the launcher. 45: the Green Berets with one MTL-30 cost 55 for four men of the same armour; cards as the other special forces of this spec
    'KR Marine Breachers': ('ROKMC Breachers', MARINES, 63, 75, 4, SHOCK, 2, SMOKE4, SWIM, ARMY, [(3, 'USAS', 'LAW'), (1, 'USAS', 'BUNKER'), (1, 'K17', 'K201'), (1, 'K15', None)], {}),
    'KR Special Warfare': ('ROK Special Warfare Team', MARINES, 150, 95, 2, ELITE, 2, SMOKE4, DROP, DELTA, [(2, 'SNT68', None), (1, 'K11', 'K11GL'), (1, 'K7', 'PIKE'), (1, 'K16S', None), (1, 'AW50', None)], {}),
}
# teams of Osama's yes of 1 Jan 2027 02:2x. The exoskeletons (LIG Nex1 LEXO) let two crews with their heavy weapons run with 24 km/h, the Bersaglieri's row: every other squad walks 18 In a number block of their own (pacific2): the 'pacific' block ends with cards that still wait for a model.
LATEST = {
    'KR Marine Bigung': ('ROKMC Bigung Team', MARINES, 408, 60, 4, SHOCK, 2, SCOUT, SWIM, ARMY, [(3, 'K2C1', None), (1, 'BIGUNG', None)], {}),
    'KR Marine Flame': ('ROKMC Flame Team', MARINES, 63, 55, 3, SHOCK, 2, SMOKE4, SWIM, ARMY, [(2, 'K2C1', None), (1, 'K2C1', 'M202'), (1, 'K2C1', 'M2A17')], {}),
    'KR TOW-2A': ('TOW-2A Team (ROK)', ARMORED, 414, 55, 4, LINE, 2, HEAVY, WALK, ARMY, [(3, 'K2', None), (1, 'TOW2A', None)], {}),   # Virgil V869: the spec had no guided missile on foot left
    'KR Marine Exo': ('ROKMC Exoskeleton Team', MARINES, 148, 60, 3, SHOCK, 2, HEAVY, RUN, ARMY, [(2, 'K2C1', None), (1, 'K6', None), (1, 'K4AB', None)], {}),
    'KR Marine Recoilless': ('ROKMC Recoilless Team', MARINES, 707, 40, 4, SHOCK, 2, HEAVY, SWIM, ARMY, [(3, 'K2C1', None), (1, 'M40A1', None)], {}),   # the SPG-9 team of the base game (119) costs 35
}
CARD = {MARINES: 'MARINES', ARMORED: 'ARMORED', MECH: 'MECH', SOG: 'SOG'}   # placeholder picture: the prefix FA_EU_INF_ is the one CardIcons.cs loads by itself
KEY = {'KM181': 1, 'M6C': 1, 'M40A1': 1, 'M2A17': 2, 'AW50': 1, 'TOW2A': 1, 'BIGUNG': 1, 'PIKE': 1, 'M202': 1, 'K4AB': 1, 'STK40B': 1, 'SLAP': 1, 'GM94': 2, 'DP64': 2, 'MGL': 2, 'ABMS': 2, 'BUNKER': 2, 'SNT68': 3, 'K16S': 2, 'STSR23': 2, 'A516L': 3, 'A520SS': 2, 'SHARP': 2, 'HECATE': 1, 'HK417': 2, 'MATADORAS': 3, 'SPIKELR': 1, 'IGLA': 1, 'STK40': 1, 'CIS50': 1, 'M107': 1, 'SPIKESR': 2, 'MATADOR': 3, 'ULTIMAX': 2, 'IAR6940': 3, 'FNMAG': 2, 'M110': 2, 'PZF3': 1, 'CG3': 1, 'CG4': 1, 'RAYBOLT': 1, 'LMAT': 1, 'METISM': 1, 'SHINGUNG': 1, 'T91': 1, 'LAW': 2, 'K15': 2, 'K3': 2, 'MK3': 2, 'MINIMI': 2, 'PARA': 2, 'K6': 1, 'K4': 1, 'M2': 1, 'K14': 1, 'M24': 1, 'MK20': 2, 'K16': 2, 'CHUMAT': 1, 'PM9': 3, 'K11': 2, 'K11GL': 1, 'T96': 1, 'G28E2': 2, 'T06': 3}   # who falls late, as in eurocorp_infantry_1224.KEY
CREWED = ('K4', 'K6', 'M2', 'T96', 'STK40', 'CIS50', 'K4AB', 'STK40B', 'SLAP'); CREWS = {'BIGUNG': 'US_Delta_Heavy', 'TOW2A': 'US_Army_TOW', 'M40A1': 'US_Army_TOW'}; CARRIER = ('RAYBOLT', 'LMAT', 'METISM', 'CHUMAT', 'SPIKELR', 'M202', 'M2A17')   # bodies
OPTICS = {AIRDEF: 41, SCOUT: 3}
RIDES = {MARINES: ('KR KAAV7A1', 'KR UH-60P', 'KR CH-47D', 'TEST KR AS21 Redback'), ARMORED: ('K200 KIFV', 'K21 KNIFV', 'KR BMP-3'), MECH: ('Type 89 FV', 'JP HMV', 'JP Type 73'), SOG: ('JP AAV7A1', 'JP V-22B', 'JP UH-60J', 'JP CH-47JA', 'JP UH-2')}


RIDES_OF = {}   # a squad with rides of its own
MADE = {}   # the weapons of the first call


def squads(t, g, ok, rec, dev, which=None, WEAPONS=WEAPONS, REUSE=REUSE):
    from unit_status import DEV_ONLY
    if not (dev or PUBLIC): return 'not in this build'
    U, W, A, AR = (t[k] for k in ('Units', 'WeaponsJson', 'AmmunitionsJson', 'ArmorsJson')); rows = lambda tab, **kw: sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])
    names, huds = {u.get('Name') for u in U.values() if u}, {(u.get('HUDName') or '').strip() for u in U.values() if u}; guns = {(w.get('HUDName') or '').strip() for w in W.values() if w}
    carried_by = {r[k] for r in t['SquadMembersJson'].values() if r for k in ('PrimaryWeaponId', 'SpecialWeaponId') if r.get(k) and U.get(r['UnitId'], {}).get('CountryId') in (1, 2, 5)}
    key_ = tuple(WEAPONS); wid, rnd, qty, own = MADE.get(key_) or ({}, {}, {}, 0); which = which or S; parent = {}
    def ours(name, tab, col):      # a row of ours, by the name on the card, as a European squad carries it
        have = {r[k] for r in t['SquadMembersJson'].values() if r for k in ('PrimaryWeaponId', 'SpecialWeaponId') if r.get(k)} if tab is W else {r['AmmunitionId'] for r in t['WeaponAmmunitionsJson'].values() if r}
        ids = [i for i, x in tab.items() if x and (x.get(col) or '').strip() == name and i in have]; ok(len(ids) == 1, (name, 'one row of ours', ids)); return ids[0]
    for key, (p, was, hud, fields, ammo, q) in WEAPONS.items() if not wid else ():
        p = parent[key] = p if isinstance(p, int) else ours(p, W, 'HUDName'); ammo = [(a if isinstance(a, int) else ours(a, A, 'HUDName'), n) for a, n in ammo]
        pic = f'FA_PLA_WP_PU_{key}'
        ok(W[p]['HUDName'].strip() == was and hud not in guns, (key, hud, 'parent, new name')); have = [(ICONS / f'{pic}{x}.png').is_file() for x in ('', '_OUTLINE', '_SMALL', '_OUTLINE_SMALL')]; ok(all(have) or not any(have), (key, 'all four files of the weapon picture', pic)); own += all(have)
        wid[key] = g.add('WeaponsJson', W[p], {'Name': f'PU {hud}', 'HUDName': hud, 'HUDIcon': pic if all(have) else W[p]['HUDIcon'], **fields}); qty[key] = q
        rnd[key] = [a if n is None else g.add('AmmunitionsJson', A[a], {'Name': f'PU {n}', 'HUDName': n}) for a, n in ammo]
        for x in rnd[key]:             # a direct round of a mortar names the round whose pool it shares (SharedAmmo.cs)
            if '[shares' in A[dict(zip(rnd[key], (a for a, _ in ammo)))[x]]['Name'] and x not in {a for a, _ in ammo}: g.put('AmmunitionsJson', x, {'Name': f"{A[x]['Name']} [shares {rnd[key][0]}]"})
    for key, v in REUSE.items() if key_ not in MADE else ():
        if isinstance(v[0], int): wid[key], rnd[key], qty[key] = v[0], [v[1]], v[2]; continue
        ids = sorted(i for i, w in W.items() if w and (w.get('HUDName') or '').strip() == v[0] and i in carried_by); ok(ids, (key, v[0], 'carried by a squad')); wid[key] = ids[0]; qty[key] = v[1]
        a = collections.Counter(r['AmmunitionId'] for r in rows('WeaponAmmunitionsJson', WeaponId=ids[0])); rnd[key] = [a.most_common(1)[0][0]]
    MADE[key_] = wid, rnd, qty, own; ok(set(which) <= DEV_ONLY, ('on dev-only-units.json', sorted(set(which) - DEV_ONLY)))
    member, sw, wa, card0 = (rows(tab, UnitId=57)[0] for tab in ('SquadMembersJson', 'SquadWeaponsJson', 'WeaponAmmunitionsJson', 'SpecializationAvailabilitiesJson')); out = {}
    for name, (hud, spec, like, cost, cards, armour, stealth, ability, move, body, men, other) in which.items():
        ok(name not in names and hud not in huds and U[like]['Type'] == 2, (name, hud, 'new names')); huds.add(hud); n = sum(x[0] for x in men); st = {2: .5, 2.5: .4, 3: .333}[stealth]
        ok(stealth == 2 or U[like]['CategoryType'] == 0, (name, 'a recon squad'))
        u = g.add('Units', {**U[like], 'Name': name, 'HUDName': hud, 'Cost': cost, 'OriginalCost': 0, 'Description': None, 'OriginalName': None, 'DisplayInArmory': True, 'CountryId': COUNTRY, 'ContentMembership': -1, 'Stealth': st, 'CurrentStealth': st, 'PortraitFileName': f'FA_EU_INF_PU_{CARD[spec]}-Portrait'})
        a = [i for i, r in sorted(AR.items()) if r and str(r.get('Name')).startswith('Armor Infantry') and r['ArmorValue'] == armour and r['MaxHealthPoints'] == 5 * n]; ok(a, (name, 'armour row', armour, n))
        g.add('UnitArmorsJson', rows('UnitArmorsJson', UnitId=like)[0], {'UnitId': u, 'ArmorId': a[0]}); g.add('UnitPropulsionsJson', rows('UnitPropulsionsJson', UnitId=like)[0], {'UnitId': u, 'MobilityId': move if isinstance(move, int) else next(i for i, r in t['MobilityJson'].items() if r and r['Name'] == move)})
        g.add('SensorUnitsJson', rows('SensorUnitsJson', UnitId=like)[0], {'UnitId': u, 'SensorId': 3 if stealth > 2 else OPTICS.get(ability, 23)}); g.add('UnitAbilitiesJson', rows('UnitAbilitiesJson', UnitId=like)[0], {'UnitId': u, 'AbilityId': ability})
        carry = collections.Counter()
        for k, main, second in men:
            for _ in range(k):
                for w in (main, second):
                    if w: carry[w] += 1
                g.add('SquadMembersJson', member, {'UnitId': u, 'ModelFileName': CREW if main in CREWED else CREWS[main] if main in CREWS else WEAPONTEAM if second in CARRIER else body, 'PrimaryWeaponId': wid[main], 'SpecialWeaponId': wid[second] if second else 0, 'DeathPriority': min(KEY.get(main, 4), KEY.get(second, 4))})
        for i, w in enumerate(carry):
            g.add('SquadWeaponsJson', sw, {'UnitId': u, 'WeaponId': wid[w], 'Order': i})
            for j, x in enumerate(rnd[w]): g.add('WeaponAmmunitionsJson', wa, {'UnitId': u, 'WeaponId': wid[w], 'AmmunitionId': x, 'Order': j, 'Quantity': other.get(w, qty[w][j] if isinstance(qty[w], tuple) else qty[w])})
        g.add('SpecializationAvailabilitiesJson', card0, {'UnitId': u, 'SpecializationId': spec, 'MaxAvailabilityXp0': cards})
        out[name] = {'unit': u, 'hud': hud, 'spec': spec, 'cost': cost, 'cards': cards, 'men': n, 'weapons': {W[wid[w]]['HUDName'].strip(): k for w, k in carry.items()}}
    same = lambda a, b: all(W[a][k] == W[b][k] for k in W[b] if k not in ('Id', 'Name', 'HUDName', 'HUDIcon')); ok(all(same(wid[k], p) for k, p in parent.items()), 'every new weapon has every number of its parent')
    rec['pacific_infantry_1230'] = {**(rec.get('pacific_infantry_1230') or {}), **out}; return {'squads': len(out), 'per spec': dict(collections.Counter(v['spec'] for v in out.values())), 'new weapons': len(WEAPONS), 'with a picture of their own': own}


def rides(t, g, ok, dev, last=False):
    """after pacific_union_1230.vehicles(); last: every vehicle is made, each squad has a ride"""
    if not (dev or PUBLIC): return 'not in this build'
    U = t['Units']; by = {u['Name']: i for i, u in U.items() if u}; ta = next(r for r in t['TransportAvailabilitiesJson'].values() if r); n = 0
    for c in [r for r in t['SpecializationAvailabilitiesJson'].values() if r and r['SpecializationId'] in RIDES and U[r['UnitId']]['Type'] == 2]:
        men = sum(1 for r in t['SquadMembersJson'].values() if r and r['UnitId'] == c['UnitId']); fit = [x for x in RIDES_OF.get(U[c['UnitId']]['Name'], RIDES[c['SpecializationId']]) if x in by and U[by[x]]['InfantrySlots'] >= men]; ok(fit or not last, (U[c['UnitId']]['Name'], men, 'a ride with a seat for each man'))
        has = {r['UnitId'] for r in t['TransportAvailabilitiesJson'].values() if r and r['SpecializationAvailabilityId'] == c['Id']}
        for x in fit:
            if by[x] in has: continue
            g.add('TransportAvailabilitiesJson', ta, {'SpecializationAvailabilityId': c['Id'], 'UnitId': by[x]}); n += 1
    return n


def seals(t, g, ok, dev):
    """after the Navy SEALs: the SNT 6.8 mm fires their Shorty's round, the Pike is their own row"""
    if not (dev or PUBLIC): return 'not in this build'
    A, W = t['AmmunitionsJson'], t['WeaponsJson']; wid = MADE[tuple(WEAPONS)][0]; one = lambda tab, n: next(i for i, r in t[tab].items() if r and r['Name'] == n); short, pike, missile = one('AmmunitionsJson', 'FA Sig Spear Shorty 6.8x51'), one('WeaponsJson', 'FA Pike'), one('AmmunitionsJson', 'FA Pike'); n = [0, 0]
    ours = {i for i, u in t['Units'].items() if u and u['CountryId'] == COUNTRY}; ok(W[pike]['HUDName'] == 'Pike', 'the Pike')
    for r in [r for r in t['WeaponAmmunitionsJson'].values() if r and r['UnitId'] in ours]:
        if r['WeaponId'] == wid['SNT68']: g.put('WeaponAmmunitionsJson', r['Id'], {'AmmunitionId': short}); n[0] += 1
        if r['WeaponId'] == wid['PIKE']: g.put('WeaponAmmunitionsJson', r['Id'], {'WeaponId': pike, 'AmmunitionId': missile}); n[1] += 1
    for tab, col in (('SquadMembersJson', 'SpecialWeaponId'), ('SquadWeaponsJson', 'WeaponId')):
        for r in [r for r in t[tab].values() if r and r['UnitId'] in ours and r.get(col) == wid['PIKE']]: g.put(tab, r['Id'], {col: pike})
    ok(n == [1, 1], ('squads with the SNT 6.8 mm and the Pike', n)); return {'SNT 6.8 mm': A[short]['Damage'], 'Pike': pike}
