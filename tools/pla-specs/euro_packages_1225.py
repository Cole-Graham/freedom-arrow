"""European combat aircraft: one "Weapon package" slot with role loadouts, as the China aircraft have (Osama 25 Dec 2026 18:53 PST, Armory of 0.9.16-dev.9:
"for fucks sake the Euro planes don't have the loadout system like China does"; 18:54 "loadout system for helo's too"; 18:55 "surely we can add some 4th gen
planes for UK SAS?"; relayed by Virgil). Until now they had the pylon slots of the American aircraft they are copies of, with American weapons.

- Every package is a loadout of the CMO database (DB3K_519); its loadout number stands behind each line (0: not in CMO, see the comment there). Names: "Role (main weapon)"
  without quantities (osama_loadout_names_1224.py).
- Weapons: the British ones are the rows of uk_sas_1224.py. The others are copies of the nearest weapon of the base game under their own name (ROUNDS: what is copied and
  which number differs, if any). No new mechanics.
- Prices: sum of PRICE. For the planes it is what the China packages charge for the weapon with the same numbers (Osama 26 Dec 2026 18:1x: "price loadouts similarly to Chinese
  planes"); see the table at PRICE. Until then guided bombs and cruise missiles had the American planes' option prices, about twice China's. Helicopters: the base game's price
  of the same or the nearest weapon (AH-1W, AH-1Z, AH-64 options).
- Prices of the planes themselves (the same message: "make sure planes are priced similar to existing faction planes"): each as its nearest plane of the other factions, see
  NEW_UNITS, uk_sas_1224.UNITS and france_preview.CARDS.
- One slot, as Osama asked for the F-111F: the ECM pod (F-16 bodies), designation pod (Tornado), LAIRCM (Apache) and gun pod slots go. Rafale (SPECTRA), Eurofighter and Typhoon
  (Praetorian DASS) carry their jammer inside: the 25 % ECM of the pod is built in, at no price (Virgil, 25 Dec). The others keep their basic ECM; the Tornado carries its laser
  with every package.
- New cards, spec 91, dev only: Tornado GR4 (copy of the Tornado IDS, its model by tools/native-models/native_hook.py MODEL_OF) and Harrier GR9A (copy of the base game's AV-8B
  Night Attack, whose model it shows; the parent is not DLC). Then three more (Osama 25 Dec 19:23: "Yes these are all good"): Hawk T2 and Jaguar GR3A (copies of the F-16C with a
  30 mm ADEN gun; the Hawk flies like the Su-25: 540, no afterburner), Typhoon F2 (copy of the FGR4 for air defence: AMRAAM and ASRAAM, as Tranche 1 flew). Bodies: MODEL_OF.
Runs after uk_sas_1224 in the uk ID block. Not tested in a game."""
SPEC_SAS, EURO, EMPTY = 91, 5, 160
# key: (round to copy, its name in the table, new HUDName, fields that differ)
ROUNDS = {
    'IRIST': (59, 'Sidewinder', 'IRIS-T', {}),
    'MICAIR': ('ASRAAM', 'ASRAAM', 'MICA IR', {}),                                             # infrared with a longer reach than the Sidewinder, as the ASRAAM
    'MICAEM': (89, 'AMRAAM', 'MICA EM', {'LowAltRange': 3000.0, 'HighAltRange': 3000.0}),       # the reach of the MICA EM on the ROC Mirage 2000-5
    'SCALP': ('Storm Shadow', 'Storm Shadow', 'SCALP-EG', {}),                                 # the same missile
    'TAURUS': ('Storm Shadow', 'Storm Shadow', 'Taurus KEPD 350', {}),
    'AASM': (288, 'GBU-54 LJDAM', 'AASM Hammer 250', {}), 'AASM1000': (291, 'GBU-56 LJDAM', 'AASM Hammer 1000', {}),
    'GBU49': (288, 'GBU-54 LJDAM', 'GBU-49', {}), 'GBU48': (290, 'GBU-55 LJDAM', 'GBU-48', {}), 'GBU50': (291, 'GBU-56 LJDAM', 'GBU-50', {}), 'GBU24': (291, 'GBU-56 LJDAM', 'GBU-24', {}),
    'T25': (61, 'Mk82 500lb', 'T.25 250 kg bomb', {}),
    'PWII': (290, 'GBU-55 LJDAM', 'Paveway II 1000lb', {}), 'MK13': (283, 'Mk83 1000lb', 'Mk.13 1000lb', {}), 'BL755': (299, 'CBU-87 Rockeye', 'BL-755', {}),
    'AARGM': (298, 'AGM-88 HARM', 'AGM-88E AARGM', {}), 'ALARM': (298, 'AGM-88 HARM', 'ALARM', {}),
    'CRV7P': (294, 'Hydra', 'CRV-7', {}),                                                      # from a plane; the helicopters' CRV-7 is uk_sas_1224's
    'HOT': (2000454, 'TOW-2', 'HOT 3', {}), 'PARS': (456, 'JAGM', 'PARS 3 LR', {}), 'MISTRAL': (18, 'AIM-92 Stinger', 'Mistral', {}),
    'SNEB': (17, 'Hydra', 'SNEB 68 mm', {}), 'SNEBP': (294, 'Hydra', 'SNEB 68 mm', {}), 'AS11': (80, 'Kokon', 'AS.11', {}),              # AS.11: wire-guided, weaker than the TOW
}
# key: (turret to copy, its name, round, missiles or bombs on it)
PYLONS = {
    'iris_tip': (300, 'PylonTurret AIM9 Wingtip', 'IRIST', 1),
    'micair_tip': (300, 'PylonTurret AIM9 Wingtip', 'MICAIR', 1), 'micaem': (173, 'PylonTurret AMRAAM x1', 'MICAEM', 1),
    'scalp': (911, 'PylonTurret JSM', 'SCALP', 1), 'taurus': (911, 'PylonTurret JSM', 'TAURUS', 1),
    'aasm3': (543, 'PylonTurret MK82 x3', 'AASM', 3), 'aasm1000': (533, 'PylonTurret GBU56 x1', 'AASM1000', 1),
    'gbu49': (531, 'PylonTurret GBU54 x1', 'GBU49', 1), 'gbu48': (532, 'PylonTurret GBU55 x1', 'GBU48', 1), 'gbu50': (533, 'PylonTurret GBU56 x1', 'GBU50', 1),
    'gbu24': (533, 'PylonTurret GBU56 x1', 'GBU24', 1), 't25x3': (543, 'PylonTurret MK82 x3', 'T25', 3),
    'pwii': (532, 'PylonTurret GBU55 x1', 'PWII', 1), 'mk13': (562, 'PylonTurret Mk83 x1', 'MK13', 1), 'bl755': (557, 'PylonTurret CBU87 x1', 'BL755', 1), 'snebp': (728, 'PylonTurret Hydra Plane', 'SNEBP', 18),
    'aargm': (554, 'PylonTurret HARM', 'AARGM', 1), 'alarm': (554, 'PylonTurret HARM', 'ALARM', 1),
    'crv7p': (728, 'PylonTurret Hydra Plane', 'CRV7P', 19),
    'hot4': (835, 'PylonTurret TOW x4', 'HOT', 4), 'pars4': (14, 'PylonTurret Hellfire JAGM x4', 'PARS', 4), 'mistral2': (486, 'PylonTurret Stinger ATAS', 'MISTRAL', 2),
    'sneb22L': (93, 'LeftPylonTurret Hydra x19', 'SNEB', 22), 'sneb22R': (720, 'RightPylonTurret Hydra x19', 'SNEB', 22),
    'sneb12L': (162, 'LeftPylonTurret Hydra x7', 'SNEB', 12), 'sneb12R': (723, 'RightPylonTurret Hydra x7', 'SNEB', 12),
    'as11': (834, 'PylonTurret TOW x2', 'AS11', 2),
}
# pylons as the base game has them: key: (turret, name, weapon's HUDName, rounds)
GAME = {
    'aim9_tip': (300, 'PylonTurret AIM9 Wingtip', 'Sidewinder', 59), 'amraam': (173, 'PylonTurret AMRAAM x1', 'AMRAAM', 89), 'aim9': (166, 'PylonTurret AIM9 x1', 'Sidewinder', 59), 'maverick': (235, 'PylonTurret AGM65 x1', 'Maverick', 147), 'mk82': (236, 'PylonTurret MK82 x1', 'Mk82 500lb', 61),
    'mk82x2': (133, 'PylonTurret MK82 x2', 'Mk82 500lb', 61), 'gbu54': (531, 'PylonTurret GBU54 x1', 'GBU-54 LJDAM', 288), 'harm': (554, 'PylonTurret HARM', 'AGM-88 HARM', 298),
    'hellfire4': (118, 'PylonTurret Hellfire', 'Hellfire', 164), 'hellfire4v': (125, 'PylonTurret AH1W Hellfire', 'Hellfire', 164), 'tow4': (835, 'PylonTurret TOW x4', 'TOW-2', 2000454),
    'tow2': (834, 'PylonTurret TOW x2', 'TOW-2', 2000454), 'apkwsL': (213, 'LeftPylonTurret Hydra APKWS x7', 'Hydra APKWS', 45), 'apkwsR': (722, 'RightPylonTurret Hydra APKWS x7', 'Hydra APKWS', 45),
    'hydraL': (93, 'LeftPylonTurret Hydra x19', 'Hydra', 17), 'hydraR': (720, 'RightPylonTurret Hydra x19', 'Hydra', 17), 'stinger2': (486, 'PylonTurret Stinger ATAS', 'AIM-92 Stinger', 18),
    'gun19': (163, 'PylonTurret GAU19B AH6', 'GAU-19B', None), 'gun17': (161, 'PylonTurret GAU17 AH6', 'GAU-17', None),
}
# pylons of uk_sas_1224: key: (weapon's HUDName, rounds on it, part of the pylon's name)
BRITISH = {
    'meteor': ('Meteor', 1, 'AMRAAM x1'), 'meteor_tip': ('Meteor', 1, 'AMRAAM Wingtip'), 'meteor2': ('Meteor', 2, 'AMRAAM x2'), 'asraam': ('ASRAAM', 1, 'AIM9 x1'), 'asraam_tip': ('ASRAAM', 1, 'AIM9 Wingtip'),
    'brim3': ('Brimstone 3', 3, 'AGM65 x3'), 'brim4': ('Brimstone 3', 4, 'Hellfire'), 'paveway': ('Paveway IV', 1, 'GBU54 x1'), 'spear3': ('SPEAR 3', 3, 'GBU53'), 'spear6': ('SPEAR 3', 6, 'GBU53'),
    'spear4': ('SPEAR 3', 4, 'GBU53'), 'storm': ('Storm Shadow', 1, 'JSM'), 'fcasw': ('FC/ASW', 1, 'JSM'), 'crv7L': ('CRV-7', 19, 'LeftPylon'), 'crv7R': ('CRV-7', 19, 'RightPylon'),
    'martletL': ('Martlet', 5, 'LeftPylon'), 'martletR': ('Martlet', 5, 'RightPylon'),
}
# weapon family: price of so many. A package costs the sum.
# Planes, after the China packages (26 Dec 2026; what a package costs there less its air-to-air missiles, which are 25 for two PL-10 and 45 for two PL-15):
#   family    numbers of the round         China's round with these numbers    there                                   here, each
#   lgb500    damage 26, radius 48         LS-6 250kg (28, 50)                 8 for 60 (J-20S)                        10
#   lgb1000   36, 60                       LS-6 500kg (36, 60)                 4 for 60 (J-35, J-16, J-20S)            15
#   lgb2000   56, 75                       LS-6 1000kg (56, 75)                2 for 60 (J-35, J-20S, MD-22)           30
#   jassm     Storm Shadow, SCALP-EG, Taurus: the JASSM's numbers and the base game's price, two for 130 on the F-15EX and the F-117 (Virgil 28 Dec 2026, V282, on Osama's "decide yourself")
#   cruise    70, penetration 250          YJ-15 (70, 250, faster), CJ-10K     4 for 165 (J-16), 6 for 225 (H-6K)      40
#   fcasw     the same at twice the speed  YJ-12 (70, 250, speed 1000)         4 for 195 (H-6K)                        55
#   bomb500   26, 48                       250 kg bomb (28, 50)                8 for 40 (J-10C)                        5
#   bomb1000  36, 60                       500 kg bomb (38, 65)                4 for 30 (J-16)                         10
#   cluster   8.5, penetration 400         GB-6 (the same numbers)             2 for 50 (J-10C, GJ-11)                 25
#   arm       range 4000                   YJ-91, LD-8A                        4 for 50 to 65 (J-15D, J-16D, J-35)     15 to 20
#   amraam    range 4000                   PL-12 (4000)                        4 for 70, 6 for 105 (J-35, J-20)        17.5
#   meteor    range 5000                   PL-15, PL-16 (4500)                 2 for 45, 4 for 90, 6 for 135           30 each (Osama 28 Dec 2026 21:20: "you under priced the meteor loadouts"; the number by Virgil, V234 and V237: the game's R-37 and AIM-260 are 2 for 60)
#   ir, micaem, brim (Brimstone 3 is 60 for three; KD-88 and GB-6 are 20 to 40 each), spear, maverick, crv7p: as they were, already at China's level
# The ROC planes use this table too (tools/roc/osama_china_prices_1226.py, Osama 26 Dec 2026 19:27: "Do it for ROC planes and load outs too"). Their families:
#   maverick  AGM-65H                      KD-88 (the same numbers)            6 with two PL-10 180 (J-10B), 4: 105    25
#   glide     JSOW                         GB-6 (the same numbers)             2 for 50                                25
#   antiship  AGM-84                       YJ-83K, Kh-31A (the same numbers)   4 for 135 to 165 (J-15, H-6K)           35
#   akf       Wan Chien                    AKF-98A (smaller blast)             2 for 65 to 75 (J-10C, GJ-11, J-16D)    35
#   pl15      TC-3, range 4500             PL-15, PL-16 (4500)                 4 for 90                                22.5
#   bomb2000  Mk84, 56                     1000 kg bomb (the same numbers)     4 with two PL-9 60 (J-8D)               12.5
#   no round of China to compare with: sparrow (AIM-7M, range 3000: as the MICA EM), cbu78 (half the GB-6's penetration and damage, not guided: 10),
#   napalm (BLU-1, 40 damage, 500 range: as the 500 kg bomb, 7.5), fae (Qingyun FAE: its 70 for two stays)
PRICE = {
    'ir': {2: 25, 4: 40, 6: 55}, 'amraam': {2: 35, 4: 70, 6: 105, 8: 140}, 'bomb1000': {4: 40}, 'cluster': {2: 50}, 'micaem': {2: 25, 4: 45, 6: 65}, 'meteor': {2: 60, 3: 90, 4: 120, 6: 180}, 'cruise': {1: 40, 2: 80}, 'jassm': {1: 65, 2: 130}, 'fcasw': {2: 110}, 'lgb500': {2: 20, 4: 40, 6: 60, 8: 75}, 'lgb1000': {2: 30},
    'lgb2000': {1: 30, 2: 60, 4: 120}, 'bomb500': {2: 10, 4: 20, 12: 60}, 'brim': {3: 60, 6: 100, 9: 140}, 'spear': {6: 90, 8: 120, 12: 180}, 'arm': {2: 40, 4: 60, 5: 75, 6: 85}, 'maverick': {2: 50, 4: 105, 6: 155}, 'crv7p': {38: 30, 72: 55, 76: 55},
    'glide': {4: 100}, 'antiship': {4: 140}, 'akf': {2: 70}, 'pl15': {4: 90}, 'bomb2000': {4: 50}, 'sparrow': {2: 25}, 'cbu78': {10: 100}, 'napalm': {4: 30}, 'fae': {2: 70},
    'brimh': {8: 120, 16: 240}, 'hellfire': {8: 90, 16: 180}, 'pars': {8: 100}, 'wire': {4: 30, 8: 45}, 'as11': {4: 20}, 'aamh': {4: 50}, 'rockets': {14: 15, 24: 15, 38: 30, 44: 35, 68: 50, 76: 60},
    'martlet': {10: 15, 20: 30}, 'gun': {400: 10},
}
FAMILY = {'aim9_tip': 'ir', 'amraam': 'amraam', 'pwii': 'lgb1000', 'mk13': 'bomb1000', 'bl755': 'cluster', 'snebp': 'crv7p', 'iris_tip': 'ir', 'micair_tip': 'ir', 'asraam': 'ir', 'asraam_tip': 'ir', 'aim9': 'ir', 'micaem': 'micaem', 'meteor': 'meteor', 'meteor_tip': 'meteor', 'meteor2': 'meteor', 'scalp': 'jassm',
          'taurus': 'jassm', 'storm': 'jassm', 'fcasw': 'fcasw', 'aasm3': 'lgb500', 'gbu49': 'lgb500', 'gbu54': 'lgb500', 'paveway': 'lgb500', 'gbu48': 'lgb1000', 'aasm1000': 'lgb2000', 'gbu50': 'lgb2000',
          'gbu24': 'lgb2000', 't25x3': 'bomb500', 'mk82': 'bomb500', 'mk82x2': 'bomb500', 'brim3': 'brim', 'spear3': 'spear', 'spear4': 'spear', 'spear6': 'spear', 'harm': 'arm', 'aargm': 'arm', 'alarm': 'arm',
          'maverick': 'maverick', 'crv7p': 'crv7p', 'brim4': 'brimh', 'hellfire4': 'hellfire', 'hellfire4v': 'hellfire', 'pars4': 'pars', 'hot4': 'wire', 'tow4': 'wire', 'tow2': 'wire', 'as11': 'as11', 'mistral2': 'aamh',
          'stinger2': 'aamh', 'crv7L': 'rockets', 'crv7R': 'rockets', 'sneb22L': 'rockets', 'sneb22R': 'rockets', 'sneb12L': 'rockets', 'sneb12R': 'rockets', 'apkwsL': 'rockets', 'apkwsR': 'rockets',
          'hydraL': 'rockets', 'hydraR': 'rockets', 'martletL': 'martlet', 'martletR': 'martlet', 'gun19': 'gun', 'gun17': None}
