"""European ground vehicles: their own weapons and rounds, and the tanks in tiers (Osama 29 Dec 2026 02:09-02:2x PST, #virgil-fable):
"please go through all the european vehicles and make sure they have the right weapons and ammo. names should be consistent with vanilla naming";
"also why is every tank a super heavy tank? like 2A7 should be like a SEP and a 2a6 should be like a base M1A2 in approximate power level";
"Challenger 2 megatron should have 800 KE armor but 1075 HEAT armor, its apfsds is weak maybe 475-525 KE, 230 pts and it's a slower tank 60 forward 30 reverse",
then "challenger 2 TES Megatron should be 1150 heat front actually"; "Challenger 2 LEP should be 750 KE/ 1075 HEAT armor, 425-475 KE penetration, 195 pts";
"challenger 3 should be 850KE front 1150 HEAT armor, its cannon is 500-550 ke penetration".

Until now nearly every European vehicle card was a plain copy of an American (or Chinese) vehicle: a Leopard 2A6 with an M256, M829A4, M240, M2 and TUSK kits.
This module changes the cards in place (unit numbers, slots and the kept options keep their numbers). It runs in two steps: options() last in the 'euro' block,
before the option numbers are checked (option_ids.check); apply() at the very end of the batch, so that every copy carries the numbers its donor has after all
later sections (they tune rows by number: the JRVG-1's 76 mm gun and round, autocannon passes ...):
- A weapon the base game has under its real name is used as it is (L/55A1 120mm, MG3, L21A1 Rarden, Milan ER, Spike LR, GMG, L52 ...).
- Any other weapon or round is a copy of a row of the base game or the mod with its own name: every number is the donor's (Osama 28 Dec: no made-up stats).
  Numbers of our own are only the ones Osama named (the three Challengers).
- Names follow the base game: gun = designation + calibre ('M256 120mm' -> 'L30A1 120mm'), tank round = designation + kind ('M829A4 APFSDS' -> 'L27A1 APFSDS'),
  autocannon round = calibre + kind ('30x173mm API'), bullets by calibre ('7.62x51mm').
- Penetration ranges are read as the game stores a round: the first number at point-blank, the second at full range ("475-525" = 525 falling to 475, the M829A2's row).
- Where the one package left on a card had a price (8 Rapier on the launcher +40, the Fox's 30 mm +15, the Jackal's M2 +10), the card's price takes it and the package is free.
- Options of another army's vehicle leave the card (TUSK kits on a Leopard, a 30 mm Dragoon turret on a Fuchs, a minigun on a Jackal); their lines in
  mod/option-ids.json are marked 'gone: ' so that nothing takes their number.
Tank tiers (armour front KE / HEAT, price): Leopard 2A6 and 2A6MA2 = M1A2 (650 / 750, 160); Leopard 2A7 = the base game's own Leopard 2A7 (750 / 1100, 210,
L/55A1 with DM63A1); Leclerc Séries XXI = M1A2 SEP (750 / 950, 205); Leclerc XLR = M1A2 SEP v2 (750 / 950, 220); C1 Ariete = M1A2 (650 / 750, 160);
Challenger 2 TES Megatron 800 / 1150, 215 (230 until 29 Dec 13:48), 60 / 30 km/h (sides as the Abrams with TUSK II, which the TES kit is the British answer to: Virgil's pick);
Challenger 2 LEP 750 / 1075, 195, 60 / 30 km/h as well; Challenger 1 APFSDS 375-425; Challenger 3 850 / 1150 (price stays 280). Not here: KF51 Panther, KF41 Lynx and the German Leopard 2A8, which Osama set himself
the same night in Virgil's channel (osama_kf51_1229.py, osama_kf41_1229.py, osama_armour_1229.py).
Nothing here has been fired in a match."""
SLOTS = [f'Turret{i}Id' for i in range(21)]
ABIL = [f'Ability{i}Id' for i in range(1, 6)]
DEF, TROPHY = 'Custom_Option_Default', 'Custom_Option_Trophy_APS'
M2O, MK19O, M240O = 'Custom_Option_M2_HMG', 'Custom_Option_Mk19_AGL', 'Custom_Option_M240_machinegun'

