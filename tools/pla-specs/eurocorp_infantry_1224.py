"""Eurocorp infantry and recon infantry for Germany, France, the United Kingdom and Italy (Osama 24 Dec 2026 02:33 PST, Virgil's channel: "I want you
to start making infantry units for the Euro corp factions ... Germany is the Tank specialization, the panzergrendier. They have ok infantry and the
famous MG3 ... French are the moto spec but they get leclerc, they have powerful infantry and ... squad level mini mortars ... UK is the mech spec,
elite infantry, NLAW ... Italy, also a mech spec but more emphasis on its vehciles"; 02:3x "you can add them to the dev build, also need recon infantry").

Second pass (Osama 24 Dec 03:16: "don't worry about cost ... just focus on buidling fun unique infantry , each country has its own flavor"): every country
has mechanics the other three do not have, and a gap its vehicles or allies must cover. Tiers = the game's own (ArmorValue 6 line, 8 shock, 10 elite).
- Germany pins and spots, the tanks kill: MG3 KWS, MG3 on a tripod (500, Osama 28 Dec 2026 22:07: "should be 1000m range"), airburst GMW, ALADIN drone team with 2500 optics. Average men with a shock squad's rifle, no elite squad.
- France lobs: LGI Mle F1 51 mm mortar (750 m on the card, fire missions and direct fire from one pool, see LGI below) and APAV40 rifle grenades. Smoke at range. Short reach
  against tanks outside the Akeron team; the Fantassins carry six APILAS.
- United Kingdom ambushes: NLAW top attack, better concealment for the Rangers and recon. No knife weapon (Osama 13:3x: "Why is there a fucking knife weapon"). Few heavy support weapons.
- Italy keeps vehicles fighting: faster Bersaglieri (24 instead of 18), a repair team, Folgore recoilless gun, flamethrower, swimmers, Hero-30. No infantry ATGM.

Marked as dev items (Osama 24 Dec 03:24 "make sure you mark these units as dev items"): on dev-only-units.json, which gives the DEV tag (until 28 Dec: DEV in the name).
Patch icons (Osama 03:2x "based on real life patches", 03:58 "no room for the names on the top ... the patches are a monotone icon"): white real unit insignia with the
squad's weapon, in the style of the game's own infantry icons (tools/icons-src/euro_patches, credits in docs/credits/euro-insignia.md). The portrait stays the parent's.
Dev builds only: every unit is in dev-only-units.json; the cards leave a release with release_content_1128. Specs 24, 25 and 80 exist; Italy is new
(spec 90, shown in dev builds only). The battlegroup size of the Euro specs stays 0 (euro_bg_zero_1124). Rows come from the 'euroinf' reserved block.
Soldier bodies and weapon models are base-game stand-ins (no DLC content), so a weapon can look like its nearest relative (see MODEL below).

Rifles of today and tiers (Osama 24 Dec 18:51: "Ok let's apply it then. Can you make sure stats line up properly? Line, shock, elite matches their weapon stats"):
The Panzergrenadiere and the German shock squads carry the short G95KA1 (T2 round), the other line squads the G95A1 (HK416 A8, first delivered December 2025; T1), the Heimatschutz the G36.
A squad's tier decides the stat tier of its rifle, light machine gun, machine gun and shotgun (the game's T1 / T2 / T3 rounds; marksman and sniper rounds have the
same numbers in every tier). One name has one set of stats (UNIT-STANDARDS.md), so a squad of another tier needs a gun with another name: Sapeurs d'assaut carry the
real short HK416F-C and the FN Evolys 7.62 (the Minimi Para until 25 Dec), the Rangers' L403A1 fires the T3 round, the MAG 58 the T2 round. OPEN lists the squads that still carry a gun of another
tier because their country's regular squads carry the same gun; the check at the end fails on any mismatch that is not listed there.
United Kingdom: Special Air Service (Osama 24 Dec 19:27 "I want one uk spec to be the airborne SF like an SAS spec", 19:30 "Can you make a UK special air services that
focuses on all the high tech of UK? And elite infantry. OP infantry", "Again we want to have novel and interesting maybe even hypothetical weapons", "Drones aren't
interesting"): spec 91 with eight new squads from the real units (22 SAS, SBS, Special Reconnaissance Regiment, Special Forces Support Group, Pathfinders, Parachute
Regiment); the Rangers, Gurkhas, Javelin, Starstreak and fire support squads also get a card there. Elite squads fire the T3 rounds: L119A2 carbine (the special
forces' rifle), L7A2, Minimi Para; new weapons Carl Gustaf M4, L121A1 (AW50), and the Martlet launcher (light armour and helicopters, see MARTLET); Starstreak stays its own launcher. Vehicles, helicopters and
planes of the spec: uk_sas_1224.py.
MG3 KWS (Osama 24 Dec 19:0x: "Can we make the Mg3 do normal dps but extremely high rate of fire?"): bursts of 5 to 7 shots 0.1 s apart, each shot 0.3 damage, so the
damage per minute is the base game's MG3 (52) from six times as many shots; suppression per minute stays 39 % above the other machine guns.
Netherlands / Germany: marines (Osama 27 Dec 2026 12:20, Virgil's channel: "I want you to build the Dutch German marine spec. Infantry and put in some vehicles";
12:2x "Remember you can add near hypothetical weapons"; his plan of the same day: "elite infantry, wheeled vehicles, maybe not the heaviest tanks ... really good
helicopters and aircraft"): spec 92 with six squads of the Korps Mariniers and four of the German Navy (Seebataillon, Kampfschwimmer). The Dutch are the elite, small
and dear; the Germans are line infantry that fills the roster. Every squad swims. Dutch kit of today and of the next two years: HK416A5 (the corps' rifle), Minimi
Para, FN MAG, Accuracy AX, the Carl Gustaf M4 and Spike SR that replace the Panzerfaust 3 (Defensie, 2026), and the Spike LR2 on the new launcher.
German: G95KA1, MG4A3, RGW 90, and for the Kampfschwimmer the special forces' G95K and the Enforcer light missile (Leichtes Wirkmittel 1800+, 850 ordered for
the special forces in December 2019; that the Navy's swimmers carry it is our assumption). The squads get their rides from the spec's vehicles, which are made after them: nlde_marines_1227.py."""
import collections
import json

from pathlib import Path

import nlos_cruise_1124

ICONS = Path(__file__).resolve().parents[2] / 'mod/source/runtime-qa/icons'

EURO, ITALY = 5, 90
HP_PER_MAN = 5