# a pair of pylons of the F-16 body: tips 7+8, outer 5+6, middle 3+4, inner 1+2
F16 = {'tip': (7, 8), 'out': (5, 6), 'mid': (3, 4), 'in': (1, 2), 'left': (1,)}
# F-15E body: rails 1+2, wing 5+6, belly 13+14 and 17+18, centre 19
F15 = {'rail': (1, 2), 'wing': (5, 6), 'belly': (13, 14), 'belly2': (17, 18), 'centre': (19,)}
AV8 = {'out': (5, 6), 'mid': (3, 4), 'in': (1, 2)}
BAY_A = {'bay': (1, 2), 'side': (3, 4), 'tip': (5, 6)}        # F-35A and F-22: bays, the missile beside them, the side bays (F-22 only)
BAY_B = {'bay': (0, 1), 'side': (2, 3)}                        # F-35B
HELI = {'inL': (1,), 'inR': (2,), 'outL': (3,), 'outR': (4,), 'in': (1, 2), 'out': (3, 4), 'tip': (5, 6)}
AH6 = {'L': (3,), 'R': (2,), 'guns': (0, 1)}
UH1 = {'L': (2,), 'R': (3,)}


def rk(where, name): return {where + 'L': name + 'L', where + 'R': name + 'R'}   # rocket pods have a left and a right launcher