# key: (donor weapon row, HUDName, fields of our own)
WEAP = {
    'L55': (719, 'L/55 120mm', {}),                 # Rh-120 L/55 of the 2A6; the base game's L/55A1 row (all 120 mm gun rows carry the same numbers)
    'CN120': (266, 'CN120-26 120mm', {'AutoLoaded': True}),
    'L30': (266, 'L30A1 120mm', {}),
    'L11': (42, 'L11A5 120mm', {}),
    'OTO120': (266, 'OTO Melara 120mm', {}),
    'L94': (27, 'L94A1', {}),                       # 7.62 mm chain gun, coaxial on Challenger 2 and Warrior
    'L37': (27, 'L37A2', {}),                       # the vehicle GPMG
    'L8': (27, 'L8A2', {}),
    'AANF1': (27, 'AANF1', {}),
    'L43': (27, 'L43A1', {}),
    'L3A4': (27, 'L3A4', {}),                       # the British .30 Browning of Saladin, Ferret and Centurion
    'L7': (27, 'L7A2 GPMG', {}),
    'L16': (217, 'L16A2 81mm', {}),                 # the 81 mm mortar; the base game's M252 is the L16A2 built under licence
    'L111': (18, 'L111A1 HMG', {}),                 # the British M2, on the remote stations of the Ajax v2, the Ares and the Bulldog v2 (uk_packs_1229.py)
    'RH202': (367, 'Rh 202 20mm', {}),              # no 20 mm ground autocannon in the game: the 25 mm Bushmaster's numbers
    'M811': (367, 'M811 25mm', {}),                 # the VBCI's gun fires the Bushmaster's 25x137 mm round
    'KBA': (367, 'KBA 25mm', {}),                   # Oerlikon KBA of the Freccia, 25x137 mm as well
    # 40 mm cased telescoped gun of Jaguar and Ajax. Osama 29 Dec 2026 13:17: "EBRC Jaguar should be the same gun as the Chinese Type 100 CSV": the CSV's 40 mm CT row and its two
    # rounds in every number (magazine 80, 100 and 234 rounds as on the CSV and the KF41). Until then the 35 mm Bushmaster III's numbers. The Ajax fires the same gun under the same
    # name, so it follows (Virgil's decision: one gun name, one set of numbers). The picture of the gun stays.
    # Osama 1 Jan 2027 02:57: "EBRC should perform like the CV90's 35mm but slightly better stat wise, the penetration should be almost like the russian 57mm. these 40mm CTA should be very deadly" (Virgil V887, whose numbers these are): it fires as the
    # Bushmaster III (702) in every time and the magazine; the rounds below stand on the game's own line by calibre. The Chinese and the Wotan rows keep theirs
    'CT40': (2019882, 'CT40 40mm', {'HUDIcon': 'VEH_BUSHMASTER3', 'TimeBetweenShotsInBurst': 0.6, 'TimeBetweenBurstsMin': 1.0, 'TimeBetweenBurstsMax': 2.0, 'MagazineSize': 105, 'MagazineReloadTimeMin': 0.0, 'MagazineReloadTimeMax': 0.0}),
    'AKERON': (714, 'Akeron MP', {}),               # the Vilkas's twin launcher with the round of the French Akeron team
    'HOT': (25, 'HOT 3', {}),
    'MILAN': (770, 'Milan', {}),                    # the base game's Milan ER launcher and round under the older missile's name
    'SWINGFIRE': (25, 'Swingfire', {}),
    'RAPIER': (16, 'Rapier', {}),
    'KDA': (261, '2x KDA 35mm', {}),                # the Gepard stands on the M163: the Vulcan's numbers
    'VT1': (772, 'Crotale NG', {'MagazineSize': 8}),   # radar-guided as the real one: the NASAMS's AMRAAM launcher row, which the card had as its default
    'F2_105': (2009665, 'F2 105mm', {}),
    'OTO105': (2009665, 'OTO Melara 105mm', {}),
    'OTO76': (2009947, '76/62 Super Rapido', {}),
    'L23': (321, 'L23A1 76mm', {}),                 # the game's one 76 mm gun (PT-76)
    'L5': (321, 'L5A1 76mm', {}),
    'L9': (649, 'L9A1 165mm', {}),                  # the M135 is the American copy of this gun
    'FH77': (344, 'FH77 BW L52', {}),
    'CAESAR': (646, 'CAESAR 155mm', {}),            # 155 mm L/52: the PzH 2000's gun row
    **{f'2R2M_{i}': (i, '2R2M', {}) for i in (5, 564, 565, 566)},   # the mortar carrier's four loadout rows (a fifth, 567, is on no option and has no rounds: left alone, weapon_coverage_check)
}
# key: (donor round, HUDName, fields of our own)
AMMO = {
    'DM53': (256, 'DM53 APFSDS', {}),               # the M1A2's M829A1: 500 falling to 450
    'OFL_F1': (255, 'OFL 120 F1 APFSDS', {}),       # the SEP's M829A2: 525 / 475
    'SHARD': (254, 'SHARD APFSDS', {}),             # the SEP v2's M829A3: 550 / 500
    'OECC': (252, 'OECC 120 F1 HEAT', {}),
    'OE120': (540, 'OE 120 F1 HE', {}),
    'L27A1': (255, 'L27A1 APFSDS', {}),             # CHARM 3. Osama: "475-525" = the M829A2's row
    'L26A1': (255, 'L26A1 APFSDS', {'PenetrationAtMinRange': 475.0, 'PenetrationAtGroundRange': 425.0}),   # CHARM 1 on the LEP card. Osama: "425-475"
    'L23A1': (257, 'L23A1 APFSDS', {'PenetrationAtMinRange': 425.0, 'PenetrationAtGroundRange': 375.0}),   # Challenger 1. Osama 29 Dec 2026 13:47: "challenger 1 mk3 APFSDS is 375-425" (it had the M1A1HC round's 450-500)
    'L31': (171, 'L31A7 HESH', {'HUDIcon': 'AMMO_US_TANK_120_HE'}),   # the game's one modern HESH row (105 mm M393A1)
    'CL3143': (256, 'CL3143 APFSDS', {}),
    'CL3105': (253, 'CL3105 HEAT', {}),
    '20AP': (25, '20x139mm APDS-T', {}), '20HE': (26, '20x139mm HEIT', {}),
    '40AP': (2019883, '40x255mm APFSDS-T', {'Damage': 2.0, 'PenetrationAtGroundRange': 115.0}), '40HE': (2019884, '40x255mm GPR-AB-T', {'Damage': 4.0, 'PenetrationAtMinRange': 40.0, 'PenetrationAtGroundRange': 40.0}),   # the Type 100 CSV's two rounds, stronger since V887 (see CT40); the 57 mm has 120 far out
    'HOT3': (5, 'HOT 3', {}), 'HOT2MP': (2000185, 'HOT 2MP', {}),
    'MILAN2': (2000181, 'Milan 2', {}),
    'SWING_R': (5, 'Swingfire', {}),
    'RAPIER_R': (18, 'Rapier Mk2', {}),
    '35AA': (62, '35x228mm', {}),
    'VT1_R': (464, 'VT-1', {}),
    'OFL105': (2009669, 'OFL 105 F3 APFSDS', {}), 'OE105': (2009671, 'OE 105 F3 HE', {}),
    '105AP': (2009669, '105mm APFSDS', {}), '105HE': (2009671, '105mm HE', {}),
    '76PF': (2009953, '76mm HE-PF', {}),
    # Osama 1 Jan 2027 02:48: "Otomatic gets a sabot dart", 02:49 "maybe 300mm ke penetration?" (Virgil V882): the 57 mm AP of the Derivatsiya, the base game's AA gun with two rounds. 300 is his; 200 far out the donor's ratio; reach, supply as the HE
    # round beside it, as the donor does; damage 8.0 and picture as our other 76 mm sabot (the M41D's, between 2.9 of 57 mm and 8.5 of 100 mm). Another name than that one, because the numbers differ
    '76AP': (266, '76/62 APFSDS', {'PenetrationAtMinRange': 300.0, 'PenetrationAtGroundRange': 200.0, 'GroundRange': 700.0, 'Damage': 8.0, 'SupplyCost': 20.0, 'ResupplyTime': 6.0, 'HUDIcon': 'AMMO_US_TANK_120_AP'}),
    '76HESH': (223, '76mm HESH', {}),
    '30CAL': (27, '7.62x63mm', {}),
}
MG3, MG4259, FNMAG, M2 = 708, 3300002, 3100050, 18
MK30, MG5, GMW, GMG, RARDEN, SPIKE, L52 = 3100047, 3100048, 3100049, 734, 715, 714, 646   # rows the game or the mod has under the right name
AKERON_R = 3200009   # the Akeron MP round of the French team
LEO_TRACKS = (70.0, 55.0, 30.0)   # the base game's 'Tracks Leo2A7'
TANK = {'keep': {'Armory M1A2C': (DEF,)}, 'drop': ('CupolaTurret M1A2C M240',)}   # one armour package; the loader's gun leaves (as on the M1E3), the commander's station carries the roof gun
# Name: what changes. swap {weapon on the card: weapon in its place (number, WEAP key, None = taken off)}; ammo {weapon: [(round, quantity)]} (none = the rounds of the swapped weapon);
# keep {part of a slot's name: options that stay, first = default}; drop = turrets that leave; armor / speed (road, cross-country, reverse; None = as the card has it) / sensor / cost = own values.
UNITS = {
    'DE Leopard 2A6': {**TANK, 'cost': 160, 'armor': {'KinArmorFront': 650, 'HeatArmorFront': 750}, 'sensor': 23, 'speed': LEO_TRACKS,
                       'swap': {266: 'L55', 27: MG3, 18: MG3}, 'ammo': {'L55': [('DM53', 18), (577, 24)], MG3: [(27, 475)]}},
    'NL Leopard 2A6MA2': {**TANK, 'cost': 160, 'armor': {'KinArmorFront': 650, 'HeatArmorFront': 750}, 'sensor': 23, 'speed': LEO_TRACKS,
                          'swap': {266: 'L55', 27: MG3, 18: MG3}, 'ammo': {'L55': [('DM53', 18), (577, 24)], MG3: [(27, 475)]}},
    'DE Leopard 2A7': {**TANK, 'cost': 210, 'armor': {'KinArmorFront': 750, 'HeatArmorFront': 1100, 'HeatArmorTop': 60}, 'sensor': 23, 'speed': LEO_TRACKS,
                       'swap': {266: 719, 27: MG3, 18: MG3}, 'ammo': {719: [(575, 18), (577, 16), (576, 8)], MG3: [(27, 475)]}},
    'FR Leclerc XLR': {**TANK, 'cost': 205, 'armor': {'KinArmorFront': 750, 'HeatArmorFront': 950}, 'sensor': 23,
                       'swap': {266: 'CN120', 27: M2, 18: 'AANF1'}, 'ammo': {'CN120': [('OFL_F1', 22), ('OECC', 12), ('OE120', 6)], M2: [(19, 200)], 'AANF1': [(27, 1140)]}},
    'FR Leclerc XLR v3': {**TANK, 'cost': 220, 'armor': {'KinArmorFront': 750, 'HeatArmorFront': 950}, 'sensor': 23,
                          'swap': {266: 'CN120', 27: M2, 18: FNMAG}, 'ammo': {'CN120': [('SHARD', 22), ('OECC', 12), ('OE120', 6)], M2: [(19, 200)], FNMAG: [(27, 1140)]}},
    # Osama 29 Dec 2026 13:48: "all challenger 2 tanks are 60 forward 30 reverse speed, challenger 2 TES is 210 pts", "sorry the TES is 215 pts" (it was 230; the LEP had the M1A2's 70 / 35)
    'UK Challenger 2': {**TANK, 'cost': 215, 'armor': {'KinArmorFront': 800, 'HeatArmorFront': 1150, 'KinArmorSides': 180, 'HeatArmorSides': 500}, 'speed': (60.0, 45.0, 30.0),
                        'swap': {266: 'L30', 27: 'L94', 18: 'L37'}, 'ammo': {'L30': [('L27A1', 25), ('L31', 24)], 'L94': [(27, 1140)], 'L37': [(27, 1140)]}},
    'UK Challenger 2 v2': {**TANK, 'cost': 195, 'armor': {'KinArmorFront': 750, 'HeatArmorFront': 1075}, 'speed': (60.0, 45.0, 30.0),
                           'swap': {266: 'L30', 27: 'L94', 18: 'L37'}, 'ammo': {'L30': [('L26A1', 25), ('L31', 24)], 'L94': [(27, 1140)], 'L37': [(27, 1140)]}},
    'TEST UK Challenger 3': {'keep': {'Armory M1A2C': (DEF, TROPHY)}, 'drop': TANK['drop'], 'armor': {'KinArmorFront': 850, 'HeatArmorFront': 1150}, 'speed': (60.0, 45.0, 30.0),   # Osama 1 Jan 2027 02:39: "challenger 3 should be same speed as the other challengers" (V875)
                             'swap': {266: 719, 27: 'L94', 18: 'L37'}, 'ammo': {719: [(575, 16), (576, 15)], 'L94': [(27, 1140)], 'L37': [(27, 1140)]}},
    'IT Ariete': {**TANK, 'cost': 160, 'armor': {'KinArmorFront': 650, 'HeatArmorFront': 750}, 'sensor': 23,
                  'swap': {266: 'OTO120', 27: MG4259, 18: MG4259}, 'ammo': {'OTO120': [('CL3143', 21), ('CL3105', 21)], MG4259: [(27, 1140)]}},
    'TEST UK Challenger 1': {'keep': {'Armor M1A1HC': (DEF,), 'Ability M1A1HC': ('Custom_Option_None',)}, 'drop': ('CupolaTurret M1A1HC MMG',), 'armor': {},
                             'swap': {42: 'L11', 27: 'L8', 18: 'L37'}, 'ammo': {'L11': [('L23A1', 32), ('L31', 32)], 'L8': [(27, 1140)], 'L37': [(27, 1140)]}},
    # --- Germany
    'DE Puma': {'swap': {13: MK30, 27: MG5, 25: SPIKE}, 'ammo': {MK30: [(22, 100), (53, 300)], MG5: [(27, 400)], SPIKE: [(2000177, 2)]}},
    'DE Marder 1A3': {'swap': {367: 'RH202', 27: MG3, 25: 'MILAN'}, 'ammo': {'RH202': [('20AP', 105), ('20HE', 345)], MG3: [(27, 400)], 'MILAN': [('MILAN2', 4)]}},
    'DE TPz Fuchs': {'keep': {'Weapons Stryker ICV': (M2O, MK19O)}, 'swap': {21: GMW}, 'ammo': {GMW: [(279, 320)]}, 'optfields': {MK19O: {'UIName': 'GMW 40 mm'}}},
    'DE PzH 2000': {'drop': ('MainTurret M109 IronThunder',), 'swap': {233: L52, 18: MG3}, 'ammo': {L52: [(607, 36), (611, 12), (152, 12)], MG3: [(27, 160)]},
                    'optfields': {'M109A7 Paladin': {'UIName': 'PzH 2000'}}},
    'DE Flakpanzer Gepard': {'swap': {261: 'KDA'}, 'ammo': {'KDA': [('35AA', 110)]}},
    'DE MAN HX77': {'swap': {27: MG3, 21: GMW}, 'ammo': {MG3: [(27, 160)], GMW: [(279, 248)]}, 'optfields': {M240O: {'UIName': 'MG3'}, MK19O: {'UIName': 'GMW 40 mm'}}},
    'DE UTF WLS': {'swap': {27: MG3, 21: GMW}, 'ammo': {MG3: [(27, 160)], GMW: [(279, 248)]}, 'optfields': {M240O: {'UIName': 'MG3'}, MK19O: {'UIName': 'GMW 40 mm'}}},
    'TEST DE Ozelot': {'keep': {'Weapons Avenger': ('Custom_Option_Single_stinger_pod',)}, 'swap': {676: None}, 'ammo': {26: [(18, 8)]},
                       'optfields': {'Custom_Option_Single_stinger_pod': {'UIName': '4x Stinger'}}},
    'TEST DE Fennek MG3': {'swap': {27: MG3, 21: GMW}, 'ammo': {MG3: [(27, 200)], GMW: [(279, 248)]}, 'optfields': {M240O: {'UIName': 'MG3'}, MK19O: {'UIName': 'GMW 40 mm'}}},
    'TEST DE Wiesel 1 TOW': {'swap': {27: MG3}},
    'DE Boxer CRV': {'swap': {23: MK30}},
    'DE Dingo 2': {'swap': {21: GMW, 692: None}, 'ammo': {GMW: [(279, 480)]}, 'optfields': {MK19O: {'UIName': 'GMW 40 mm'}}},
    # --- France
    'FR Panhard GD': {'keep': {'Weapons MATV': (M2O,)}, 'swap': {692: None}},
    'FR Serval': {'keep': {'Weapons MATV': (M2O,)}, 'swap': {692: None}},
    'FR VAB 4x4': {'keep': {'Weapons Stryker ICV': (M2O,)}},
    'FR BvS10 VHM': {'keep': {'Weapons M113A3': (M2O,)}},
    'TEST FR VBCI': {'swap': {367: 'M811', 27: 'AANF1'}},
    'TEST FR EBRC Jaguar': {'keep': {'Weapons StrykerMGS': (M2O,)}, 'swap': {24: 'CT40', 27: FNMAG, 18: 'AKERON'},
                            'ammo': {'CT40': [('40AP', 100), ('40HE', 234)], FNMAG: [(27, 400)], 'AKERON': [(AKERON_R, 4)]}, 'optfields': {M2O: {'UIName': 'Akeron MP'}}, 'tab': 0, 'sensor': 3, 'cost': 95,   # Osama 1 Jan 2027: "also EBRC has vg optiocs", "its a recon vehicle" (V887): recon tab, Very Good Optics, 85 -> 95
                            'speed': (None, None, 40.0)},   # Osama 29 Dec 2026 13:17: "40 reverse speed" (it had the Stryker's 25); road and cross-country stay
    'TEST FR CAESAR': {'keep': {'Weapons StrykerSPH': ('Custom_Option_HE_rounds',)}, 'swap': {656: 'CAESAR'}, 'ammo': {'CAESAR': [(4, 14), (152, 4)]}},
    'TEST FR AMX-10P HOT': {'keep': {'Weapons Stryker ATGM': ('Custom_Option_TOW2A_ATGM',)}, 'swap': {25: 'HOT', 27: 'AANF1'},
                            'ammo': {'HOT': [('HOT3', 8), ('HOT2MP', 4)], 'AANF1': [(27, 160)]}, 'optfields': {'Custom_Option_TOW2A_ATGM': {'UIName': 'HOT 3'}}},
    'FR VAB HOT': {'keep': {'Weapons Stryker ATGM': ('Custom_Option_TOW2A_ATGM',)}, 'swap': {25: 'HOT', 27: 'AANF1'},
                   'ammo': {'HOT': [('HOT3', 8), ('HOT2MP', 4)], 'AANF1': [(27, 160)]}, 'optfields': {'Custom_Option_TOW2A_ATGM': {'UIName': 'HOT 3'}}},
    'TEST FR Crotale NG': {'keep': {'Weapons NASAMS': ('6x AIM-120 AMRAAM',)}, 'swap': {772: 'VT1'}, 'ammo': {'VT1': [('VT1_R', 8)]}, 'optfields': {'6x AIM-120 AMRAAM': {'UIName': '8x VT-1'}}},
    'FR AMX-10RCR': {'swap': {2009665: 'F2_105', 2009673: 'AANF1', 2009679: None}, 'ammo': {'F2_105': [('OFL105', 19), ('OE105', 19)], 'AANF1': [(27, 400)]}},
    # --- United Kingdom
    'UK Warrior': {'swap': {367: RARDEN, 27: 'L94', 25: None}, 'ammo': {RARDEN: [(571, 55), (567, 110)], 'L94': [(27, 400)]}},
    'UK Warrior TOW': {'swap': {27: 'L94'}},
    'UK Bulldog': {'swap': {21: GMG}, 'ammo': {GMG: [(50, 480)]}, 'optfields': {MK19O: {'UIName': 'GMG'}}},
    'TEST UK Ajax': {'swap': {13: 'CT40', 27: 'L94', 25: None}, 'ammo': {'CT40': [('40AP', 100), ('40HE', 234)], 'L94': [(27, 400)]}},
    'TEST UK Boxer MIV': {'keep': {'Weapons Stryker ICV': (M2O, MK19O, 'Custom_Option_M2_HMG_Javelin', 'Custom_Option_Mk19_Javelin')}, 'swap': {21: GMG}, 'ammo': {GMG: [(50, 320)]},
                          'optfields': {MK19O: {'UIName': 'GMG'}, 'Custom_Option_Mk19_Javelin': {'UIName': 'GMG, Javelin'}}},
    'TEST UK Mastiff PPV': {'keep': {'Weapons Stryker ICV': (M2O, MK19O)}, 'swap': {21: GMG}, 'ammo': {GMG: [(50, 320)]}, 'optfields': {MK19O: {'UIName': 'GMG'}}},
    'TEST UK Saxon': {'keep': {'Weapons Stryker ICV': (M2O,)}, 'swap': {18: 'L37'}, 'ammo': {'L37': [(27, 400)]}, 'optfields': {M2O: {'UIName': 'L37A2 GPMG'}}},
    'TEST UK Jackal 2 MWMIK': {'keep': {'Weapons HMMWV GMV': (M240O, M2O, MK19O)}, 'swap': {27: 'L7', 21: GMG}, 'ammo': {'L7': [(27, 400)], GMG: [(50, 320)]},
                               'optfields': {M240O: {'UIName': 'L7A2 GPMG'}, MK19O: {'UIName': 'GMG'}}},
    'UK Jackal 2 HMG': {'keep': {'Weapons HMMWV GMV': (M2O,)}},
    'TEST UK LSV': {'keep': {'Weapons HMMWV RCW': (M2O, MK19O)}},
    'UK MRZR': {'keep': {'Weapons HMMWV RCW': (M2O,)}},
    'TEST UK Land Rover 101': {'keep': {'Weapons HMMWV': ('Custom_Option_Unarmed', M240O, M2O)}, 'swap': {27: 'L7'}, 'ammo': {'L7': [(27, 400)]}, 'optfields': {M240O: {'UIName': 'L7A2 GPMG'}}},
    'TEST UK Ferret': {'keep': {'Weapons HMMWV RV': (M240O,)}, 'swap': {27: 'L3A4'}, 'ammo': {'L3A4': [('30CAL', 200)]}, 'optfields': {M240O: {'UIName': 'L3A4'}}},
    'TEST UK FV622 Stalwart': {'keep': {'Weapons HEMMT': ('Custom_Option_Unarmed', M240O)}, 'swap': {27: 'L7'}, 'ammo': {'L7': [(27, 160)]}, 'optfields': {M240O: {'UIName': 'L7A2 GPMG'}}},
    'TEST UK MAN SV': {'swap': {27: 'L7', 21: GMG}, 'ammo': {'L7': [(27, 200)], GMG: [(50, 320)]}, 'optfields': {M240O: {'UIName': 'L7A2 GPMG'}, MK19O: {'UIName': 'GMG'}}},
    'TEST UK FV721 Fox': {'keep': {'Weapons Stryker RV': ('Custom_Option_Bushmaster2_autocannon',)}, 'swap': {23: RARDEN, 27: 'L37'}, 'ammo': {RARDEN: [(571, 33), (567, 66)], 'L37': [(27, 400)]},
                          'optfields': {'Custom_Option_Bushmaster2_autocannon': {'UIName': 'L21A1 Rarden'}}},
    'TEST UK FV101 Scorpion': {'keep': {'Weapons M551A1Sheridan': ('Custom_Option_No_atgm',)}, 'swap': {579: 'L23', 27: 'L43', 18: None}, 'ammo': {'L23': [('76HESH', 20), (224, 20)], 'L43': [(27, 600)]}},
    'TEST UK FV601 Saladin': {'keep': {'Weapons StrykerMGS': (M2O,)}, 'swap': {24: 'L5', 27: 'L3A4', 18: 'L3A4'}, 'ammo': {'L5': [('76HESH', 21), (224, 21)], 'L3A4': [('30CAL', 400)]},
                              'optfields': {M2O: {'UIName': 'L3A4'}}},
    'TEST UK Centurion AVRE': {'swap': {649: 'L9', 27: 'L3A4', 83: 'L3A4'}, 'ammo': {'L9': [(493, 30)], 'L3A4': [('30CAL', 800)]}},
    'TEST UK FV120 Spartan MILAN': {'keep': {'Weapons Stryker ATGM': ('Custom_Option_TOW2A_ATGM',)}, 'swap': {25: 'MILAN', 27: 'L37'}, 'ammo': {'MILAN': [('MILAN2', 12)], 'L37': [(27, 160)]},
                                    'optfields': {'Custom_Option_TOW2A_ATGM': {'UIName': 'Milan'}}},
    'TEST UK FV438 Swingfire': {'keep': {'Weapons Stryker ATGM': ('Custom_Option_TOW2A_ATGM',)}, 'swap': {25: 'SWINGFIRE', 27: 'L37'}, 'ammo': {'SWINGFIRE': [('SWING_R', 14)], 'L37': [(27, 160)]},
                                'optfields': {'Custom_Option_TOW2A_ATGM': {'UIName': 'Swingfire'}}},
    'TEST UK FV102 Striker': {'keep': {'Weapons Stryker ATGM': ('Custom_Option_TOW2A_ATGM',)}, 'swap': {25: 'SWINGFIRE', 27: 'L37'}, 'ammo': {'SWINGFIRE': [('SWING_R', 10)], 'L37': [(27, 160)]},
                              'optfields': {'Custom_Option_TOW2A_ATGM': {'UIName': 'Swingfire'}}},
    'TEST UK Tracked Rapier': {'keep': {'Weapons Avenger': ('Custom_Option_Double_stinger_pod',)}, 'swap': {39: None, 16: 'RAPIER'}, 'ammo': {'RAPIER': [('RAPIER_R', 8)]},
                               'optfields': {'Custom_Option_Double_stinger_pod': {'UIName': '8x Rapier'}}},
    'TEST UK Archer': {'keep': {'Weapons M109A6 Paladin': ('Custom_Option_HE_rounds',)}, 'swap': {344: 'FH77'}, 'ammo': {'FH77': [(261, 15), (281, 6)]}},
    'TEST UK Sky Sabre': {'keep': {'Weapons NASAMS': ('6x CAMM', '6x CAMM-ER')}},
    # --- Italy
    'IT Grifo': {'keep': {'Weapons NASAMS': ('6x CAMM', '6x CAMM-ER')}},
    'IT Centauro': {'swap': {2009665: 'OTO105', 2009673: MG4259, 2009679: MG4259}, 'ammo': {'OTO105': [('105AP', 20), ('105HE', 20)], MG4259: [(27, 400)]}},
    'IT Centauro II': {'cost': 95, 'swap': {2009665: 'OTO120', 2009673: MG4259, 2009679: M2}, 'ammo': {'OTO120': [('CL3143', 16), ('CL3105', 15)], MG4259: [(27, 400)], M2: [(19, 100)]}},
    'IT Freccia': {'swap': {23: 'KBA', 708: MG4259}, 'ammo': {'KBA': [(25, 100), (26, 200)], MG4259: [(27, 400)]}},
    'IT Freccia AMC': {'swap': {**{i: f'2R2M_{i}' for i in (5, 564, 565, 566)}, 27: MG4259}},
    'IT OTOMATIC': {'swap': {2009947: 'OTO76'}, 'ammo': {'OTO76': [('76AP', 20), ('76PF', 70)]}},
    'NL CV9035NL': {'swap': {713: FNMAG}},   # since 29 Dec 02:49 the exact copy of the shipped CV-9035 (osama_nl_orders_1229): the Ksp 58B is the Swedish name of the FN MAG
}