# New weapons: key -> (parent weapon, HUDName, weapon fields, [(parent round, round fields), ...]). A round without fields is the parent row itself.
WEAPONS = {
    # Germany
    'G36': (638, 'G36A3', {}, [(16, None)]),   # Heimatschutz only
    'G95': (51, 'G95A1', {}, [(16, None)]),    # HK416 A8, 16.5 in barrel: the M27 row (an HK416) with the T1 round
    'G95K': (51, 'G95KA1', {}, [(357, None)]),  # 14 in barrel: the German shock squads (Panzergrenadiere, Panzerpioniere, Feuerunterstützungstrupp), T2 round
    # 30 bursts of 6 in 62.6 s (the other machine guns: 30 shots in 62 s): 172.5 shots a minute x 0.3 = 51.8 damage (MG3 52.3), x 10.5 = 1811 suppression (1306).
    # One shot stands for one round on the card (the others: three), 2400 rounds = the damage and the supply price of the 400 shots of another machine gun.
    'MG3KWS': (642, 'MG3 KWS', {'MagazineSize': 180, 'ShotsPerBurstMin': 5, 'ShotsPerBurstMax': 7, 'TimeBetweenShotsInBurst': 0.1, 'TimeBetweenBurstsMin': 1.4, 'TimeBetweenBurstsMax': 1.4},
               [(153, {'Name': 'EU 7.62x51mm MG3 KWS', 'HUDName': '7.62x51mm', 'Damage': 0.3, 'StressDamage': 10.5, 'HUDMultiplier': 1, 'SupplyCost': 0.1 / 6, 'ResupplyTime': 0.5 / 6})]),
    # Reusable (Osama 24 Dec 16:3x: "Pzf3 is a reusable launcher right? Units should only have 1 launcher per squad"): the firing unit stays, a round is a new tube.
    # Carl Gustaf M3 row (Type 62, base game), one carrier per squad with PZF3 rounds each, 8 s to fit a new round (the game's RPG-7V2).
    'PZF3': (36, 'Panzerfaust 3-IT', {'MagazineReloadTimeMin': 8.0, 'MagazineReloadTimeMax': 8.0}, [(2000139, {'HUDName': '110mm Tandem', 'PenetrationAtMinRange': 800.0, 'PenetrationAtGroundRange': 800.0, 'GroundRange': 250.0})]),
    'RGW90': (200, 'RGW 90', {}, [(128, {'HUDName': '90mm HEDP'})]),
    'GMW': (75, 'GMW', {}, [(279, {'HUDName': '40x53mm airburst'})]),
    # MG3 on the field mount: the M2 tripod body and crew, MG3 sound and fire rate; cannot fire on the move.
    'MG3L': (206, 'MG3 Feldlafette', {'AudioPreset': 'WEAPON_SOUND_PRESET_INF_MACHINEGUN_Medium_Caliber_MG3', 'FlashPerShot': 0.9, 'MagazineSize': 60, 'MagazineReloadTimeMin': 4.0,
              'MagazineReloadTimeMax': 4.0, 'ShotsPerBurstMin': 1, 'ShotsPerBurstMax': 1, 'TimeBetweenBurstsMin': 1.0, 'TimeBetweenBurstsMax': 1.0, 'TimeBetweenShotsInBurst': 0.0},
             [(153, {'HUDName': '7.62x51mm tripod', 'GroundRange': 400.0, 'DispersionHorizontalRadius': 3.0, 'DispersionVerticalRadius': 1.5})]),   # 800 m on the card (Osama 1 Jan 2027, 02:13: "mg feldlafette should be 800m range", Virgil V860; 1,000 m from 28 Dec)
    'G22': (764, 'G22A2', {}, [(389, {'HUDName': '.300 WM', 'GroundRange': 525.0})]),
    'G82': (56, 'G82', {}, [(275, None)]),
    # France
    'HK416F': (51, 'HK416F', {}, [(357, None)]),
    'HK416FC': (51, 'HK416F-C', {}, [(358, None)]),   # 11 in barrel, the Sapeurs d'assaut (elite): T3 round
    'HK269F': (533, 'HK269F', {}, [(29, None)]),
    # Osama 29 Dec 2026 01:39: twice the ammunition for every carrier (HE 10 -> 20, smoke 3 -> 6), 750 m on the card (was 680), and direct fire that "shares the same ammo pool
    # as the indirect fire mission ammo". The direct round is added at the end of the weapons; SharedAmmo.cs keeps the two HE counts equal.
    'LGI': (533, 'LGI Mle F1', {'MagazineReloadTimeMin': 8.0, 'MagazineReloadTimeMax': 8.0, 'AimTimeMin': 3.0, 'AimTimeMax': 4.0, 'CanShootOnTheMove': False}, [
        (133, {'HUDName': '51mm HE', 'Damage': 2.5, 'StressDamage': 90.0, 'HealthAOERadius': 10.0, 'StressAOERadius': 15.0, 'PenetrationAtMinRange': 20.0, 'PenetrationAtGroundRange': 20.0,
               'MinimalRange': 50.0, 'GroundRange': 375.0, 'MuzzleVelocity': 150.0, 'DispersionHorizontalRadius': 14.0, 'DispersionVerticalRadius': 14.0, 'SupplyCost': 5.0, 'ResupplyTime': 1.0}),
        (132, {'HUDName': '51mm smoke', 'MinimalRange': 50.0, 'GroundRange': 375.0, 'MuzzleVelocity': 150.0, 'DispersionHorizontalRadius': 14.0, 'DispersionVerticalRadius': 14.0,
               'SmokeRadius': 25.0, 'SmokeDuration': 30.0, 'SupplyCost': 5.0, 'ResupplyTime': 1.0})]),
    # Rifle grenade: direct lob, light armour and cover; every carrier has six.
    'APAV40': (533, 'APAV40', {'MagazineReloadTimeMin': 8.0, 'MagazineReloadTimeMax': 8.0}, [
        (29, {'HUDName': 'APAV40 rifle grenade', 'Damage': 4.0, 'StressDamage': 80.0, 'PenetrationAtMinRange': 100.0, 'PenetrationAtGroundRange': 100.0, 'HealthAOERadius': 7.0, 'GroundRange': 160.0,
              'MinimalRange': 20.0, 'SupplyCost': 5.0, 'ResupplyTime': 1.0})]),
    'M3T': (756, 'Benelli M3T', {}, [(359, None)]),
    'MAG58': (643, 'MAG 58', {}, [(76, None)]),   # T2: its two squads are shock
    'SCARPR': (54, 'SCAR-H PR', {'ModelFileName': 'SCAR-H', 'HUDIcon': 'INF_SCARH_LR'}, [(40, None)]),
    'HECATE': (56, 'Hécate II', {'HUDIcon': 'INF_HECATE'}, [(275, None)]),
    'AKERON': (62, 'Akeron MP', {}, [(2000177, {'HUDName': 'Akeron MP', 'GroundRange': 750.0})]),
    'MISTRAL': (630, 'Mistral 3', {}, [(474, {'HUDName': 'Mistral 3', 'LowAltRange': 1150.0, 'MaxSeekerDistance': 1400.0})]),
    # United Kingdom
    'L85': (50, 'L85A3', {}, [(357, None)]),
    'L123': (58, 'L123A3 UGL', {}, [(29, None)]),
    'KS1': (67, 'L403A1', {}, [(469, None)]),   # T3 close-quarter round: the Rangers are elite
    'L7': (643, 'L7A2 GPMG', {}, [(390, None)]),
    'L129': (54, 'L129A1', {}, [(40, None)]),
    'L115': (764, 'L115A3', {}, [(389, None)]),
    'L128': (45, 'L128A1', {}, [(359, None)]),
    'NLAW': (2021405, 'NLAW', {}, [(2021404, {'HUDName': '150mm top attack', 'GroundRange': 300.0})]),   # 600 m (Osama 30 Dec 2026 01:03: "NLAW set to 600m range"); 700 m until then, as the SRAW it is a copy of
    # Special forces carbine (Colt Canada C8), suppressed: the Mk18 row with the T3 close-quarter round.
    'L119': (67, 'L119A2', {}, [(469, None)]),
    'AW50': (56, 'L121A1', {}, [(275, None)]),   # Accuracy International AW50F, .50
    'ASM': (200, 'L2A1 ASM', {}, [(128, {'HUDName': '90mm ASM', 'PenetrationAtMinRange': 60.0, 'PenetrationAtGroundRange': 60.0, 'Damage': 9.5, 'HealthAOERadius': 10.0})]),
    # Two launchers, not one (Osama 24 Dec 20:20: "Let's not mix the star streak and martlet").
    # Starstreak: three darts at Mach 3.5 on a laser beam, against aircraft only: the fastest missile in the game (AMRAAM 1150), more damage and penetration than a Stinger.
    'HVM': (630, 'Starstreak', {}, [(599, {'HUDName': 'Starstreak HVM', 'Damage': 9.0, 'MaxSpeed': 1200.0, 'Acceleration': 900.0, 'PenetrationAtMinRange': 120.0, 'PenetrationAtGroundRange': 120.0})]),
    # Martlet (Lightweight Multirole Missile): one missile for light armour and for helicopters. The game has that kind of weapon on foot already, the Fletcher of
    # the Delta Force squad (laser-guided, TargetType 47, a ground and a low-altitude range); the Martlet is that row with one tube, more range and a smaller blast.
    'MARTLET': (536, 'Martlet LMM', {'MagazineSize': 1, 'ShotsPerBurstMin': 1, 'ShotsPerBurstMax': 1, 'TimeBetweenShotsInBurst': 0.0, 'MagazineReloadTimeMin': 6.0, 'MagazineReloadTimeMax': 6.0,
                                     'HUDIcon': 'FA_PLA_WP_EU_HVM'}, [
        (327, {'HUDName': 'Martlet', 'Damage': 6.0, 'StressDamage': 180.0, 'PenetrationAtMinRange': 80.0, 'PenetrationAtGroundRange': 80.0, 'HealthAOERadius': 8.0, 'StressAOERadius': 8.0, 'MinimalRange': 50.0,
               'GroundRange': 900.0, 'LowAltRange': 900.0, 'MaxSeekerDistance': 900.0, 'MuzzleVelocity': 500.0, 'DispersionHorizontalRadius': 2.0, 'DispersionVerticalRadius': 1.0, 'SupplyCost': 60.0})]),
    # Italy
    'FOLGORE': (202, 'Folgore', {'CanShootOnTheMove': False, 'AimTimeMin': 2.0, 'AimTimeMax': 3.0}, [
        (2000453, {'HUDName': '80mm HEAT', 'PenetrationAtMinRange': 450.0, 'PenetrationAtGroundRange': 450.0, 'GroundRange': 450.0, 'MuzzleVelocity': 450.0})]),
    'T148': (698, 'T-148/B', {}, [(550, {'HUDName': 'Flame', 'GroundRange': 75.0, 'MinimalRange': 5.0, 'HealthAOERadius': 12.0, 'StressAOERadius': 20.0, 'StressDamage': 300.0})]),
    'HERO30': (2018447, 'Hero-30', {}, [(2018448, {'HUDName': 'Hero-30', 'SupplyCost': 100.0})]),
    'ARX': (50, 'ARX160 A3', {'ModelFileName': 'SCAR-H'}, [(16, None)]),
    'GLX': (533, 'GLX160', {}, [(29, None)]),
    'MG4259': (642, 'MG 42/59', {}, [(76, None)]),
    'TRG42': (764, 'TRG-42', {}, [(389, None)]),
    # Osama 25 Dec 2026 18:44, looking at the SAS cards: "we really couldnt come up with special weapons for the SAS forr their MG slot or DMR?". Last in the list, so that no id of an older row moves. Until then the SAS
    # carried the line infantry's L7A2 and L129A1. L129A2: the Royal Marines' 6.5 mm Creedmoor Sharpshooter of 2023 (LMT MARS-H, 18 in barrel, suppressor), chosen for
    # its reach past 800 m: the silenced M110 row with the T3 marksman round at 400 instead of 300. The machine gun: see RM338 below.
    'L129A2': (540, 'L129A2', {'HUDIcon': 'FA_PLA_WP_EU_L129'}, [(391, {'HUDName': '6.5mm Creedmoor', 'GroundRange': 400.0})]),
    # Osama 25 Dec 2026 18:53: "RM338 is ok to add". The SAS machine gun under the name of the .338 Norma Magnum gun that is built in the United Kingdom (True Velocity
    # RM338, the Lightweight Medium Machine Gun; FN UK in Kent makes and assembles it): the MG 338 row and its round as they are, so the American gun keeps its name.
    'RM338': (629, 'RM338', {}, [(473, None)]),
    # Osama 25 Dec 2026 18:52: "the fn evolys should go to the french infantry too". France ordered several thousand (5,000 reported) at Eurosatory, June 2026, in 5.56
    # and 7.62, to replace the Minimi; its special forces had it before. The Minimi row with the T2 round, which is the tier of the three squads that carry it (they
    # stood in OPEN with a T1 gun), and the aim time of an automatic rifle (1 s, as the M27 IAR; a Minimi takes 1 to 2): FN's own claim for it is a belt-fed gun
    # that handles like a rifle.
    'EVOLYS': (739, 'FN Evolys', {'AimTimeMin': 1.0, 'AimTimeMax': 1.0}, [(360, None)]),
    # Osama 25 Dec 2026 19:23, on the rest of my list of new machine guns and marksman rifles for the Euro faction: "Yes these are all good". Every one is a real
    # weapon of its army, and each fills a hole: Germany and Italy had no marksman rifle at all, Germany's shock squads carried the line infantry's MG3, its recon
    # squads and the Parachute Regiment had no machine gun.
    # FN Evolys 7.62 (the same French order, the 7.62 gun): the Sapeurs d'assaut, in place of the Minimi Para. The FN MAG row with the T3 round (the squad is
    # elite) and the aim time of a light machine gun (1 to 2 s; a MAG takes 2 to 3): 6.2 kg against the MAG's 11.8. Another name than the 5.56 gun: one name, one set of stats.
    'EVOLYS762': (643, 'FN Evolys 7.62', {'AimTimeMin': 1.0, 'AimTimeMax': 2.0}, [(390, None)]),
    # MG5 (HK121, the Bundeswehr's standard machine gun since 2015): the Feuerunterstützungstrupp, a shock squad, in place of the MG3 KWS (the Panzerpioniere too until 29 Dec 2026).
    # The FN MAG row with the T2 round, so they leave OPEN for this gun. The Panzergrenadiere keep the MG3 KWS and its bursts: that gun is their spec's signature.
    'MG5': (643, 'MG5', {}, [(76, None)]),
    # MG4A3 (5.56, the Bundeswehr's light machine gun): Spähtrupp and ALADIN-Trupp, which had rifles only. The game's MG4 row with the T1 round (line squads);
    # the game's own "MG4" is a T3 gun of the KSK, hence the name of the army's current version.
    'MG4A3': (753, 'MG4A3', {}, [(51, None)]),
    # G28 (HK417, the Bundeswehr's marksman rifle since 2011): the spotter of the Scharfschützen and two men of the Feuerunterstützungstrupp. The M110 row as it is,
    # like the L129A1 and the SCAR-H PR.
    'G28': (54, 'G28', {}, [(40, None)]),
    # ARX200 (Beretta, 7.62, the Italian Army's marksman rifle since 2015): Bersaglieri d'assalto, Lagunari, Acquisitori and the spotter of the Tiratori scelti.
    'ARX200': (54, 'ARX200', {'HUDIcon': 'INF_SCARH_DMR'}, [(40, None)]),
}
# ---- Netherlands / Germany marine spec (Osama 27 Dec 2026). Made after every weapon and round above (the Folgore's HE round included), so that no id of an older row moves.
WEAPONS_1227 = {
    # FN MAG: the Dutch general purpose machine gun under its own name. The MAG row with the T3 round, as the L7A2: the Dutch squads are elite. The game's own MAG picture.
    'FNMAG': (643, 'FN MAG', {}, [(390, None)]),
    # G95K: the HK416 A7 of the German special forces (Kommando Spezialkräfte and the Navy's Kampfschwimmer, since 2019), not the army's G95KA1 (HK416 A8). The base
    # game's short suppressed HK416 row and its T3 close-quarter round; the game's own HK416 picture.
    'G95KSM': (754, 'G95K', {}, [(469, None)]),
    # Spike LR2 on the new launcher the Dutch army and marines switch to (letter to parliament 2024): an exact copy of the Spike LR row. The 2,000 m and 170 mm of 27 Dec
    # were invented numbers (Osama 28 Dec 2026 22:13: "like what is this goofy ass range"). The game's own Spike picture.
    'SPIKELR2': (697, 'Spike LR2', {}, [(2000177, {'HUDName': 'Spike LR2'})]),
    # Enforcer (MBDA, Leichtes Wirkmittel 1800+): a 7 kg guided missile for the special forces, for what lies beyond the reach of the RGW 90: light vehicles, weapon
    # teams and men in cover out to 1,800 m and more in the real world. Like the Martlet it is the Delta Force's Fletcher row (laser-guided, infantry and vehicles) with one tube;
    # A small warhead, and it cannot fire at helicopters. Reach on the game's own scale (Osama 27 Dec 2026 12:55: "In game it should be more like 1000 arsenal
    # range no? Aren't Javelins like 4km irl but 1500 in game"): 500, which the card shows as 1,000 m, as the base game's Spike SR, the other missile of the
    # 2 km class (Javelin 4 km = 1,500 on the card, Spike LR 4 km = 1,600). It was 900, the real metres put on the card.
    # Osama 29 Dec 2026 02:40: "Enforcer across the board should be 10 damage", "enforcer has 50 penetration HEAT" (5.5 and 70 before).
    'ENFORCER': (536, 'Enforcer', {'MagazineSize': 1, 'ShotsPerBurstMin': 1, 'ShotsPerBurstMax': 1, 'TimeBetweenShotsInBurst': 0.0, 'MagazineReloadTimeMin': 6.0, 'MagazineReloadTimeMax': 6.0}, [
        (327, {'HUDName': 'Enforcer', 'Damage': 10.0, 'StressDamage': 160.0, 'PenetrationAtMinRange': 50.0, 'PenetrationAtGroundRange': 50.0, 'HealthAOERadius': 8.0, 'StressAOERadius': 8.0, 'MinimalRange': 50.0,
               'GroundRange': 500.0, 'LowAltRange': 0.0, 'MaxSeekerDistance': 500.0, 'MuzzleVelocity': 400.0, 'DispersionHorizontalRadius': 2.0, 'DispersionVerticalRadius': 1.0, 'TargetType': 39, 'SupplyCost': 50.0})]),
    # APILAS (Osama 29 Dec 2026 01:5x: the Fantassins "should have 6 x APILAS"): the same weapon as the Taiwanese marines' APILAS (roc.py), a copy of the AT4CS HP row and its round
    # (750 mm; the real 112 mm warhead is given as over 720 mm). The Taiwanese row is made later in the batch and only in dev builds, so this is a row of its own.
    'APILAS': (631, 'APILAS', {}, [(2000139, None)]),
}
# ---- NLMARSOF M-Squadron (Osama 29 Dec 2026 03:21: "NLMARSOF M-Squadron are good add those"). Made after every weapon and round above, so that no id of an older row moves.
WEAPONS_1229 = {
    # SIG MCX with the integral suppressor, bought for NLMARSOF in 2016: an exact copy of the base game's suppressed HK 416A5 row with its T3 close-quarter round.
    'MCX': (754, 'SIG MCX', {}, [(469, None)]),
    # FN P90 with suppressor, the M-Squadron's gun for counter-terror work inside the country: an exact copy of the base game's MP5SD6 row and its round.
    'P90': (508, 'FN P90', {}, [(341, {'HUDName': '5.7x28mm'})]),   # the round under its own calibre name; every number of the 9x19 row
}
# SAS Sniper Team, Osama 30 Dec 2026 03:0x: "SAS Sniper team cheytac intervention we'll add it over the barret", "and the 338 should be the AWM". Made after every row above. The CheyTac is an exact copy of the L121A1 it takes the place of, round
# included, until he gives numbers for the .408; the AWM is the L115A3 under its own name for this squad (the Iron Division's Sniper Pair keeps the L115A3).
WEAPONS_1230 = {
    'M200': (56, 'CheyTac M200 Intervention', {}, [(275, None)]),   # picture of its parent row until its own is drawn
    'AWM': (764, 'AWM', {'HUDIcon': 'FA_PLA_WP_EU_L115'}, [(389, None)]),
}
# Weapon pictures (Osama 24 Dec 13:11: "make weapon icons of the new weapons. Look up imagery of a side profile"): key K -> FA_PLA_WP_EU_K, drawn from side photos of
# the real weapon (tools/icons-src/euro_weapons, docs/credits/euro-weapon-icons.md). The rest keep the game's own picture, because it shows the same gun:
# G36A3, MG3 KWS and MG 42/59 (INF_MG3), G82 (M107), MAG 58 and L7A2 (INF_FN_MAG), SCAR-H PR, Hécate II, L128A1 (Benelli M4 = M1014), MG4A3 (the game's MG4).
# Osama 26 Dec 2026 17:53: "you didn't make the icons for the new mg's": the machine guns of 25 Dec had the picture of their parent row (RM338 the American
# MG 338, both Evolys the Minimi, the MG5 the MG4). RM338, EVOLYS, EVOLYS762 and MG5 are drawn from the real guns now.
ICON = ('G95', 'G95K', 'HK416FC', 'PZF3', 'RGW90', 'GMW', 'MG3L', 'G22', 'HK416F', 'HK269F', 'LGI', 'APAV40', 'M3T', 'AKERON', 'MISTRAL', 'L85', 'L123', 'KS1', 'L129', 'L115', 'NLAW', 'ASM', 'HVM',
        'FOLGORE', 'T148', 'HERO30', 'ARX', 'GLX', 'TRG42', 'RM338', 'EVOLYS', 'EVOLYS762', 'MG5', 'ENFORCER', 'APILAS', 'MCX', 'P90')