# unit: (positions on the body, points the package fills, turrets fixed on some of them, option fields, slots that stay (part of the name), packages: (name, picture, CMO loadout, {place: pylon}))
AIRCRAFT = {
    # CMO 5701 Mirage 2000D RMV, 2022
    'FR Mirage 2000D RMV': (F16, range(1, 10), {}, {'MobilityId': 136}, (), [
        ('Standoff strike (SCALP-EG)', 'JSM', 30536, {'tip': 'micair_tip', 'left': 'scalp'}),
        ('Light strike (GBU-49)', 'GBU54', 30540, {'tip': 'micair_tip', 'mid': 'gbu49'}),
        ('Heavy strike (GBU-50)', 'GBU56', 30543, {'tip': 'micair_tip', 'left': 'gbu50'}),
        ('Light strike (Mk.82 500lb)', 'MK82_BOMB', 30537, {'tip': 'micair_tip', 'mid': 'mk82x2'}),
        ('CAS (GBU-49, Mk.82 500lb)', 'GBU54', 30542, {'tip': 'micair_tip', 'in': 'gbu49', 'mid': 'mk82'})]),
    # CMO 5275 Rafale C F4-2, 2024
    'FR Rafale C': (F16, range(1, 10), {}, {'MobilityId': 136}, (), [
        ('Heavy CAP (Meteor)', 'AMRAAM_MISSILE', 29352, {'tip': 'micair_tip', 'out': 'micaem', 'mid': 'meteor', 'in': 'meteor'}),
        ('Light CAP (MICA EM)', 'AMRAAM_MISSILE', 29354, {'tip': 'micair_tip', 'out': 'micaem', 'mid': 'micaem'}),
        ('Light strike (AASM Hammer 250)', 'GBU54', 29342, {'tip': 'micair_tip', 'out': 'micaem', 'mid': 'aasm3'}),
        ('Heavy strike (AASM Hammer 1000)', 'GBU56', 29376, {'tip': 'micair_tip', 'out': 'micaem', 'in': 'aasm1000'}),
        ('Heavy strike (250 kg bomb)', 'MK82_BOMB', 29350, {'tip': 'micair_tip', 'out': 'micaem', 'mid': 't25x3', 'in': 't25x3'}),
        ('Standoff strike (SCALP-EG)', 'JSM', 29346, {'tip': 'micair_tip', 'out': 'micaem', 'in': 'scalp'})]),
    # CMO 8261 Eurofighter, Germany 2026; SEAD: 6906 Eurofighter EK, 2024. CMO has the Brimstone 2; here it is uk_sas_1224's Brimstone 3
    'DE Eurofighter Typhoon': (F16, range(1, 10), {}, {'MobilityId': 136}, (), [
        ('Heavy CAP (Meteor)', 'AMRAAM_MISSILE', 17283, {'tip': 'iris_tip', 'out': 'meteor', 'mid': 'meteor', 'in': 'meteor'}),
        ('Light CAP (Meteor)', 'AMRAAM_MISSILE', 17284, {'tip': 'iris_tip', 'out': 'meteor', 'mid': 'meteor'}),
        ('Light strike (GBU-49)', 'GBU54', 31012, {'tip': 'iris_tip', 'mid': 'gbu49', 'in': 'gbu49'}),
        ('Heavy strike (GBU-48)', 'GBU55', 17288, {'tip': 'iris_tip', 'out': 'meteor', 'in': 'gbu48'}),
        ('Anti-armor (Brimstone 3)', 'AGM_65_MISSILE', 33820, {'tip': 'iris_tip', 'out': 'meteor', 'mid': 'brim3'}),
        ('Light SEAD (AGM-88E AARGM)', 'AGM88_HARM', 33319, {'tip': 'iris_tip', 'out': 'meteor', 'mid': 'meteor', 'in': 'aargm'}),
        ('Standoff strike (Taurus KEPD 350)', 'JSM', 33399, {'tip': 'iris_tip', 'out': 'meteor', 'in': 'taurus'})]),
    # CMO 7610 Tornado IDS and 7611 Tornado ECR, Germany 2025
    'TEST DE Tornado IDS': (F15, range(1, 20), {}, {'MobilityId': 197, 'Ability1Id': 52, 'Ability2Id': 100}, (), [
        ('Heavy SEAD (AGM-88E AARGM)', 'AGM88_HARM', 34932, {'rail': 'iris_tip', 'wing': 'aargm', 'belly': 'aargm'}),
        ('Light SEAD (AGM-88)', 'AGM88_HARM', 19198, {'rail': 'iris_tip', 'wing': 'harm'}),
        ('Anti-armor (AGM-65 Maverick)', 'AGM_65_MISSILE', 19197, {'rail': 'iris_tip', 'wing': 'maverick'}),
        ('Light strike (GBU-54)', 'GBU54', 19204, {'rail': 'iris_tip', 'belly': 'gbu54'}),
        ('Heavy strike (GBU-24)', 'GBU56', 19203, {'rail': 'iris_tip', 'belly': 'gbu24'}),
        ('Standoff strike (Taurus KEPD 350)', 'JSM', 19209, {'rail': 'iris_tip', 'belly': 'taurus'})]),
    # CMO 8272 Typhoon FGR.4, 2026. The two SPEAR 3 loads and their order are Osama's (24 Dec 20:37)
    'UK Typhoon FGR4': (F16, range(1, 10), {}, {'MobilityId': 136}, (), [
        ('Heavy CAP (Meteor)', 'AMRAAM_MISSILE', 771, {'tip': 'asraam_tip', 'out': 'meteor', 'mid': 'meteor', 'in': 'meteor'}),
        ('Light CAP (Meteor)', 'AMRAAM_MISSILE', 769, {'tip': 'asraam_tip', 'out': 'meteor', 'mid': 'meteor'}),
        ('Light strike (Paveway IV)', 'GBU54', 4363, {'tip': 'asraam_tip', 'out': 'meteor', 'in': 'paveway'}),
        ('Anti-armor (Brimstone 3)', 'AGM_65_MISSILE', 4358, {'tip': 'asraam_tip', 'out': 'meteor', 'mid': 'brim3'}),
        ('Light strike (SPEAR 3)', 'GBU53', 26133, {'tip': 'asraam_tip', 'out': 'meteor', 'mid': 'spear3'}),
        ('Heavy strike (SPEAR 3)', 'GBU53', 26134, {'tip': 'asraam_tip', 'out': 'meteor', 'mid': 'spear6'}),
        ('Standoff strike (Storm Shadow)', 'JSM', 4349, {'tip': 'asraam_tip', 'out': 'meteor', 'in': 'storm'})]),
    # CMO 5869 F-35A, United Kingdom 2027. Internal bays only: the base game's F-35 has no wingtip points, and the ones of the 0.6 dev.52 test were never confirmed in a game
    # (check_mount_weapons.py), so CMO's loads with ASRAAM on the wingtips are left out
    'UK F-35A Lightning': (BAY_A, range(1, 5), {}, {}, (), [
        ('Heavy CAP (Meteor)', 'AMRAAM_MISSILE', 31534, {'bay': 'meteor2', 'side': 'meteor'}),
        ('Light strike (Paveway IV)', 'GBU54', 31527, {'bay': 'paveway', 'side': 'meteor'}),
        ('Anti-armor (Brimstone 3)', 'AGM_65_MISSILE', 31521, {'bay': 'brim3', 'side': 'meteor'}),
        ('Standoff strike (SPEAR 3)', 'GBU53', 31529, {'bay': 'spear4', 'side': 'meteor'})]),
    # CMO 6968 F-35B Block 4, 2030. 19493: the load in the bays, without its four bombs under the wings
    'UK F-35B Lightning': (BAY_B, range(0, 4), {}, {}, (), [
        ('Light CAP (Meteor)', 'AMRAAM_MISSILE', 1373, {'bay': 'meteor', 'side': 'meteor'}),
        ('Light strike (Paveway IV)', 'GBU54', 19495, {'bay': 'paveway', 'side': 'meteor'}),
        ('Light strike (Paveway IV, ASRAAM)', 'GBU54', 19493, {'bay': 'paveway', 'side': 'asraam'}),
        ('Standoff strike (SPEAR 3)', 'GBU53', 26132, {'bay': 'spear4', 'side': 'meteor'})]),
    # not in CMO (a plane of 2035): the bay loads it had since 24 Dec
    'UK Tempest': (BAY_A, range(1, 7), {}, {}, (), [
        ('Heavy CAP (Meteor)', 'AMRAAM_MISSILE', 0, {'bay': 'meteor2', 'side': 'meteor', 'tip': 'asraam'}),
        ('Light strike (Paveway IV)', 'GBU54', 0, {'bay': 'paveway', 'side': 'meteor', 'tip': 'asraam'}),
        ('Heavy strike (SPEAR 3)', 'GBU53', 0, {'bay': 'spear4', 'side': 'meteor', 'tip': 'asraam'}),
        ('Standoff strike (FC/ASW)', 'JSM', 0, {'bay': 'fcasw', 'side': 'meteor', 'tip': 'asraam'})]),
    # CMO 3810 Tornado GR.4, 2016; ALARM: 2543, 2011
    'UK Tornado GR4': (F15, range(1, 20), {}, {'MobilityId': 197, 'Ability1Id': 52, 'Ability2Id': 100}, (), [
        ('Standoff strike (Storm Shadow)', 'JSM', 19240, {'rail': 'asraam_tip', 'belly': 'storm'}),
        ('Anti-armor (Brimstone 3)', 'AGM_65_MISSILE', 19249, {'rail': 'asraam_tip', 'wing': 'brim3', 'centre': 'brim3'}),
        ('Multirole (Brimstone 3, Paveway IV)', 'AGM_65_MISSILE', 19250, {'rail': 'asraam_tip', 'belly': 'paveway', 'centre': 'brim3'}),
        ('Light strike (Paveway IV)', 'GBU54', 19237, {'rail': 'asraam_tip', 'belly': 'paveway'}),
        ('Heavy strike (Paveway IV)', 'GBU54', 32054, {'rail': 'asraam_tip', 'belly': 'paveway', 'belly2': 'paveway'}),
        ('Heavy SEAD (ALARM)', 'AGM88_HARM', 9940, {'rail': 'asraam_tip', 'belly': 'alarm', 'belly2': 'alarm', 'centre': 'alarm'}),
        # Osama 29 Dec 2026 03:22, bringing the card back: "give them SEAD". Two ALARM under the body; last in the list, so that no number of an older package moves
        ('Light SEAD (ALARM)', 'AGM88_HARM', 0, {'rail': 'asraam_tip', 'belly': 'alarm'})]),
    # CMO 1097 Harrier GR.9A, 2008. No gun, as the real one: the belly stays empty
    'UK Harrier GR9A': (AV8, range(1, 8), {0: 215}, {'MobilityId': 58}, (), [
        ('Light strike (Paveway IV)', 'GBU54', 1361, {'out': 'aim9', 'in': 'paveway'}),
        ('Heavy strike (Paveway IV)', 'GBU54', 19242, {'mid': 'paveway', 'in': 'paveway'}),
        ('Anti-armor (AGM-65 Maverick)', 'AGM_65_MISSILE', 1624, {'out': 'aim9', 'in': 'maverick'}),
        ('CAS (CRV-7)', 'HYDRA_x19_PYLON', 27336, {'mid': 'crv7p'}),
        ('CAS (CRV-7, Paveway IV)', 'HYDRA_x19_PYLON', 19243, {'mid': 'crv7p', 'in': 'paveway'})]),
    # CMO 2910 Hawk T.1A, 1983 to 2022 (the Hawk T.2 of CMO, 2909, is an unarmed trainer). The Paveway IV is a what-if
    'UK Hawk T2': (F16, range(1, 10), {}, {'MobilityId': 159}, (), [
        ('CAS (SNEB 68 mm)', 'HYDRA_x19_PYLON', 33419, {'mid': 'snebp', 'in': 'snebp'}),
        ('Light CAP (AIM-9)', 'AIM_9X_MISSILE', 15102, {'out': 'aim9'}),
        ('Light strike (Paveway IV)', 'GBU54', 0, {'out': 'aim9', 'in': 'paveway'})]),
    # CMO 1290 Jaguar GR.3A, 2000 to 2007. The Sidewinders sit over the wings, here on the tips
    'UK Jaguar GR3A': (F16, range(1, 10), {}, {'MobilityId': 136}, (), [
        ('Light strike (Paveway II 1000lb)', 'GBU55', 15174, {'tip': 'aim9_tip', 'in': 'pwii'}),
        ('Heavy strike (GBU-24)', 'GBU56', 15176, {'tip': 'aim9_tip', 'in': 'gbu24'}),
        ('Heavy strike (Mk.13 1000lb)', 'MK83_BOMB', 15177, {'tip': 'aim9_tip', 'mid': 'mk13', 'in': 'mk13'}),
        ('Anti-armor (BL-755)', 'CBU_87', 15173, {'tip': 'aim9_tip', 'in': 'bl755'}),
        ('CAS (CRV-7)', 'HYDRA_x19_PYLON', 15175, {'tip': 'aim9_tip', 'in': 'crv7p'})]),
    # CMO 3626 Typhoon F.2, 2006, Tranche 1: air to air only, no Meteor
    'UK Typhoon F2': (F16, range(1, 10), {}, {'MobilityId': 136}, (), [
        ('Light CAP (AIM-120)', 'AMRAAM_MISSILE', 772, {'tip': 'asraam_tip', 'out': 'amraam', 'mid': 'amraam'}),
        ('Heavy CAP (AIM-120)', 'AMRAAM_MISSILE', 773, {'tip': 'asraam_tip', 'out': 'amraam', 'mid': 'amraam', 'in': 'amraam'}),
        ('Heavy CAP (AIM-120, ASRAAM)', 'AMRAAM_MISSILE', 13971, {'tip': 'asraam_tip', 'out': 'asraam', 'mid': 'amraam', 'in': 'amraam'})]),
    # CMO 359 Tigre HAD, 2014. Mistral on the wingtips
    'TEST FR Tiger HAD': (HELI, range(1, 7), {}, {}, (), [
        ('Heavy anti-armor (Hellfire, Mistral)', 'HELLFIRE_X4', 1960, {'in': 'hellfire4v', 'tip': 'mistral2'}),
        ('Heavy anti-armor (Hellfire)', 'HELLFIRE_X4', 19723, {'in': 'hellfire4v'}),
        ('Multirole (Hellfire, SNEB 68 mm)', 'HELLFIRE_X4', 19727, {'in': 'hellfire4v', **rk('out', 'sneb12')}),
        ('Fire support (SNEB 68 mm, Mistral)', 'HYDRA_x19_PYLON', 1965, {**rk('in', 'sneb22'), 'tip': 'mistral2'}),
        ('Fire support (SNEB 68 mm)', 'HYDRA_x19_PYLON', 1964, {**rk('in', 'sneb22'), **rk('out', 'sneb12')})]),
    # CMO 324 Tigre HAP, 2009: the support and escort helicopter has no anti-tank missile
    'TEST FR Tiger HAP': (HELI, range(1, 5), {}, {}, (), [
        ('Air escort (Mistral, SNEB 68 mm)', 'STINGER_x2_WINGTIP', 1965, {**rk('in', 'sneb22'), 'out': 'mistral2'}),
        ('Fire support (SNEB 68 mm)', 'HYDRA_x19_PYLON', 1964, {**rk('in', 'sneb22'), **rk('out', 'sneb12')})]),
    # CMO 309 Tiger UHT ASGARD, 2012
    'TEST DE Tiger UHT': (HELI, range(1, 7), {}, {}, (), [
        ('Heavy anti-armor (PARS 3 LR)', 'HELLFIRE_X4', 31550, {'in': 'pars4', 'tip': 'stinger2'}),
        ('Heavy anti-armor (HOT 3)', 'TOW_X4_PYLON', 1958, {'in': 'hot4', 'tip': 'stinger2'}),
        ('Fire support (Hydra)', 'HYDRA_x19_PYLON', 1966, {**rk('in', 'hydra'), 'tip': 'stinger2'})]),
    # CMO 4842 Apache AH.Mk.2, 2022: its JAGM is the Brimstone 3 of uk_sas_1224. CMO has no air-to-air missile on it (its eleven loads are Hellfire, JAGM, CRV-7 and
    # APKWS); the Hellfire loads are the Apache AH1's here. Osama 26 Dec 2026 18:1x: "aren't there stinger loadouts for the UK apache? I feel like we're missing loadouts":
    # the two light loads of CMO, and a what-if: the Stingers on the wingtips that the base game's AH-64E has and that CMO gives the AH-64E of other countries
    'UK Apache AH-64E': (HELI, range(1, 7), {}, {'Ability1Id': 2000767}, (), [
        ('Multirole (Brimstone 3, CRV-7)', 'HELLFIRE_X4', 30358, {'out': 'brim4', **rk('in', 'crv7')}),
        ('Multirole (Brimstone 3, APKWS)', 'HELLFIRE_X4', 32893, {'out': 'brim4', **rk('in', 'apkws')}),
        ('Heavy anti-armor (Brimstone 3)', 'HELLFIRE_X4', 30359, {'in': 'brim4', 'out': 'brim4'}),
        ('Fire support (CRV-7)', 'HYDRA_x19_PYLON', 30353, {**rk('in', 'crv7'), **rk('out', 'crv7')}),
        ('Light anti-armor (Brimstone 3)', 'HELLFIRE_X4', 30360, {'out': 'brim4'}),
        ('Light fire support (CRV-7)', 'HYDRA_x19_PYLON', 30357, rk('in', 'crv7')),
        ('Air escort (Stinger, Brimstone 3)', 'STINGER_x2_WINGTIP', 0, {'out': 'brim4', 'tip': 'stinger2'})]),
    # CMO 2044 Apache AH.Mk.1, 2010
    'UK Apache AH1': (HELI, range(1, 5), {}, {}, (), [
        ('Multirole (Hellfire, CRV-7)', 'HELLFIRE_X4', 217, {'out': 'hellfire4', **rk('in', 'crv7')}),
        ('Light anti-armor (Hellfire)', 'HELLFIRE_X4', 25865, {'out': 'hellfire4'}),
        ('Heavy anti-armor (Hellfire)', 'HELLFIRE_X4', 4797, {'in': 'hellfire4', 'out': 'hellfire4'}),
        ('Fire support (CRV-7)', 'HYDRA_x19_PYLON', 523, {**rk('in', 'crv7'), **rk('out', 'crv7')})]),
    # CMO 6786 Wildcat HMA.2, 2026
    'UK Wildcat HMA2': (HELI, range(1, 5), {}, {}, (), [
        ('Heavy multirole (Martlet)', 'HYDRA_x7_PYLON', 33116, {**rk('in', 'martlet'), **rk('out', 'martlet')}),
        ('Light multirole (Martlet)', 'HYDRA_x7_PYLON', 21690, {**rk('in', 'martlet')})]),
    # CMO 3373 lists no weapons on the Wildcat AH.1; the two rocket loads it had stay, the door guns keep their slot
    'UK Wildcat AH1': (UH1, (2, 3), {}, {}, ('Pintle',), [
        ('Custom_Option_Empty', 'EMPTY', 3373, {}),
        ('Fire support (APKWS)', 'HYDRA_x7_PYLON', 0, {'L': 'apkwsL', 'R': 'apkwsR'}),
        ('Fire support (CRV-7)', 'HYDRA_x19_PYLON', 0, {'L': 'crv7L', 'R': 'crv7R'})]),
    # CMO 1556 Lynx AH.7, 1994: eight TOW is its only load. The rockets are not in CMO
    'TEST UK Lynx AH': (HELI, range(1, 7), {}, {}, (), [
        ('Heavy anti-armor (TOW-2)', 'TOW_X4_PYLON', 3514, {'in': 'tow4'}),
        ('Light anti-armor (TOW-2)', 'TOW_X2_PYLON', 0, {'in': 'tow2'}),
        ('Fire support (CRV-7)', 'HYDRA_x19_PYLON', 0, rk('in', 'crv7'))]),
    # CMO 1115 Scout AH.1, 1962: four AS.11. The gun pods are the ones it had
    'TEST UK Scout AH.1': (AH6, range(0, 4), {0: 161, 1: 161}, {}, (), [
        ('Anti-armor (AS.11)', 'TOW_X2_PYLON', 1698, {'L': 'as11', 'R': 'as11'}),
        ('Fire support (12.7 mm gun pod)', 'GAU19', 0, {'L': 'gun19', 'R': 'gun19'})]),
}
# Prices (26 Dec 2026; against planes of the released specs only, see uk_sas_1224.UNITS): Tornado GR4 160 as the F-111F and the F-15E (Su-24M2 150); Harrier GR9A 60 as the AV-8B it is a copy of (it was 90); Hawk T2 60 as the L-39 and
# the Yak-130 (was 50); Jaguar GR3A 95 as the A-10C; Typhoon F2 130, an older air defence fighter between the J-11BS (125) and the Su-27SM (135) (was 150).
# name: (HUDName, parent, cost, cards, gun and flight). No parent is DLC (ContentMembership -1). 'aden': the 30 mm ADEN in place of the parent's gun; 'flies': the mobility row it links instead
NEW_UNITS = {'UK Tornado GR4': ('Tornado GR4', 'TEST DE Tornado IDS', 160, 2, {}), 'UK Harrier GR9A': ('Harrier GR9A', 'AV-8B Night attack', 60, 2, {}),
             'UK Hawk T2': ('Hawk T2', 'F-16C Fighting Falcon', 60, 2, {'aden': True, 'flies': 159, 'fields': {'Length': 12.0, 'Weight': 8000, 'AudioPreset': 'UNIT_SOUND_PRESET_AV-8B_HARRIER'}}),
             'UK Jaguar GR3A': ('Jaguar GR3A', 'F-16C Fighting Falcon', 95, 2, {'aden': True}), 'UK Typhoon F2': ('Typhoon F2', 'UK Typhoon FGR4', 130, 2, {})}