def _rows(t):
    def rows(tab, **kw):
        return sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])
    return rows


# Ajax Recce (Osama 29 Dec 2026 14:03: "ajax needs a recon version ... where its just the vehicle"): the card is made after step 1, by osama_orders_1317_1229.early(), as a copy
# of the Ajax card; it gets the Ajax's weapons here. Last in the list, so that no row of an older card moves. 'late': not there yet in step 1.
UNITS['UK Ajax Recce'] = {**UNITS['TEST UK Ajax'], 'late': True}
# Ajax v2 (Osama 29 Dec 2026 14:09: "the Ajax we can make it V2 so that we can compare"): the card for his new Ajax model, made in the same place; the Ajax's weapons.
UNITS['UK Ajax v2'] = {**UNITS['TEST UK Ajax'], 'late': True}
# Cards for the models of his British packs (Osama 29 Dec 2026 14:12 to 14:27), made in the same place. Bulldog v2: the Bulldog's weapons (its option names come with the copy).
# FV432 Mortar: the LAV-M's mortar and machine gun under their British names, rounds as they are. FV107 Scimitar: the base game's Scimitar, its machine gun (713, the M240's
# numbers under a Swedish name) as the L37A2.
UNITS['UK Bulldog v2'] = {**{k: v for k, v in UNITS['UK Bulldog'].items() if k != 'optfields'}, 'late': True}
UNITS['UK FV432 Mortar'] = {'swap': {217: 'L16', 27: 'L7'}, 'late': True}
UNITS['UK FV107 Scimitar'] = {'swap': {713: 'L37'}, 'late': True}
# The L111A1 on the remote stations (Osama 29 Dec 2026 14:03 to 14:27; the turrets and options are made by uk_packs_1229.early()).
UNITS['UK Ajax v2'] = {**UNITS['UK Ajax v2'], 'swap': {**{k: v for k, v in UNITS['UK Ajax v2']['swap'].items() if k != 25}, 18: 'L111'}}   # the TOW place of its two turrets is empty or holds the station
UNITS['UK Bulldog v2'] = {**UNITS['UK Bulldog v2'], 'swap': {**UNITS['UK Bulldog v2']['swap'], 18: 'L111'}}
UNITS['UK Ares'] = {'swap': {18: 'L111'}, 'late': True}
UNITS['UK Ares Recce'] = {'swap': {18: 'L111'}, 'late': True}