# Existing weapons, used as they are: key -> (weapon, HUDName, round).
REUSE = {'AG36': (639, 'AG36', 29), 'MG3': (642, 'MG3', 153), 'MINIPARA': (755, 'Minimi Para', 471), 'M590': (199, 'M590A1', 43), 'SPIKE': (697, 'Spike LR', 2000177),
         'STINGER': (65, 'FIM-92F Stinger', 462), 'MINIMI': (739, 'Minimi', 51), 'AT4': (59, 'AT4CS-RS', 2000131), 'AT4HP': (631, 'AT4CS HP', 2000139), 'JAVELIN': (62, 'Javelin', 2000149), 'JAVELINLW': (659, 'Javelin LWCLU', 2000174),
         'BENELLI': (756, 'Benelli M4', 359), 'M107': (56, 'M107', 275), 'CG4': (766, 'Carl Gustaf M4', 2000138),
         # Netherlands / Germany marine spec: weapons of the base game that these units really carry
         'HK416A5': (754, 'HK 416A5', 469), 'AXMC': (764, 'AXMC', 389), 'MG4KSK': (753, 'MG4', 368), 'SPIKESR': (644, 'Spike SR', 2000173),
         'FLASH': (590, 'Flashbang', 442)}   # M-Squadron: the base game's flashbang, one, as the Delta Force carries it
# Rounds per carrier.
QTY = {'G36': 160, 'G95': 160, 'G95K': 160, 'HK416F': 160, 'HK416FC': 160, 'MINIPARA': 400, 'L85': 160, 'ARX': 160, 'KS1': 240, 'AG36': 48, 'HK269F': 48, 'L123': 48, 'GLX': 48, 'MG3KWS': 2400, 'MG3': 400, 'MG4259': 400, 'MAG58': 400, 'L7': 400,
       'MINIMI': 400, 'PZF3': 4, 'RGW90': 1, 'ASM': 1, 'NLAW': 1, 'AT4': 1, 'AT4HP': 1, 'M590': 96, 'BENELLI': 96, 'L128': 96, 'GMW': 192, 'G22': 40, 'L115': 40, 'TRG42': 40, 'G82': 30, 'HECATE': 30,
       'M107': 30, 'SCARPR': 100, 'L129': 100, 'SPIKE': 4, 'AKERON': 4, 'JAVELIN': 4, 'STINGER': 4, 'MISTRAL': 4, 'HVM': 4, 'LGI': (20, 20, 6), 'MG3L': 600, 'APAV40': 6, 'M3T': 96, 'FOLGORE': (6, 6), 'T148': 16, 'HERO30': 6, 'L119': 240, 'AW50': 30, 'CG4': 6, 'MARTLET': 6, 'L129A2': 100, 'RM338': 400, 'EVOLYS': 400, 'EVOLYS762': 400, 'MG5': 400, 'MG4A3': 400, 'G28': 100, 'ARX200': 100,
       'FNMAG': 400, 'G95KSM': 240, 'SPIKELR2': 4, 'ENFORCER': 4, 'HK416A5': 240, 'AXMC': 40, 'MG4KSK': 400, 'SPIKESR': 1, 'APILAS': 1, 'JAVELINLW': 3, 'MCX': 240, 'P90': 240, 'FLASH': 1, 'M200': 30, 'AWM': 40}