ADEN = (549, 'MainTurret F16', 241, 90)   # the F-16's gun mount with the base game's 30 mm GSh-30-1 (weapon, round) under the ADEN's name
# the basic ECM, the ECM with the pod, and the row that has the pod's 25 % as a basic ECM (F-16CJ); only the multiplier differs
ECM_BASE, ECM_POD, ECM_INSIDE = 2001409, 2001412, 2001426
INSIDE = ('FR Rafale C', 'DE Eurofighter Typhoon', 'UK Typhoon FGR4', 'UK Typhoon F2')
# the American missiles and bombs an aircraft really carries
AMERICAN = {'UK Harrier GR9A': {'Sidewinder'}, 'UK Hawk T2': {'Sidewinder'}, 'UK Jaguar GR3A': {'Sidewinder'}, 'UK Typhoon F2': {'AMRAAM'}}
GUNS = ('ADEN 30 mm', 'M61 20mm', 'GAU-22', 'M197 20mm', 'M230 30mm', 'GAU-17', 'GAU-21', 'M240')   # what is not hung on a pylon stays
FIELDS = [f'Turret{i}Id' for i in range(21)]


def apply(t, g, ok, rec):
    U, W, A, T, M, O = (t[k] for k in ('Units', 'WeaponsJson', 'AmmunitionsJson', 'TurretsJson', 'ModificationsJson', 'OptionsJson'))

    def rows(tab, **kw): return sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])
    byname = {u['Name']: i for i, u in U.items() if u}
    weapons_on = lambda tid: [r['WeaponId'] for r in rows('TurretWeaponsJson', TurretId=tid)]
    load = {}   # pylon key: (turret, weapon, round, how many)
    for key, (hud, n, part) in BRITISH.items():
        hit = sorted({(tid, w) for tid, x in T.items() if x and x['Name'].startswith('UK ') and part in x['Name'] for w in weapons_on(tid) if W[w]['HUDName'] == hud and W[w]['MagazineSize'] == n})
        ok(len(hit) == 1, (key, 'one pylon of uk_sas_1224', hit)); (tid, w), = hit
        a = {r['AmmunitionId'] for r in rows('WeaponAmmunitionsJson', WeaponId=w)}; ok(len(a) == 1, (key, 'one round', a)); load[key] = (tid, w, a.pop(), n)
    british = {A[a]['HUDName']: a for _, _, a, _ in load.values()}
    for key, (tid, name, hud, rnd) in GAME.items():
        w = weapons_on(tid); ok(T[tid]['Name'].strip() == name and len(w) == 1 and W[w[0]]['HUDName'] == hud, (key, 'pylon of the game', T[tid]['Name'], w))
        if rnd is None: rnd = min(r['AmmunitionId'] for r in rows('WeaponAmmunitionsJson', WeaponId=w[0]))
        load[key] = (tid, w[0], rnd, W[w[0]]['MagazineSize'])
    ammo = {}
    for key, (src, name, hud, fields) in ROUNDS.items():
        src = british[src] if isinstance(src, str) else src
        ok(src in A, (key, 'round to copy', src)); ammo[key] = g.add('AmmunitionsJson', A[src], {'Name': f'EU {hud} ({A[src]["Name"].strip()})', 'HUDName': hud, **fields})
    for key, (tid, name, rnd, n) in PYLONS.items():
        w = weapons_on(tid); ok(T[tid]['Name'].strip() == name and len(w) == 1, (key, 'pylon to copy', T[tid]['Name'], w)); hud = ROUNDS[rnd][2]
        nw = g.add('WeaponsJson', W[w[0]], {'Name': f'EU {hud} x{n} ({W[w[0]]["Name"].strip()})', 'HUDName': hud, 'MagazineSize': n}); nt = g.add('TurretsJson', T[tid], {'Name': f'EU {name} {hud}'})
        for r in rows('TurretWeaponsJson', TurretId=tid): g.add('TurretWeaponsJson', r, {'TurretId': nt, 'WeaponId': nw})
        load[key] = (nt, nw, ammo[rnd], n)

    card = rows('SpecializationAvailabilitiesJson', UnitId=byname['UK Typhoon FGR4'], SpecializationId=SPEC_SAS)[0]
    aden = None
    for name, (hud, parent, cost, cards, other) in NEW_UNITS.items():
        p = byname[parent]; ok(name not in byname and U[p]['ContentMembership'] == -1, (name, 'name free, parent not DLC', parent)); d = dict(U[p]); d.pop('Id')
        d.update({'Name': name, 'HUDName': hud, 'Cost': cost, 'OriginalCost': 0, 'Description': None, 'OriginalName': None, 'DisplayInArmory': True, 'CountryId': EURO, **other.get('fields', {})})
        uid = byname[name] = g.add('Units', d)
        for tab in ('UnitArmorsJson', 'UnitPropulsionsJson', 'UnitAbilitiesJson', 'SensorUnitsJson', 'TurretUnitsJson', 'WeaponAmmunitionsJson'):
            for r in rows(tab, UnitId=p): g.add(tab, r, {'UnitId': uid})
        for m in rows('ModificationsJson', UnitId=p):
            nm = g.add('ModificationsJson', m, {'UnitId': uid})
            for o in rows('OptionsJson', ModificationId=m['Id']): g.add('OptionsJson', o, {'ModificationId': nm, **({'MobilityId': other['flies']} if other.get('flies') and o.get('MobilityId') else {})})
        if other.get('flies'):
            up = rows('UnitPropulsionsJson', UnitId=uid); ok(t['MobilityJson'][other['flies']]['IsDefault'], (name, 'basic mobility row')); g.put('UnitPropulsionsJson', up[0]['Id'], {'MobilityId': other['flies']})
            for r in up[1:]: g.remove('UnitPropulsionsJson', r['Id'])
        if other.get('aden'):
            tid, tname, w, a = ADEN
            if not aden:
                ok(T[tid]['Name'] == tname and W[w]['HUDName'] == 'GSh-30-1' and rows('WeaponAmmunitionsJson', WeaponId=w, AmmunitionId=a), 'ADEN: gun mount, gun and round to copy')
                aden = (g.add('TurretsJson', T[tid], {'Name': 'EU MainTurret F16 ADEN'}), g.add('WeaponsJson', W[w], {'Name': 'EU PlaneGun 30 ADEN', 'HUDName': 'ADEN 30 mm'}), g.add('AmmunitionsJson', A[a], {'Name': 'EU ADEN 30 mm', 'HUDName': 'ADEN 30 mm'}))
                g.add('TurretWeaponsJson', rows('TurretWeaponsJson', TurretId=tid)[0], {'TurretId': aden[0], 'WeaponId': aden[1]})
            gun, = weapons_on(tid)
            g.put('TurretUnitsJson', rows('TurretUnitsJson', UnitId=uid, TurretId=tid)[0]['Id'], {'TurretId': aden[0]})
            g.put('WeaponAmmunitionsJson', rows('WeaponAmmunitionsJson', UnitId=uid, WeaponId=gun)[0]['Id'], {'WeaponId': aden[1], 'AmmunitionId': aden[2], 'Quantity': W[aden[1]]['MagazineSize']})
        g.add('SpecializationAvailabilitiesJson', card, {'UnitId': uid, 'MaxAvailabilityXp0': cards})

    out = {}
    for name, (place, points, fixed, fields, stay, packages) in AIRCRAFT.items():
        uid = byname[name]; old = [m for m in rows('ModificationsJson', UnitId=uid) if not any(s in m['Name'] for s in stay)]; ok(old and U[uid]['CountryId'] == EURO, (name, 'has pylon slots', U[uid]['CountryId']))
        opts = [o for m in old for o in rows('OptionsJson', ModificationId=m['Id'])]; tmpl = dict(opts[0]); mod = dict(old[0]); tu, wa = rows('TurretUnitsJson', UnitId=uid)[0], rows('WeaponAmmunitionsJson', UnitId=uid)[0]
        for f, v in fields.items(): ok(any(o.get(f) == v for o in opts), (name, f, v, 'an old option of the aircraft has it'))
        hung = {o[k] for o in opts for k in FIELDS if o.get(k)} - set(fixed.values()) - {EMPTY}
        for o in opts: g.remove('OptionsJson', o['Id'])
        for m in old: g.remove('ModificationsJson', m['Id'])
        for r in rows('TurretUnitsJson', UnitId=uid):   # a pylon no option hangs any more; the gun mounts and the empty pylon stay
            w = weapons_on(r['TurretId'])
            if r['TurretId'] in hung or (w and r['TurretId'] not in fixed.values() and all(W[x]['HUDName'] not in GUNS for x in w)): g.remove('TurretUnitsJson', r['Id'])
        keep = {w for r in rows('TurretUnitsJson', UnitId=uid) for w in weapons_on(r['TurretId'])} | {w for m in rows('ModificationsJson', UnitId=uid) for o in rows('OptionsJson', ModificationId=m['Id']) for k in FIELDS if o.get(k) for w in weapons_on(o[k])}
        for r in rows('WeaponAmmunitionsJson', UnitId=uid):
            if r['WeaponId'] not in keep: g.remove('WeaponAmmunitionsJson', r['Id'])
        nm = g.add('ModificationsJson', mod, {'UnitId': uid, 'Name': f'EU loadout {name}', 'UIName': 'Custom_Slot_Weapon_package', 'Order': 0}); have = {r['TurretId'] for r in rows('TurretUnitsJson', UnitId=uid)}; res = {}
        def hang(tid):
            if tid not in have: g.add('TurretUnitsJson', tu, {'UnitId': uid, 'TurretId': tid, 'Order': 0}); have.add(tid)
        hang(EMPTY)
        for n, (ui, picture, cmo, what) in enumerate(packages):
            at = {i: EMPTY for i in points}; at.update(fixed); count, named = {}, {}
            for where, key in what.items():
                tid, w, a, q = load[key]; hang(tid)
                if not rows('WeaponAmmunitionsJson', UnitId=uid, WeaponId=w): g.add('WeaponAmmunitionsJson', wa, {'UnitId': uid, 'WeaponId': w, 'AmmunitionId': a, 'Order': 0, 'Quantity': q})
                for i in place[where]:
                    ok(at.get(i, None) in (EMPTY, fixed.get(i)) and i in points, (name, ui, 'one pylon per point', i)); at[i] = tid
                    if FAMILY[key]: count[FAMILY[key]] = count.get(FAMILY[key], 0) + q
                    named[W[w]['HUDName']] = named.get(W[w]['HUDName'], 0) + q
            for f, q in count.items(): ok(q in PRICE[f], (name, ui, 'price of', q, f))
            cost = sum(PRICE[f][q] for f, q in count.items())
            g.add('OptionsJson', tmpl, {**{k: 0 for k in FIELDS}, **{f'Turret{i}Id': x for i, x in at.items()}, 'MobilityId': 0, **{f'Ability{i}Id': 0 for i in (1, 2, 3)}, **fields, 'ModificationId': nm, 'Name': f'EU {name} {ui}',
                                        'UIName': ui, 'Cost': cost, 'OptionPicture': picture, 'IsDefault': n == 0, 'Order': n})
            res[ui] = {'cost': cost, 'weapons': named, 'cmo_loadout': cmo}
        ok(len(res) == len(packages) and all(not W[w]['HUDName'] in ('Sidewinder', 'AMRAAM', 'Mk84 2000lb', 'CBU-78 Rockeye') or W[w]['HUDName'] in AMERICAN.get(name, ())
           for w in {r['WeaponId'] for r in rows('WeaponAmmunitionsJson', UnitId=uid)}), (name, 'no American missile or bomb left', sorted({W[r['WeaponId']]['HUDName'] for r in rows('WeaponAmmunitionsJson', UnitId=uid)})))
        used = {o[k] for o in rows('OptionsJson', ModificationId=nm) for k in FIELDS if o.get(k)}; ok(used <= have, (name, 'every pylon of a package is on the unit'))
        out[name] = {'unit': uid, 'cost': U[uid]['Cost'], 'packages': res}
    B = t['AbilitiesJson']; same = lambda a: {k: v for k, v in B[a].items() if k not in ('Id', 'Name', 'ECMAccuracyMultiplier')}
    ok(same(ECM_BASE) == same(ECM_INSIDE) and [B[a]['ECMAccuracyMultiplier'] for a in (ECM_BASE, ECM_POD, ECM_INSIDE)] == [.85, .75, .75], 'ECM rows: the built-in one is the basic one with the 25 % of the pod')
    for name in AIRCRAFT:
        ab = {r['AbilityId']: r['Id'] for r in rows('UnitAbilitiesJson', UnitId=byname[name])}
        if ECM_POD in ab: g.remove('UnitAbilitiesJson', ab[ECM_POD])   # no option brings the pod any more
        if name in INSIDE: g.put('UnitAbilitiesJson', ab[ECM_BASE], {'AbilityId': ECM_INSIDE})
    ok(all([r['AbilityId'] for r in rows('UnitAbilitiesJson', UnitId=byname[n])] == [ECM_INSIDE] for n in INSIDE), 'Rafale, Eurofighter and Typhoon: 25 % ECM built in')
    # no armed aircraft of the European specs is left with pylon slots
    left = sorted({U[m['UnitId']]['Name'] for m in M.values() if m and U.get(m['UnitId'], {}).get('CountryId') == EURO and U[m['UnitId']]['Type'] in (8, 16) and 'pylon' in (m.get('UIName') or '').lower()})
    ok(not left, ('a European aircraft still picks its pylons one by one', left))
    import uk_sas_1224
    heli = uk_sas_1224.helicopter_rounds(t, g, ok)   # last: the round takes the number after every other one of the block
    for name, x in heli.items(): ok(all(A[r['AmmunitionId']]['GroundRange'] == x['GroundRange'] for r in rows('WeaponAmmunitionsJson', UnitId=byname[name]) if W[r['WeaponId']]['HUDName'] == 'Brimstone 3'), (name, 'helicopter reach of the Brimstone 3'))
    rec['euro_packages_1225'] = out; rec['uk_sas']['helicopter_rounds'] = heli
    return {'aircraft': len(out), 'packages': sum(len(x['packages']) for x in out.values()), 'new_rounds': len(ammo), 'new_cards': sorted(NEW_UNITS)}