def options(t, g, ok, rec):
    """Step 1, in the 'euro' block: the options that stay, the turrets and abilities of the ones that leave, the new option names."""
    U, T = t['Units'], t['TurretsJson']; rows = _rows(t)
    byname = {u['Name']: i for i, u in U.items() if u}
    gone_pins, before, folds = [], {}, {}
    for name, d in UNITS.items():
        if d.get('late'): ok(name not in byname and not d.get('keep') and not d.get('optfields'), (name, 'made later, no option work in step 1')); continue
        ok(name in byname, (name, 'the card is there')); uid = byname[name]
        before[name] = sorted({t['WeaponsJson'][r['WeaponId']]['HUDName'].strip() for r in rows('WeaponAmmunitionsJson', UnitId=uid)})
        mods = rows('ModificationsJson', UnitId=uid)
        named0 = {o[k] for m in mods for o in rows('OptionsJson', ModificationId=m['Id']) for k in SLOTS if o.get(k)}
        abil0 = {o[k] for m in mods for o in rows('OptionsJson', ModificationId=m['Id']) for k in ABIL if o.get(k)}
        used = set()
        for m in mods:
            key = next((k for k in d.get('keep', {}) if k.lower() in f"{m['Name']} {m['UIName']}".lower()), None)
            if key is None: continue
            used.add(key); want = d['keep'][key]; opts = rows('OptionsJson', ModificationId=m['Id'])
            stay = sorted([o for o in opts if o.get('UIName') in want], key=lambda o: want.index(o['UIName']))
            ok(len(stay) == len(want), (name, m['Name'], 'the options to keep are there', want, [o.get('UIName') for o in opts]))
            had = any(o.get('IsDefault') for o in opts)
            first0 = next((o for o in opts if o.get('IsDefault')), min(opts, key=lambda o: o.get('Order') or 0))
            for o in opts:
                if o not in stay: gone_pins.append(f"{name} | {m['Name']} | {o['Name']}"); g.remove('OptionsJson', o['Id'])
            for n, o in enumerate(stay): g.put('OptionsJson', o['Id'], {'Order': n})
            if had and not any(o.get('IsDefault') for o in stay): g.put('OptionsJson', stay[0]['Id'], {'IsDefault': True})   # its default option left: the first one that stays (a default that stays keeps the mark, option_turret_default_1128)
            first1 = next((o for o in stay if o.get('IsDefault')), stay[0])
            if first1['Id'] != first0['Id'] and (first1.get('Cost') or 0) > 0:   # the package every card now starts with had a price: it goes into the card's price, as the base game charges it
                folds[name] = {'option': first1.get('UIName'), 'price': [U[uid]['Cost'], U[uid]['Cost'] + first1['Cost']]}
                g.put('Units', uid, {'Cost': U[uid]['Cost'] + first1['Cost']}); g.put('OptionsJson', first1['Id'], {'Cost': 0})
        ok(used == set(d.get('keep', {})), (name, 'every keep line found its slot', sorted(set(d.get('keep', {})) - used)))
        opts_now = [o for m in mods for o in rows('OptionsJson', ModificationId=m['Id'])]
        for ui, f in d.get('optfields', {}).items():
            hit = [o for o in opts_now if o.get('UIName') == ui]; ok(hit, (name, 'option to rename', ui))
            for o in hit: g.put('OptionsJson', o['Id'], f)
        # turrets of options that left, and what stands on them
        named1 = {o[k] for o in opts_now for k in SLOTS if o.get(k)}
        mine = [r['TurretId'] for r in rows('TurretUnitsJson', UnitId=uid)]
        gone = {x for x in mine if x in named0 - named1}
        while True:
            more = {x for x in mine if T[x].get('ParentTurretId') in gone} - gone
            if not more: break
            gone |= more
        ok(not gone & named1, (name, 'a kept option names a turret that leaves', sorted(gone & named1)))
        for r in rows('TurretUnitsJson', UnitId=uid):
            if r['TurretId'] in gone: g.remove('TurretUnitsJson', r['Id'])
        abil1 = {o[k] for o in opts_now for k in ABIL if o.get(k)}
        for r in rows('UnitAbilitiesJson', UnitId=uid):
            if r['AbilityId'] in abil0 - abil1: g.remove('UnitAbilitiesJson', r['Id'])
    rec['euro_vehicle_weapons_1229'] = {'options_gone': gone_pins, 'before': before, 'package_price_into_card': folds}
    return {'cards': len(UNITS), 'options_gone': len(gone_pins), 'package_price_into_card': folds}