# Another number of rounds for one squad (Osama 29 Dec 2026: "Panzergren need 6 PZF 3 ammo", "spahtrupp should get a pzf 3 with 3 ammo": in place of its one RGW 90; "the panzergren mg3 should only have 3 pzf 3 shots").
QTY_SQUAD = {('EU UK SAS Fire Team', 'MARTLET'): 8, ('EU IT Bersaglieri', 'PZF3'): 6, ('EU DE Panzergrenadiere', 'PZF3'): 6, ('EU DE MG-Gruppe', 'PZF3'): 3, ('EU DE Spaehtrupp', 'PZF3'): 3}
# Casualty order: highest dies first (infantry_order_1122).
FIRST, LATE, LAST = 4, 2, 1
KEY = {'MG3KWS': LATE, 'MG3': LATE, 'MG4259': LATE, 'MAG58': LATE, 'L7': LATE, 'SCARPR': LATE, 'L129': LATE, 'LGI': LAST, 'SPIKE': LAST, 'AKERON': LAST, 'JAVELIN': LAST, 'STINGER': LAST,
       'MISTRAL': LAST, 'HVM': LAST, 'GMW': LAST, 'G22': LAST, 'G82': LAST, 'HECATE': LAST, 'L115': LAST, 'TRG42': LAST, 'M107': LAST, 'NLAW': 3, 'PZF3': LAST, 'AT4': 3, 'AT4HP': 3, 'RGW90': 3, 'ASM': 3, 'MG3L': LAST, 'FOLGORE': LAST, 'HERO30': LAST, 'T148': LATE, 'AW50': LAST, 'CG4': LAST, 'MARTLET': LAST, 'MINIPARA': LATE, 'L129A2': LATE, 'RM338': LATE, 'EVOLYS': LATE, 'EVOLYS762': LATE, 'MG5': LATE, 'MG4A3': LATE, 'G28': LATE, 'ARX200': LATE,
       'FNMAG': LATE, 'SPIKELR2': LAST, 'ENFORCER': LAST, 'AXMC': LAST, 'MG4KSK': LATE, 'SPIKESR': 3, 'APILAS': 3, 'JAVELINLW': LAST, 'FLASH': LAST, 'M200': LAST, 'AWM': LAST}
VILKAS, LATVIA, RESERVE, ESTONIA, BSNIPER = 'BALT_GelezinisVilkas', 'BALT_MehanizetieKajinieki', 'BALT_LithuanianReserve', 'BALT_EestiScouts', 'BALT_Sniper'
ARMY, RANGER, SNIPER, ENGINEER, CREW = 'US_Army_rifle', 'US_Ranger_Rifle1', 'US_ArmySniper_Rifle1', 'US_Army_Engineer_rifle2', 'US_Army_M2'
LAUNCH = 'US_Army_Weapon'
DELTA, FRECON, GBERET, AIRBORNE, RSNIPER = 'Delta_Rifle1', 'US_ForceRecon_rifle', 'GreenBerets_Rifle1', 'US_Airborne_rifle1', 'US_Ranger_Sniper'
LINE, SHOCK, ELITE = 6, 8, 10
SAS_T = ('TEST UK Jackal 2 MWMIK', 'TEST UK Land Rover 101', 'TEST UK Mastiff PPV', 'TEST UK Boxer MIV')   # the Boxer MIV since 1 Jan 2027 02:41: "move boxer MIV to the SAS spec" (V876; one unit, one spec)
DE_T, FR_T, UK_T, IT_T = ('DE Puma', 'DE Marder 1A3', 'DE TPz Fuchs'), ('TEST FR VBMR Griffon', 'FR Panhard GD', 'TEST FR VBCI', 'TEST FR GBC 180'), ('UK Warrior', 'UK Bulldog'), ('M113A3',)

# Name: (spec, HUDName, parent card, cost, cards, tier, ability, body, squad). squad = (men, primary, special) groups; ability None = the parent's.
S24, S25, S80, S90, S91, S92 = 24, 25, 80, ITALY, 91, 92
CARDS = {
    # ---- Germany: Panzerbrigade 45 "Litauen"
    'EU DE Panzergrenadiere': (S25, 'Panzergrenadiere', 57, 70, 8, SHOCK, None, VILKAS, [(1, 'G95K', 'AG36'), (1, 'G95K', 'PZF3'), (3, 'G95K', None), (2, 'MG3KWS', None)]),   # Osama 29 Dec 2026 02:0x: shock rifle round (see OPEN), 6 PzF 3 rounds, 50 -> 60 -> 70 points ("should be 65 pts", "maybe even 70 actually"); 13:2x: "panzergren and panzergren mg 3 should be 7 man": a third plain rifleman in each (the MG3 squad left minutes later, see below)
    # Osama 29 Dec 2026 13:2x: "we're going to replace the sMG-Trup over the panzergren MG3 team. sMG-Trupp is 7 man and has 3 MG3 Feldlafette and the rest of have rifles, they'res 60 pts".
    # The Panzergrenadiere MG3 squad leaves the game in osama_orders_1317_1229.early(); its line stays here so that the squads after it keep their numbers.
    'EU DE MG-Gruppe': (S25, 'Panzergrenadiere MG3', 370, 60, 4, SHOCK, None, VILKAS, [(1, 'G95K', 'PZF3'), (3, 'G95K', None), (3, 'MG3KWS', None)]),
    'EU DE sMG-Trupp': (S25, 'sMG-Trupp', 149, 60, 4, LINE, None, VILKAS, [(4, 'G95', None), (3, 'MG3L', None)]),   # four men, two tripods and 50 points until then
    'EU DE Panzerpioniere': (S25, 'Panzerpioniere', 146, 60, 4, SHOCK, 'smoke4', VILKAS, [(5, 'G95K', 'RGW90'), (1, 'BENELLI', 'RGW90'), (1, 'BENELLI', None)]),   # Osama 29 Dec 2026 02:0x: "replace the mg and 1 rifle with 2 shotguns"
    'EU DE MELLS-Trupp': (S25, 'MELLS-Trupp', 438, 75, 4, LINE, None, VILKAS, [(3, 'G95', None), (1, 'G95', 'SPIKE')]),
    'EU DE Fliegerfaust-Trupp': (S25, 'Fliegerfaust 2 Trupp', 69, 50, 6, LINE, None, VILKAS, [(2, 'G95', None), (2, 'G95', 'STINGER')]),
    'EU DE GMW-Trupp': (S25, 'GMW-Trupp', 149, 40, 4, LINE, None, VILKAS, [(2, 'G95', None), (2, 'GMW', None)]),
    'EU DE Heimatschutz': (S25, 'Heimatschutz', 57, 45, 8, LINE, None, RESERVE, [(5, 'G36', None), (1, 'G36', 'PZF3'), (1, 'MG3', None)]),   # seven men since 29 Dec 2026 (Osama: "to fit in transports, lose 1 rifle"), 35 -> 45 points ("they go to 40 pts", "maybe even 45 pts")
    'EU DE Spaehtrupp': (S25, 'Spähtrupp', 726, 35, 8, LINE, None, VILKAS, [(1, 'G95', 'PZF3'), (1, 'G95', 'AG36'), (1, 'MG4A3', None)]),
    'EU DE ALADIN-Trupp': (S25, 'ALADIN-Trupp', 726, 60, 3, LINE, None, VILKAS, [(2, 'G95', None), (1, 'MG4A3', None)]),
    'EU DE JFST': (S25, 'Feuerunterstützungstrupp', 350, 50, 4, SHOCK, None, VILKAS, [(2, 'G95K', None), (2, 'G28', None), (2, 'MG5', None)]),   # Joint Fire Support Team of four men until 29 Dec 2026 (Osama: a German name, six men, one more MG and G28)
    'EU DE Scharfschuetzen': (S25, 'Scharfschützen', 278, 75, 4, LINE, None, BSNIPER, [(1, 'G28', None), (1, 'G22', None), (1, 'G82', None)]),
    # ---- France: 2e Brigade Blindée. Squads of Osama 29 Dec 2026 01:41-01:56: no anti-tank weapon in the Groupe LGI and the Sapeurs, the LGI only with the Voltigeurs,
    # Groupe LGI, Sapeurs and Patrouille; Fantassins six APILAS and two Evolys, Marsouins a second SCAR-H PR, Sapeurs a third shotgun, SAED a second Evolys.
    'EU FR Fantassins': (S24, 'Fantassins SCORPION', 57, 55, 8, SHOCK, None, LATVIA, [(4, 'HK416F', 'APILAS'), (1, 'EVOLYS', 'APILAS'), (1, 'EVOLYS', None), (1, 'SCARPR', 'APILAS')]),
    'EU FR Voltigeurs': (S24, 'Grenadiers-voltigeurs', 57, 60, 6, SHOCK, None, LATVIA, [(6, 'HK416F', 'APAV40'), (1, 'HK416F', 'LGI'), (1, 'EVOLYS', None)]),
    'EU FR Marsouins RMT': (S24, 'Marsouins du Tchad', 64, 80, 3, SHOCK, None, LATVIA, [(1, 'HK416F', 'HK269F'), (3, 'HK416F', 'AT4HP'), (1, 'HK416F', None), (2, 'MAG58', None), (2, 'SCARPR', None)]),
    'EU FR Groupe LGI': (S24, "Groupe d'appui LGI", 57, 55, 4, SHOCK, None, LATVIA, [(3, 'HK416F', 'LGI'), (2, 'HK416F', None), (1, 'MAG58', None)]),
    'EU FR Sapeurs': (S24, "Sapeurs d'assaut", 146, 65, 4, ELITE, 'smoke4', LATVIA, [(2, 'HK416FC', None), (3, 'M3T', None), (1, 'HK416FC', 'LGI'), (1, 'EVOLYS762', None)]),
    'EU FR Akeron MP': (S24, 'Équipe Akeron MP', 438, 85, 4, SHOCK, None, LATVIA, [(3, 'HK416F', None), (1, 'HK416F', 'AKERON')]),
    'EU FR Mistral 3': (S24, 'Équipe Mistral 3', 69, 60, 6, SHOCK, None, LATVIA, [(2, 'HK416F', None), (2, 'HK416F', 'MISTRAL')]),
    'EU FR Patrouille': (S24, 'Patrouille de reconnaissance', 726, 35, 8, SHOCK, None, LATVIA, [(1, 'HK416F', None), (1, 'HK416F', 'AT4'), (1, 'HK416F', 'LGI')]),
    # SAED, Osama 29 Dec 2026 13:17: "remove 1 Evolys and give them 3 APILAS to replace the AT4CS HP". Six men as before: the second Evolys gunner is a rifleman with the third APILAS.
    'EU FR SAED': (S24, 'Éclaireurs SAED', 61, 75, 4, SHOCK, None, LATVIA, [(1, 'HK416F', 'HK269F'), (3, 'HK416F', 'APILAS'), (1, 'SCARPR', None), (1, 'EVOLYS', None)]),
    'EU FR Tireurs': (S24, "Tireurs d'élite Hécate II", 278, 75, 4, SHOCK, None, BSNIPER, [(1, 'HK416F', None), (1, 'SCARPR', None), (1, 'HECATE', None)]),   # shock as the other French squads: the spotter's HK416F is a T2 rifle
    # ---- United Kingdom: The Iron Division
    'EU UK Armoured Infantry': (S80, 'Armoured Infantry', 57, 65, 8, SHOCK, None, ARMY, [(1, 'L85', 'L123'), (4, 'L85', 'NLAW'), (2, 'L7', None)]),   # Osama 29 Dec 2026 02:08: seven men (one rifle and one grenade launcher less), five NLAW; 13:3x: "armored infantry lose the L129A1 and get 1 more GPMG"; 13:51: "armored infantry carry 4 NLAW" (the second gunner had kept the marksman's)
    'EU UK Gurkhas': (S91, 'Royal Gurkha Rifles', 64, 75, 3, ELITE, 'smoke4', ARMY, [(2, 'L85', 'L123'), (1, 'L85', 'CG4'), (3, 'L85', None), (3, 'L128', None)]),   # Osama 30 Dec 2026 01:18, "rework the whole unit", "Gurkha is 9 man": see osama_gurkha_1230.py (the Carl Gustaf's own round)
    'EU UK Rangers': (S91, 'Ranger Regiment', 72, 90, 2, ELITE, None, RANGER, [(2, 'KS1', None), (3, 'KS1', 'NLAW'), (1, 'KS1', None), (1, 'L7', None), (1, 'L129', None)]),   # Osama 30 Dec 2026 01:13: "ranger regiment remove their UGL": the first two men are riflemen now
    'EU UK NLAW Section': (S80, 'NLAW Tank Hunters', 707, 70, 4, SHOCK, None, ARMY, [(6, 'L85', 'NLAW')]),   # Osama 29 Dec 2026 02:04: "lose mg gain 1 more nlaw"
    'EU UK Assault Pioneers': (S80, 'Assault Pioneers', 146, 65, 4, ELITE, 'smoke4', ENGINEER, [(4, 'L85', 'ASM'), (2, 'L128', 'ASM'), (1, 'L128', None)]),   # Osama 29 Dec 2026 02:07: "lose 1 l7 gain 1 shotgun"
    'EU UK Javelin': (S80, 'Javelin Detachment', 438, 90, 4, SHOCK, None, ARMY, [(3, 'L85', None), (1, 'L85', 'JAVELIN')]),
    'EU UK Starstreak': (S80, 'Starstreak Detachment', 69, 65, 6, SHOCK, None, ARMY, [(2, 'L85', None), (2, 'L85', 'HVM')]),
    'EU UK Recce Patrol': (S80, 'Recce Patrol', 726, 40, 8, SHOCK, None, ARMY, [(1, 'L85', None), (1, 'L85', 'NLAW'), (1, 'L85', 'L123')]),
    'EU UK FST': (S80, 'Fire Support Team', 350, 60, 4, SHOCK, None, ARMY, [(4, 'L85', None), (3, 'L7', None)]),   # Osama 29 Dec 2026 02:06: seven men, three L7A2, no NLAW, no L129
    'EU UK Sniper Pair': (S80, 'Sniper Pair L115A3', 68, 60, 4, SHOCK, None, SNIPER, [(1, 'L129', None), (1, 'L115', None)]),   # shock armour since 29 Dec 2026 (Osama 02:2x: the Iron Division's squads "should all be shock level"); it was the last line squad of the spec
    # ---- United Kingdom: Special Air Service (spec 91). Elite squads on the T3 rounds; the Paras are the shock squad with the L85A3.
    'EU UK SAS Sabre': (S91, 'SAS Sabre Troop', 150, 120, 2, ELITE, 'smoke4', DELTA, [(2, 'L119', 'NLAW'), (4, 'L119', None), (1, 'RM338', None), (1, 'L129A2', None)]),
    'EU UK SAS Fire Team': (S91, 'SAS Martlet Team', 416, 110, 2, ELITE, None, DELTA, [(2, 'L119', 'MARTLET'), (3, 'L119', None), (1, 'L129A2', None)]),   # Osama 26 Dec 2026 17:59: "martlet team doesn't get javelins, just martlets"; 30 Dec 2026 01:05: "SAS Martlet team are 6 man and they have 8 ammo" (two riflemen more, 8 missiles; four men and 6 until then)
    'EU UK SAS Snipers': (S91, 'SAS Sniper Team', 76, 90, 2, ELITE, None, RSNIPER, [(1, 'AWM', None), (1, 'M200', None), (1, 'L119', None)]),   # 30 Dec 2026: see WEAPONS_1230. 2 Jan 2027: a sniper stands in front, the spotter behind (Osama: "something seriously wrong with the SAS sniper team"; Virgil V1170, 2)
    'EU UK SBS': (S91, 'Special Boat Service', 336, 95, 2, ELITE, 'smoke4', FRECON, [(2, 'L128', None), (2, 'L119', None), (1, 'L119', 'FLASH'), (1, 'MINIPARA', None)]),   # Osama 30 Dec 2026 03:0x: "SBS is a cqc SF team for SAS": shotguns, short L119A2, one flashbang, smoke; no NLAW. By the pattern of the M-Squadron (Virgil V443)
    'EU UK SRR': (S91, 'Special Reconnaissance Regiment', 177, 95, 3, ELITE, None, GBERET, [(1, 'L119', 'JAVELINLW'), (2, 'L119', None)]),   # Osama 29 Dec 2026 03:07: three Javelin, "the longe range ones" (1,500 m, as the Rangers), 95 points; 30 Dec 01:08: "remove the L129 from the Special recon regiment and make them 3 man"
    'EU UK SFSG': (S91, 'Special Forces Support Group', 72, 110, 3, ELITE, 'smoke4', RANGER, [(1, 'L119', 'CG4'), (2, 'L119', 'NLAW'), (3, 'L119', None), (2, 'L7', None), (1, 'L129', None)]),
    'EU UK Pathfinders': (S91, 'Pathfinders', 350, 65, 4, ELITE, None, AIRBORNE, [(2, 'L119', None), (1, 'L119', 'NLAW'), (1, 'L129', None)]),
    'EU UK Paras': (S91, 'Parachute Regiment', 64, 70, 8, SHOCK, 'smoke4', AIRBORNE, [(2, 'L85', 'L123'), (2, 'L85', 'NLAW'), (1, 'L85', None), (1, 'EVOLYS', None), (2, 'L129', None)]),
    # ---- Italy: Brigata Bersaglieri "Garibaldi"
    'EU IT Bersaglieri': (S90, 'Bersaglieri', 57, 45, 8, LINE, 'bersaglieri', ESTONIA, [(1, 'ARX', 'GLX'), (1, 'ARX', 'PZF3'), (2, 'ARX', None), (2, 'MG4259', None), (2, 'ARX200', None)]),   # Osama 29 Dec 2026 02:29-02:35: eight men, one more MG 42/59, two ARX200 for the Minimi, 6 PzF 3 rounds
    'EU IT Bersaglieri Assalto': (S90, "Bersaglieri d'assalto", 57, 70, 4, SHOCK, 'bersaglieri', ESTONIA, [(2, 'ARX', 'GLX'), (1, 'ARX', 'PZF3'), (2, 'MINIPARA', None), (3, 'BENELLI', None)]),   # Osama 29 Dec 2026 02:30: "8 man lose the ARX 200 but gain 2 minimi para (suppressed version)"
    'EU IT Guastatori': (S90, 'Guastatori', 146, 60, 4, ELITE, 'smoke4', ESTONIA, [(1, 'ARX', 'PZF3'), (4, 'ARX', None), (2, 'ARX', 'T148'), (1, 'MG4259', None)]),   # eight men, one more rifle (Osama 29 Dec 2026 02:34)
    'EU IT Lagunari': (S90, 'Lagunari', 57, 60, 3, SHOCK, None, ESTONIA, [(2, 'ARX', 'GLX'), (1, 'ARX', 'PZF3'), (2, 'ARX', None), (1, 'ARX200', None), (2, 'MG4259', None)]),
    'EU IT Folgore': (S90, 'Squadra Folgore', 57, 55, 4, LINE, None, ESTONIA, [(2, 'ARX', None), (2, 'ARX', 'FOLGORE')]),
    'EU IT Recupero': (S90, 'Squadra recupero', 57, 60, 3, LINE, 'recupero', ESTONIA, [(4, 'ARX', None), (4, 'MG4259', None)]),   # Osama 29 Dec 2026 02:33: eight men, four MG 42/59, four ARX160
    'EU IT Stinger': (S90, 'Squadra Stinger', 69, 50, 6, LINE, None, ESTONIA, [(2, 'ARX', None), (2, 'ARX', 'STINGER')]),
    'EU IT Esploratori': (S90, 'Esploratori', 726, 35, 8, LINE, 'bersaglieri', ESTONIA, [(1, 'ARX', 'PZF3'), (1, 'ARX', None), (1, 'ARX', 'GLX')]),
    'EU IT Acquisitori': (S90, 'Acquisitori 185° RRAO', 350, 90, 2, ELITE, 'rrao', ESTONIA, [(1, 'ARX', 'HERO30'), (1, 'ARX', None), (1, 'ARX200', None), (1, 'MINIPARA', None)]),
    'EU IT Tiratori scelti': (S90, 'Tiratori scelti', 278, 75, 4, LINE, None, BSNIPER, [(1, 'ARX200', None), (1, 'TRG42', None), (1, 'M107', None)]),
    # ---- Netherlands / Germany: Korps Mariniers and Seebataillon (spec 92). Last in the list, so that no unit number of an older squad moves.
    # Dutch squads: elite, on the T3 rounds. One Carl Gustaf M4 a squad (a reusable launcher), Spike SR as the throw-away missile.
    'EU NL Mariniers': (S92, 'Mariniers', 64, 95, 4, ELITE, 'smoke4', FRECON, [(1, 'HK416A5', 'CG4'), (2, 'HK416A5', 'SPIKESR'), (2, 'HK416A5', None), (1, 'MINIPARA', None), (1, 'FNMAG', None)]),
    'EU NL MARSOF': (S92, 'NLMARSOF', 150, 120, 2, ELITE, 'smoke4', DELTA, [(1, 'HK416A5', 'CG4'), (1, 'HK416A5', 'SPIKESR'), (3, 'HK416A5', None), (1, 'MINIPARA', None), (1, 'AXMC', None)]),
    'EU NL Verkenners': (S92, 'Verkenners', 350, 65, 4, ELITE, None, FRECON, [(2, 'HK416A5', None), (1, 'HK416A5', 'SPIKESR'), (1, 'MINIPARA', None)]),
    'EU NL Scherpschutters': (S92, 'Scherpschutters', 76, 90, 2, ELITE, None, RSNIPER, [(1, 'HK416A5', None), (1, 'AXMC', None), (1, 'M107', None)]),
    'EU NL Spike': (S92, 'Antitankgroep Spike LR2', 438, 100, 4, ELITE, None, FRECON, [(3, 'HK416A5', None), (1, 'HK416A5', 'SPIKELR2')]),
    'EU NL Stinger': (S92, 'Stingergroep', 69, 70, 6, ELITE, None, FRECON, [(2, 'HK416A5', None), (2, 'HK416A5', 'STINGER')]),
    # German Navy: the Seebataillon's squads are line infantry with the army's guns (G95A1, the line rifle; MG4A3); the Kampfschwimmer are the elite team.
    'EU DE Kuesteneinsatz': (S92, 'Küsteneinsatzkräfte', 57, 55, 8, LINE, None, VILKAS, [(1, 'G95', 'AG36'), (1, 'G95', 'PZF3'), (2, 'G95', 'RGW90'), (2, 'G95', None), (2, 'MG4A3', None)]),
    'EU DE Bordeinsatz': (S92, 'Bordeinsatzkräfte', 146, 50, 4, LINE, 'smoke4', VILKAS, [(4, 'G95', 'RGW90'), (1, 'G95', 'AG36'), (1, 'MG4A3', None)]),
    'EU DE Kampfschwimmer': (S92, 'Kampfschwimmer', 336, 100, 2, ELITE, None, GBERET, [(1, 'G95KSM', 'ENFORCER'), (1, 'G95KSM', 'RGW90'), (1, 'G95KSM', None), (1, 'MG4KSK', None)]),
    'EU DE Marinescharfschuetzen': (S92, 'Scharfschützen Seebataillon', 278, 75, 3, LINE, None, BSNIPER, [(1, 'G28', None), (1, 'G22', None), (1, 'G82', None)]),
    # ---- Osama 29 Dec 2026 02:2x-02:4x: the Iron Division "needs better infantry ... 1 or 2 more infantry units that are elite units even", "netherlands needs a CQC SOF team",
    # "YOU create those squads"; 03:21 on Virgil's plan: "Scots Guards sounds good lets add that one", "NLMARSOF M-Squadron are good add those". Last in the list, so that no unit number moves.
    # Scots Guards: a real armoured infantry battalion on Warrior (1st Battalion), seven men so that they fit it. Elite armour and machine guns. Osama 29 Dec 2026 13:3x: "scotsguard get L403A1 rifles":
    # the four L85A3 are L403A1 (the elite round, 500 m on the card as on every L403A1); the grenade launcher stays on the first. 13:51: "scots guard give them Carl Gustavs with 6 ammo tandem":
    # one rifleman carries the Carl Gustaf M4 with six tandem rounds in place of his NLAW, as in the Paras and the Mariniers.
    # 30 Dec 2026 02:48: "scotsguard remove lnaw": the two men with the NLAW carry the L403A1 alone. The Carl Gustaf stays; 80 points and 4 cards as before.
    'EU UK Scots Guards': (S80, 'Scots Guards', 57, 80, 4, ELITE, None, ARMY, [(1, 'KS1', 'L123'), (1, 'KS1', 'CG4'), (2, 'KS1', None), (2, 'L7', None), (1, 'L129', None)]),
    # M-Squadron: NLMARSOF's counter-terror squadron, the close-quarter team of the marine spec. Shotguns, P90 and MCX at 100 to 400 m on the card, one flashbang, no anti-tank weapon.
    'EU NL M-Squadron': (S92, 'NLMARSOF M-Squadron', 150, 80, 2, ELITE, 'smoke4', DELTA, [(2, 'M590', None), (2, 'P90', None), (2, 'MCX', None), (1, 'MCX', 'FLASH'), (1, 'MINIPARA', None)]),
    # Osama 30 Dec 2026 01:0x: "Italy gets a Spike LR2 that has the atgms as normal but also has an HE round 4 man team", "4 ATGM 4 Multipurpose (HE)": the second round comes in osama_spike_it_1230.py.
    # A line team as the Italian Stinger team and the MELLS-Trupp (75 points with the anti-tank missile alone).
    'EU IT Spike': (S90, 'Squadra Spike LR2', 438, 80, 4, LINE, None, ESTONIA, [(3, 'ARX', None), (1, 'ARX', 'SPIKELR2')]),
}
NLDE = tuple(n for n, c in CARDS.items() if c[0] == S92)
# Stat tier of a round, by its parent row: rifles, light machine guns, machine guns, shotguns. The 12-gauge has no T3 round, so T2 is also the elite one.
ROUND_TIER = {16: 1, 274: 1, 357: 2, 358: 3, 143: 2, 469: 3, 51: 1, 360: 2, 368: 3, 471: 3, 153: 1, 76: 2, 390: 3, 43: 1, 359: (2, 3)}
SQUAD_TIER = {LINE: 1, SHOCK: 2, ELITE: 3}
# Not lined up yet (waiting for Osama, 24 Dec 19:1x): the squad is of another tier than its country's regular squads and carries the same gun as they do.
# name: {gun: stat tier of the gun}. Two names for one gun, or the squad's tier, is his choice.
OPEN = {
    # Not open, but decided: Osama 29 Dec 2026 02:0x, "undo the changes to the mg3 for the panzergrens, just change their rifle so they're more shock level is all", "same with the panzergrens mg3".
    'EU DE Panzergrenadiere': {'MG3KWS': 1}, 'EU DE MG-Gruppe': {'MG3KWS': 1},   # shock squads since "infantry armor is all over the place" (02:43), their MG3 as he left it
    'EU UK Armoured Infantry': {'L7': 3}, 'EU UK FST': {'L7': 3}, 'EU UK Gurkhas': {'L85': 2}, 'EU UK Assault Pioneers': {'L85': 2},
    'EU IT Bersaglieri': {'MG4259': 2}, 'EU IT Bersaglieri Assalto': {'ARX': 1, 'MINIPARA': 3}, 'EU IT Lagunari': {'ARX': 1}, 'EU IT Guastatori': {'ARX': 1, 'MG4259': 2},
    'EU IT Acquisitori': {'ARX': 1}, 'EU IT Recupero': {'MG4259': 2},
    'EU NL M-Squadron': {'M590': 1},    # the base game's M590A1 fires the T1 slug; the squad's real shotgun is the Mossberg 590
}
# No unit has a card in two specs, except a supply truck (Osama 25 Dec 2026 18:56: "we have so many shared units between SAS And the UK Mech spec, we never share
# unless its a logistic truck"). Until then the Rangers, Gurkhas, Javelin and Starstreak detachments and the Fire Support Team had a second card in spec 91. Now: Rangers
# and Gurkhas belong to spec 91 alone (neither is part of the 3rd Division), the other three to spec 80 alone. ALSO stays as the mechanism and is empty.
ALSO = {}
AMPHIBIOUS = {'EU IT Lagunari': 191, 'EU UK SBS': 191, **{n: 191 for n in NLDE}}   # 'Infantry 18kmh Airdrop Amphibious'; every squad of the marine spec swims
FAST = ('EU IT Bersaglieri', 'EU IT Bersaglieri Assalto', 'EU IT Esploratori')   # 24 instead of 18
# Osama 29 Dec 2026 02:42: "please make sure all the recon infantry optics and stealth match the US/Russia format", 02:43 "armor too...infantry armor is all over the place". What the 27 recon and
# 60 other squads of the two base-game countries have (scratch count, Virgil): every recon squad Very Good Optics (1950), none more; stealth 3 for sniper teams and for special forces of four men,
# 2.5 for all other recon squads; armour 6 line, 8 shock (marines, airborne, Rangers) and at most 8 for missile teams, 10 special forces and assault engineers. The check 'recon format' below holds it.
OPTICS = {}   # until then 'Exceptional Optics' (2500) for ALADIN-Trupp, SRR and Verkenners
ARMOUR = {'EU DE Panzerpioniere': 10, 'EU UK Gurkhas': 8, 'EU NL Mariniers': 8, 'EU NL Scherpschutters': 8, 'EU NL Spike': 8, 'EU NL Stinger': 8, 'EU UK SAS Fire Team': 8}   # where it is not the tier of the squad's guns
STEALTH = {'EU UK Rangers': 0.4, 'EU UK Sniper Pair': 0.333, 'EU UK SAS Sabre': 0.4, 'EU UK SAS Fire Team': 0.4,
           'EU UK SAS Snipers': 0.333, 'EU IT Acquisitori': 0.333, 'EU UK SRR': 0.333, 'EU UK SFSG': 0.4, 'EU UK Pathfinders': 0.333,
           'EU NL MARSOF': 0.4, 'EU NL Verkenners': 0.333, 'EU NL Scherpschutters': 0.333, 'EU DE Kampfschwimmer': 0.333}   # 1 / card value; 0.333 = 3, the highest there is (unit_standards.max_stealth)