def apply(t, g, ok, rec):
    """Step 2, at the end of the batch (its own 'euro' scope): turrets, weapons, rounds, armour, speed, optics, price."""
    U, W, A, T, O, M, AR, MB = (t[k] for k in ('Units', 'WeaponsJson', 'AmmunitionsJson', 'TurretsJson', 'OptionsJson', 'ModificationsJson', 'ArmorsJson', 'MobilityJson'))
    rows = _rows(t)
    byname = {u['Name']: i for i, u in U.items() if u}
    wnew, anew, tnew = {}, {}, {}

    def weapon(x):
        if isinstance(x, int): ok(x in W, ('weapon row', x)); return x
        src, hud, fields = WEAP[x]
        if x not in wnew: wnew[x] = g.add('WeaponsJson', W[src], {'Name': f"EUV {hud} ({W[src]['Name'].strip()})", 'HUDName': hud, **fields})
        return wnew[x]

    def round_(x):
        if isinstance(x, int): ok(x in A, ('round row', x)); return x
        src, hud, fields = AMMO[x]
        if x not in anew: anew[x] = g.add('AmmunitionsJson', A[src], {'Name': f"EUV {hud} ({A[src]['Name'].strip()})", 'HUDName': hud, **fields})
        return anew[x]

    def guns(tid): return rows('TurretWeaponsJson', TurretId=tid)

    out = {}
    for name, d in UNITS.items():
        ok(name in byname, (name, 'the card is there')); uid = byname[name]; u = U[uid]
        mods = rows('ModificationsJson', UnitId=uid)
        opts_now = [o for m in mods for o in rows('OptionsJson', ModificationId=m['Id'])]
        named1 = {o[k] for o in opts_now for k in SLOTS if o.get(k)}
        # 2. turrets named in 'drop', and what stands on them
        mine = [r['TurretId'] for r in rows('TurretUnitsJson', UnitId=uid)]
        gone = {x for x in mine if T[x]['Name'].strip() in d.get('drop', ())}
        ok(all(any(T[x]['Name'].strip() == n for x in mine) for n in d.get('drop', ())), (name, 'turret to drop', d.get('drop'), [T[x]['Name'] for x in mine]))
        while True:
            more = {x for x in mine if T[x].get('ParentTurretId') in gone} - gone
            if not more: break
            gone |= more
        ok(not gone & named1, (name, 'a kept option names a turret that leaves', sorted(gone & named1)))
        for r in rows('TurretUnitsJson', UnitId=uid):
            if r['TurretId'] in gone: g.remove('TurretUnitsJson', r['Id'])
        # 3. the weapons: a copy of each turret that carries a swapped weapon (and of the turrets that stand on it)
        swap = d.get('swap', {}); tmap, empty = {}, set()
        had_rounds = {r['WeaponId'] for r in rows('WeaponAmmunitionsJson', UnitId=uid)}
        bare = {x['WeaponId'] for r in rows('TurretUnitsJson', UnitId=uid) for x in guns(r['TurretId'])} - had_rounds   # on a turret, no rounds: a loadout row no option mounts
        mine = [r['TurretId'] for r in rows('TurretUnitsJson', UnitId=uid)]
        depth = lambda x: 0 if not T[x].get('ParentTurretId') else 1 + depth(T[x]['ParentTurretId'])
        ok(all(w in {x['WeaponId'] for tid in mine for x in guns(tid)} for w in swap), (name, 'every weapon to swap is on the card', {w: W[w]['HUDName'] for w in swap}, sorted({W[x['WeaponId']]['HUDName'] for tid in mine for x in guns(tid)})))
        for tid in sorted(mine, key=depth):
            ws = guns(tid); par = T[tid].get('ParentTurretId'); npar = tmap.get(par, par)
            ok(par not in empty, (name, 'a turret stands on one that lost every weapon', T[tid]['Name']))
            sw = tuple(sorted((r['WeaponId'], str(swap[r['WeaponId']])) for r in ws if r['WeaponId'] in swap))
            if not sw and npar == par: continue
            stay = [r for r in ws if swap.get(r['WeaponId'], 0) is not None]
            if ws and not stay: empty.add(tid); continue
            k = (tid, sw, npar)
            if k not in tnew:
                tnew[k] = g.add('TurretsJson', T[tid], {'Name': f"EUV {T[tid]['Name'].strip()} [{', '.join(v for _, v in sw) or 'on ' + str(npar)}]", **({'ParentTurretId': npar} if par else {})})
                for r in stay: g.add('TurretWeaponsJson', r, {'TurretId': tnew[k], 'WeaponId': weapon(swap[r['WeaponId']]) if r['WeaponId'] in swap else r['WeaponId']})
            tmap[tid] = tnew[k]
        for r in rows('TurretUnitsJson', UnitId=uid):
            if r['TurretId'] in empty: g.remove('TurretUnitsJson', r['Id'])
            elif r['TurretId'] in tmap: g.put('TurretUnitsJson', r['Id'], {'TurretId': tmap[r['TurretId']]})
        for o in opts_now:
            f = {k: (0 if o[k] in empty else tmap[o[k]]) for k in SLOTS if o.get(k) and (o[k] in empty or o[k] in tmap)}
            if f: g.put('OptionsJson', o['Id'], f)
        # 4. the rounds: of each weapon now on the card, and of no other
        mounted = []
        for r in rows('TurretUnitsJson', UnitId=uid):
            for x in guns(r['TurretId']):
                if x['WeaponId'] not in mounted: mounted.append(x['WeaponId'])
        old = {}
        for r in rows('WeaponAmmunitionsJson', UnitId=uid): old.setdefault(r['WeaponId'], []).append(r)
        ok(old, (name, 'the card has rounds')); tpl = next(iter(old.values()))[0]
        want = {weapon(k): v for k, v in d.get('ammo', {}).items()}
        carry = {}
        for o_, n_ in swap.items():
            if n_ is not None and weapon(n_) not in want and o_ in old: carry.setdefault(weapon(n_), o_)
        ok(all(w in mounted for w in want), (name, 'rounds for a weapon that is not on the card', [W[w]['HUDName'] for w in want if w not in mounted]))
        for w, rs in old.items():
            if w in mounted and w not in want and w not in swap: continue   # as it was
            if w in carry.values() and w not in mounted:
                new = next(k for k, v in carry.items() if v == w)
                for r in rs: g.put('WeaponAmmunitionsJson', r['Id'], {'WeaponId': new})
                continue
            for r in rs: g.remove('WeaponAmmunitionsJson', r['Id'])
        for w, rounds in want.items():
            for i, (a, q) in enumerate(rounds): g.add('WeaponAmmunitionsJson', tpl, {'UnitId': uid, 'WeaponId': w, 'AmmunitionId': round_(a), 'Quantity': q, 'Order': i})
        have = {r['WeaponId'] for r in rows('WeaponAmmunitionsJson', UnitId=uid)}
        bare = {weapon(swap[w]) if swap.get(w) is not None else w for w in bare}
        ok(have == set(mounted) - bare, (name, 'every weapon on a turret has its rounds, and no rounds without a weapon', [W[w]['HUDName'] for w in (set(mounted) - bare) ^ have]))
        # 5. armour, speed, optics, abilities, price
        opts_now = [t['OptionsJson'][o['Id']] for o in opts_now]
        if 'armor' in d:   # own rows for the kept options (also with no number of our own: card and options then name the same rows)
            amap = {}
            for o in opts_now:
                if not o.get('ArmorId'): continue
                if o['ArmorId'] not in amap:
                    amap[o['ArmorId']] = g.add('ArmorsJson', AR[o['ArmorId']], {'Name': f"EUV {name} ({AR[o['ArmorId']]['Name'].strip()})", **d['armor']})
                g.put('OptionsJson', o['Id'], {'ArmorId': amap[o['ArmorId']]})
            if amap:
                ua = rows('UnitArmorsJson', UnitId=uid); ok(ua, (name, 'armour rows'))
                for r in ua[1:]: g.remove('UnitArmorsJson', r['Id'])
                first = True
                for new in dict.fromkeys(amap.values()):
                    if first: g.put('UnitArmorsJson', ua[0]['Id'], {'ArmorId': new}); first = False
                    else: g.add('UnitArmorsJson', ua[0], {'UnitId': uid, 'ArmorId': new})
        if 'speed' in d:
            mmap = {}
            def own(src, first):   # a mobility row of the card's own; a speed given as None stays what the row has
                sp = {k: v for k, v in zip(('MaxSpeedRoad', 'MaxCrossCountrySpeed', 'MaxSpeedReverse'), d['speed']) if v is not None}
                return g.add('MobilityJson', MB[src], {'Name': f"EUV {name} {sp.get('MaxSpeedRoad', MB[src]['MaxSpeedRoad']):.0f}kph", **sp, 'IsDefault': first})
            for o in opts_now:
                if not o.get('MobilityId'): continue
                if o['MobilityId'] not in mmap: mmap[o['MobilityId']] = own(o['MobilityId'], not mmap)
                g.put('OptionsJson', o['Id'], {'MobilityId': mmap[o['MobilityId']]})
            up = rows('UnitPropulsionsJson', UnitId=uid); ok(up, (name, 'mobility rows'))
            if not mmap:   # no option names a mobility row: the card's default row
                dflt = next((r for r in up if MB[r['MobilityId']].get('IsDefault')), up[0])
                mmap[0] = own(dflt['MobilityId'], True)
            for r in up[1:]: g.remove('UnitPropulsionsJson', r['Id'])
            for n, new in enumerate(dict.fromkeys(mmap.values())):
                if n == 0: g.put('UnitPropulsionsJson', up[0]['Id'], {'MobilityId': new})
                else: g.add('UnitPropulsionsJson', up[0], {'UnitId': uid, 'MobilityId': new})
        if 'sensor' in d:
            (s,) = rows('SensorUnitsJson', UnitId=uid); g.put('SensorUnitsJson', s['Id'], {'SensorId': d['sensor']})
        if 'cost' in d: g.put('Units', uid, {'Cost': d['cost']})
        if 'tab' in d: g.put('Units', uid, {'CategoryType': d['tab']})
        # the card afterwards
        dflt = [o for o in opts_now if o.get('ArmorId')]
        arm = AR[(dflt[0]['ArmorId'] if dflt else rows('UnitArmorsJson', UnitId=uid)[0]['ArmorId'])]
        out[name] = {'unit': uid, 'hud': u['HUDName'], 'cost': U[uid]['Cost'], 'front': [arm['KinArmorFront'], arm['HeatArmorFront']],
                     'weapons': {W[w]['HUDName'].strip(): [(A[r['AmmunitionId']]['HUDName'].strip(), r['Quantity']) for r in rows('WeaponAmmunitionsJson', UnitId=uid, WeaponId=w)] for w in mounted},
                     'options': [o.get('UIName') for o in opts_now]}
    foreign = {'M256 120mm', 'M240', 'Mk19 AGL', 'Bushmaster', 'Bushmaster II', 'M134', 'Type 86 7.62 mm', 'QJC-88 12.7 mm', '105 mm rifled gun'}
    real = {'UK Warrior TOW': {'Bushmaster'}, 'TEST UK LSV': {'Mk19 AGL'}}   # the Desert Warrior's turret carries the M242 and TOW; the SAS drove its LSVs with the Mk 19
    bad = {n: sorted(foreign & set(v['weapons']) - real.get(n, set())) for n, v in out.items() if foreign & set(v['weapons']) - real.get(n, set())}
    ok(not bad, ('a weapon under another army\'s name is still on a card of this list', bad))
    rec['euro_vehicle_weapons_1229'].update({'units': out, 'new_weapons': sorted(WEAP[k][1] for k in wnew), 'new_rounds': sorted(AMMO[k][1] for k in anew)})
    return {'cards': len(out), 'new_weapons': len(wnew), 'new_rounds': len(anew), 'turret_copies': len(tnew)}