ABILITY = {'smoke4': 81}
TRANSPORTS = {S24: FR_T, S25: DE_T, S80: UK_T, S90: IT_T, S91: SAS_T, S92: ()}
RIDES_LATER = {S92}   # its vehicles are made after the squads; nlde_marines_1227 gives every squad its rides and checks that each has one
SPEC_NAMES = {S24: ('2e Brigade Blindée (Preview)', 'France (Preview)'), S25: ('Panzerbrigade 45 "Litauen" (Preview)', 'Germany (Preview)'),
              S80: ('The Iron Division (Preview)', 'United Kingdom (Preview)')}


def apply(t, g, ok, rec, dev):
    U, W, A, S, SA, AB, AR = (t[k] for k in ('Units', 'WeaponsJson', 'AmmunitionsJson', 'SpecializationsJson', 'SpecializationAvailabilitiesJson', 'AbilitiesJson', 'ArmorsJson'))

    def rows(tab, **kw):
        return sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])

    # ---- Italy
    ok(ITALY not in S and S[80]['CountryId'] == EURO, 'spec 90 free; UK spec 80 under Eurocorp')
    g.put('SpecializationsJson', ITALY, {**{k: v for k, v in S[80].items() if k != 'Id'}, 'Name': 'EU Italy Preview', 'UIName': 'Italy: Bersaglieri "Garibaldi" (Preview)',
          'Icon': 'FA_ITALY', 'ShowInHangar': bool(dev), 'UIDescription': 'PREVIEW. Italian infantry; stats, weapon models and prices are a first proposal.'})
    ok(S92 not in S, 'spec 92 free')
    g.put('SpecializationsJson', S92, {**{k: v for k, v in S[80].items() if k != 'Id'}, 'Name': 'EU Netherlands Germany Marines Preview', 'UIName': 'Netherlands / Germany: Korps Mariniers and Seebataillon (Preview)',
          'Icon': 'FA_NLDE', 'ShowInHangar': bool(dev), 'UIDescription': 'PREVIEW. Dutch marines and the German Navy\'s infantry with the vehicles and weapons both countries field now or have on order; stats, models and prices are a first proposal.'})
    ok(S91 not in S, 'spec 91 free')
    g.put('SpecializationsJson', S91, {**{k: v for k, v in S[80].items() if k != 'Id'}, 'Name': 'EU United Kingdom SAS Preview', 'UIName': 'United Kingdom: Special Air Service (Preview)', 'Icon': 'FA_UK_SAS',
          'ShowInHangar': bool(dev), 'UIDescription': 'PREVIEW. Special forces and airborne infantry with the United Kingdom\'s newest and planned weapons; stats, models and prices are a first proposal.'})
    if dev:
        for sid, (new, old) in SPEC_NAMES.items():
            ok(S[sid]['UIName'] == old, ('spec name before', sid, S[sid]['UIName']))
            g.put('SpecializationsJson', sid, {'UIName': f'{old[:-10]}: {new}'})

    # ---- weapons and rounds
    wid, rounds, names = {}, {}, {w['HUDName'] for w in W.values() if w}

    def make(key, parent, hud, fields, ammo):
        ok(parent in W and hud not in names - {'SCAR-H PR'}, ('new weapon name', key, hud))
        if key in ICON:
            fields = {**fields, 'HUDIcon': f'FA_PLA_WP_EU_{key}'}
            ok(all((ICONS / f'FA_PLA_WP_EU_{key}{x}.png').is_file() for x in ('', '_OUTLINE')), (key, 'weapon picture'))
        wid[key] = g.add('WeaponsJson', W[parent], {'Name': f'EU {hud}', 'HUDName': hud, **fields})
        rounds[key] = []
        for aid, af in ammo:
            ok(aid in A, ('parent round', key, aid))
            rounds[key].append(aid if af is None else g.add('AmmunitionsJson', A[aid], {'Name': f"EU {af['HUDName']}", **af}))
    for key, spec in WEAPONS.items(): make(key, *spec)
    # Osama 26 Dec 2026 17:58, on the Squadra Folgore: "there's no HE munitions?". The game's own crewed recoilless guns carry an anti-tank and a high explosive round
    # (SPG-9: PG-9V and OG-9V; the PF-98 team); the real gun is described with a HEAT or an HE warhead (it.wikipedia, Breda Folgore; the English page names only
    # HEAT). The OG-9V row at the Folgore's range and speed. Added after every other round, so that no id of an older row moves.
    ok(A[525]['HUDName'] == 'OG-9V' and A[525]['HealthAOERadius'] == 7.0, 'OG-9V row')
    rounds['FOLGORE'].append(g.add('AmmunitionsJson', A[525], {'Name': 'EU 80mm HE', 'HUDName': '80mm HE', 'GroundRange': 450.0, 'MuzzleVelocity': 450.0}))
    for key, spec in WEAPONS_1227.items(): make(key, *spec)
    # The LGI's direct fire: the 40 mm grenade of the M320 (the LGI's parent weapon) with the 51 mm shell's own damage, blast and range. Not against vehicles (as the HE of the PF-98
    # team), so that the shells are not spent on tanks. "[shares N]" in the internal name: SharedAmmo.cs makes one pool of the two rounds. Supply cost 0: the game's supply
    # skips the round, the truck fills the mortar round and the pool follows; otherwise one shell would be paid twice.
    he, m320 = rounds['LGI'][0], A[29]
    ok(m320['TrajectoryType'] == 10 and m320['TargetType'] == 39 and A[he]['TrajectoryType'] == 30, 'M320 round, LGI mortar round')
    rounds['LGI'].insert(1, g.add('AmmunitionsJson', m320, {'Name': f'EU 51mm HE direct [shares {he}]', 'HUDName': '51mm HE direct', 'TargetType': 35, 'SupplyCost': 0.0, 'ResupplyTime': 0.0,
        **{k: A[he][k] for k in ('Damage', 'StressDamage', 'HealthAOERadius', 'StressAOERadius', 'PenetrationAtMinRange', 'PenetrationAtGroundRange', 'IgnoreCover', 'GroundRange', 'HUDIcon', 'ModelFileName', 'AudioPreset', 'FXPreset')}}))
    for key, spec in {**WEAPONS_1229, **WEAPONS_1230}.items(): make(key, *spec)
    ok(all({k: v for k, v in W[wid[k]].items() if k not in ('Id', 'Name', 'HUDName', 'HUDIcon')} == {k: v for k, v in W[p].items() if k not in ('Id', 'Name', 'HUDName', 'HUDIcon')} for k, p in (('MCX', 754), ('P90', 508))), 'SIG MCX and FN P90: every number of the HK 416A5 and the MP5SD6')
    for key, (w, hud, aid) in REUSE.items():
        ok(W[w]['HUDName'] == hud and aid in A, ('reused weapon', key, W[w]['HUDName']))
        wid[key], rounds[key] = w, [aid]
    ok(set(QTY) == set(wid), ('every weapon has a quantity', set(QTY) ^ set(wid)))

    # ---- Bersaglieri sprint: 20 s, 20 s cooldown
    ok((AB[11]['IsInfantrySprint'], AB[11]['SprintDuration'], AB[11]['SprintCooldown'], AB[11]['SmokeAmmunitionQuantity']) == (True, 10.0, 30.0, 1), 'Sprint Smoke row')
    ability = {**ABILITY, 'bersaglieri': g.add('AbilitiesJson', AB[11], {'Name': 'Sprint Smoke Bersaglieri', 'SprintDuration': 20.0, 'SprintCooldown': 20.0})}
    # Repair team: heals men, repairs and rearms vehicles within 50 raw (SupplyTargetsMask is the unit Type mask: infantry 2 + vehicles 4), sprint and one smoke kept.
    ok(AB[109]['IsResupplyAbility'] and AB[109]['SupplyTargetsMask'] == 2, 'Supply Light row')
    supply = {k: AB[109][k] for k in ('IsResupplyAbility', 'ResupplyIconType', 'ResupplyRadius', 'CanHeal', 'CanResupply', 'CanSelfSupply', 'SupplyPointCost')}
    ability['recupero'] = g.add('AbilitiesJson', AB[11], {'Name': 'Sprint Smoke Repair team', **supply, 'CanRepair': True, 'CanWorkOnMove': False, 'ResupplyPoints': 1000, 'SupplyTargetsMask': 6})
    # the 1,800 laser: an existing row has these values since the China work (Lateralus 19 Nov 2026: "only create new rows when we ask for a unique combination of abilities")
    rrao = {**AB[28], 'LaserMaxRange': 1800.0}; plain = lambda r: {k: v for k, v in r.items() if k not in ('Id', 'Name')}
    same = [i for i, r in AB.items() if plain(r) == plain(rrao)]
    ability['rrao'] = same[0] if same else g.add('AbilitiesJson', AB[28], {'Name': 'Sprint Smoke Laser RRAO', 'LaserMaxRange': 1800.0})
    M = t['MobilityJson']
    ok(M[11]['MaxCrossCountrySpeed'] == 18.0, 'infantry speed row')
    fast = g.add('MobilityJson', M[11], {'Name': 'Infantry 24kmh Bersaglieri', 'MaxCrossCountrySpeed': 24.0, 'MaxSpeedRoad': 24.0})
    ok(t['SensorsJson'][5]['Name'] == 'Exceptional Optics', 'exceptional optics')   # 2500 after the optics tiers later in the batch
    ok(AB[81]['SmokeAmmunitionQuantity'] == 4 and AB[81]['IsInfantrySprint'], 'four smokes')

    def armour(men, tier):
        found = sorted(i for i, a in AR.items() if a and str(a.get('Name')).startswith('Armor Infantry') and a['ArmorValue'] == tier and a['MaxHealthPoints'] == men * HP_PER_MAN)
        ok(found, ('infantry armour row', men, tier))
        return found[0]

    # ---- cards
    byname = {u['Name']: i for i, u in U.items() if u}
    tpl = next(r for r in SA.values() if r and r['UnitId'] == 57 and r['SpecializationId'] == 4)
    ta = rows('TransportAvailabilitiesJson')[0]
    out = {}
    for name, (spec, hud, parent, cost, cards, tier, abil, body, squad) in CARDS.items():
        ok(name not in byname and U[parent]['Type'] == 2, (name, 'free; infantry parent'))
        d = dict(U[parent]); d.pop('Id')
        icon = 'FA_PLA_INF_' + name.replace(' ', '_').replace('-', '_')   # the FA_PLA_ prefix is what ChinaUi.cs loads
        ok(all((ICONS / f'{icon}{x}.png').is_file() for x in ('', '_OUTLINE')), (name, 'patch icon'))
        d.update({'Name': name, 'HUDName': hud, 'ThumbnailFileName': icon, 'Cost': cost, 'OriginalCost': 0, 'Description': None, 'OriginalName': None, 'DisplayInArmory': True, 'IsUnitModification': False, 'CountryId': EURO, 'ContentMembership': -1,
                  **({'Stealth': STEALTH[name], 'CurrentStealth': STEALTH[name]} if name in STEALTH else {})})
        uid = g.add('Units', d)
        men = sum(n for n, _, _ in squad)
        g.add('UnitArmorsJson', rows('UnitArmorsJson', UnitId=parent)[0], {'UnitId': uid, 'ArmorId': armour(men, ARMOUR.get(name, tier))})
        g.add('UnitPropulsionsJson', rows('UnitPropulsionsJson', UnitId=parent)[0], {'UnitId': uid, **({'MobilityId': AMPHIBIOUS[name]} if name in AMPHIBIOUS else {'MobilityId': fast} if name in FAST else {})})
        for r in rows('SensorUnitsJson', UnitId=parent): g.add('SensorUnitsJson', r, {'UnitId': uid, **({'SensorId': OPTICS[name]} if name in OPTICS else {})})
        for r in rows('UnitAbilitiesJson', UnitId=parent)[:1]: g.add('UnitAbilitiesJson', r, {'UnitId': uid, **({'AbilityId': ability[abil]} if abil else {})})
        member, carried = rows('SquadMembersJson', UnitId=57)[0], collections.Counter()
        for n, prim, spec_w in squad:
            tripod = prim in ('GMW', 'MG3L')
            for _ in range(n):
                carried[prim] += 1
                if spec_w: carried[spec_w] += 1
                model = CREW if tripod else LAUNCH if spec_w in ('JAVELIN', 'JAVELINLW', 'HERO30') else 'US_Delta_Heavy' if spec_w == 'MARTLET' else body
                g.add('SquadMembersJson', member, {'UnitId': uid, 'ModelFileName': model, 'PrimaryWeaponId': wid[prim], 'SpecialWeaponId': wid[spec_w] if spec_w else 0,
                      'DeathPriority': min(KEY.get(prim, FIRST), KEY.get(spec_w, FIRST))})
        sw, wa = rows('SquadWeaponsJson', UnitId=57)[0], rows('WeaponAmmunitionsJson', UnitId=57)[0]
        for order, key in enumerate(carried):
            g.add('SquadWeaponsJson', sw, {'UnitId': uid, 'WeaponId': wid[key], 'Order': order})
            q = QTY_SQUAD.get((name, key), QTY[key])
            q = q if isinstance(q, tuple) else (q,) * len(rounds[key])
            for i, aid in enumerate(rounds[key]):
                g.add('WeaponAmmunitionsJson', wa, {'UnitId': uid, 'WeaponId': wid[key], 'AmmunitionId': aid, 'Order': i, 'Quantity': q[i]})
        card = g.add('SpecializationAvailabilitiesJson', tpl, {'UnitId': uid, 'SpecializationId': spec, 'MaxAvailabilityXp0': cards})
        rides = [n for n in TRANSPORTS[spec] if U[byname[n]]['InfantrySlots'] >= men]
        ok(rides or spec in RIDES_LATER, (name, men, 'at least one national transport seats the squad'))
        for n in rides: g.add('TransportAvailabilitiesJson', ta, {'SpecializationAvailabilityId': card, 'UnitId': byname[n]})
        ok(len(rows('SquadMembersJson', UnitId=uid)) == men and 2 <= men <= 9 and U[uid]['CategoryType'] == U[parent]['CategoryType'], (name, 'squad size'))
        for sid, also in ALSO.items():
            if name in also:
                c2 = g.add('SpecializationAvailabilitiesJson', tpl, {'UnitId': uid, 'SpecializationId': sid, 'MaxAvailabilityXp0': also[name]})
                r2 = [n for n in TRANSPORTS[sid] if U[byname[n]]['InfantrySlots'] >= men]
                ok(r2, (name, 'a ride in the second spec'))
                for n in r2: g.add('TransportAvailabilitiesJson', ta, {'SpecializationAvailabilityId': c2, 'UnitId': byname[n]})
        out[name] = {'unit': uid, 'spec': spec, 'hud': hud, 'cost': cost, 'cards': cards, 'men': men, 'armour': ARMOUR.get(name, tier), 'recon': U[uid]['CategoryType'] == 0,
                     'weapons': {W[wid[k]]['HUDName']: n for k, n in carried.items()}, 'transports': rides}
    huds = [v['hud'] for v in out.values()]
    ok(len(set(huds)) == len(huds), 'card names differ')
    for sid in (S24, S25, S80, S90):
        n = [v for v in out.values() if v['spec'] == sid]
        ok(sum(v['recon'] for v in n) >= 3 and len(n) >= (8 if sid == S80 else 9), ('three recon squads per country', sid, len(n)))   # the Iron Division has eight since the Rangers and Gurkhas are spec 91's alone (25 Dec 2026)
    for name, v in out.items():
        if not v['recon']: continue
        u = v['unit']; gun = lambda m: W[m['PrimaryWeaponId']]['Type'] in (3, 4)
        sniper = v['men'] <= 3 and any(gun(m) for m in rows('SquadMembersJson', UnitId=u)); special = v['men'] in (3, 4) and v['armour'] == ELITE
        ok([t['SensorsJson'][r['SensorId']]['Name'] for r in rows('SensorUnitsJson', UnitId=u)] == ['Very Good Optics'] and U[u]['Stealth'] == (0.333 if sniper or special else 0.4) and v['armour'] in (LINE, SHOCK, ELITE), ('recon format', name, U[u]['Stealth'], v['armour']))
    # The LGI is the only infantry weapon that fires in an arc (81 mm mortar trajectory); its smoke round smokes. The mortar round stays first: a fire mission reads the weapon's first round.
    ok([A[a]['TrajectoryType'] for a in rounds['LGI']] == [30, 10, 30] and A[rounds['LGI'][2]]['GenerateSmoke'], 'LGI rounds')
    ok(A[rounds['LGI'][1]]['Name'].endswith(f"[shares {rounds['LGI'][0]}]") and QTY['LGI'][0] == QTY['LGI'][1] and len({A[a]['GroundRange'] for a in rounds['LGI']}) == 1, 'LGI: one pool, one range')
    ok(A[rounds['NLAW'][0]]['TopArmorAttack'] and W[wid['NLAW']]['Type'] == 63, 'NLAW: top attack, disposable')
    ok(W[wid['PZF3']]['Type'] == 62 and all(sum(n for n, _, sp in c[8] if sp == 'PZF3') <= 1 for c in CARDS.values()), 'Panzerfaust 3: reusable, one launcher per squad')
    # Line, shock, elite: every tiered gun of a squad is of the squad's tier, except the pairs listed in OPEN (and nothing is listed there without need).
    source = {**{k: [a for a, _ in v[3]] for k, v in {**WEAPONS, **WEAPONS_1227, **WEAPONS_1229, **WEAPONS_1230}.items()}, **{k: [v[2]] for k, v in REUSE.items()}}
    gun_tier = {k: ROUND_TIER[a[0]] for k, a in source.items() if a[0] in ROUND_TIER}
    off = {}
    for name, c in CARDS.items():
        want = SQUAD_TIER[c[5]]
        bad = {k: gun_tier[k] for k in {p for _, p, _ in c[8]} if k in gun_tier and want not in (gun_tier[k] if isinstance(gun_tier[k], tuple) else (gun_tier[k],))}
        if bad: off[name] = bad
    ok(off == OPEN, ('line / shock / elite: gun tier against squad tier', {k: (off.get(k), OPEN.get(k)) for k in set(off) | set(OPEN) if off.get(k) != OPEN.get(k)}))
    kws, kr = W[wid['MG3KWS']], A[rounds['MG3KWS'][0]]
    per_min = lambda w: w['MagazineSize'] * 60 / (w['MagazineSize'] * w['TimeBetweenShotsInBurst'] + (w['MagazineSize'] / ((w['ShotsPerBurstMin'] + w['ShotsPerBurstMax']) / 2) - 1) * w['TimeBetweenBurstsMin'] + w['MagazineReloadTimeMin'])
    ok(abs(per_min(kws) * kr['Damage'] / (per_min(W[642]) * A[153]['Damage']) - 1) < 0.02 and per_min(kws) > 5 * per_min(W[642]), ('MG3 KWS: the damage per minute of the MG3, over five times the shots', per_min(kws) * kr['Damage'], per_min(W[642]) * A[153]['Damage']))
    # Hero-30 flies like the CH-901: Fire Position, and the custom laser lock needs the round in nlos.json laser_hold (nlos_cruise_1124.py).
    n = json.loads(nlos_cruise_1124.NLOS.read_text())
    want = sorted([*nlos_cruise_1124.ROUNDS, rounds['HERO30'][0]])
    if n['laser_hold'] != want:
        n['laser_hold'] = want
        nlos_cruise_1124.NLOS.write_text(json.dumps(n, indent=2, ensure_ascii=False) + '\n')
    rec['eurocorp_infantry'] = {'weapons': {k: wid[k] for k in (*WEAPONS, *WEAPONS_1227, *WEAPONS_1229, *WEAPONS_1230)}, 'rounds': {k: rounds[k] for k in (*WEAPONS, *WEAPONS_1227, *WEAPONS_1229, *WEAPONS_1230)}, 'cards': out, 'tier_open': OPEN}
    return {'cards': len(out), 'weapons': len(WEAPONS) + len(WEAPONS_1227) + len(WEAPONS_1229) + len(WEAPONS_1230), 'per_spec': dict(collections.Counter(v['spec'] for v in out.values()))}
