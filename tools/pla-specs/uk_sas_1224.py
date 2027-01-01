"""United Kingdom: Special Air Service (Preview), spec 91: vehicles, helicopters and planes (Osama 24 Dec 2026 19:30 PST, Virgil's channel: "Can you make a UK
special air services that focuses on all the high tech of UK? And elite infantry. OP infantry"; "And planes"; "Again we want to have novel and interesting maybe
even hypothetical weapons"; "Drones aren't interesting"). The squads and the spec row are in eurocorp_infantry_1224.py; this module runs after it.

Every new unit is a full copy of a unit of the game (stand-in model, its armour, mobility, sensors and abilities), with British weapons put in place of the
American ones: the weapon, its round and the pylon are copied, renamed and retuned, the loadout options point at the copies. First proposal, nothing fired.
- Loadouts follow the CMO database (DB3K_519: Typhoon FGR.4 2026, F-35B Block 4, F-35A Meteor, Wildcat HMA.2; Osama 20:3x "did you do plane loadouts from CMO
  database?") as far as the stand-in airframes have the stations.
- Planes: Typhoon FGR4 (Meteor, ASRAAM, Brimstone 3, Paveway IV, SPEAR 3, Storm Shadow), F-35A Lightning, F-35B Lightning (Meteor, ASRAAM, Paveway IV, and SPEAR 3 as a small cruise missile, four to a bay), Tempest (hypothetical,
  2035: the F-22 with Meteor, ASRAAM, SPEAR 3 and the FC/ASW cruise missile), A400M Atlas and C-17 (transports), Shadow R1 (manned surveillance).
- Transport and scout helicopters without a model of their own: Merlin HC4, AW149, Wildcat AH1; the Dauphin II shows the base game's Dauphin.
- Helicopters: Apache AH-64E with Brimstone 3 (hypothetical: the United Kingdom chose JAGM), Wildcat HMA2 with Martlet (vehicles, helicopters and planes; no infantry), Chinook H-47ER (the special forces' order).
- Vehicles: DragonFire (the 50 kW laser on a truck; hypothetical on land, the Navy fields it from 2027; the China laser unit as it is, so the laser code
  applies), Wolfram (Brimstone 3 on a 6x6, fire and forget), M270B1. Not made yet: Boxer RCH 155 (the Stryker SPH
  has a 105 mm gun; it needs a 155 mm gun row of its own first).
- Helicopters go to this spec (Osama 19:4x "Helos go to SAS spec"): the Lynx AH and Scout AH.1 cards move here from the Iron Division.
- Stormer HVM (this spec only since 25 Dec): its Stingers become the squads' Starstreak, 20 missiles; the Hellfire package is removed.
- From the Iron Division: Jackal 2, LSV, Stormer HVM, Mastiff PPV and Land Rover 101 move here (25 Dec), Saladin, Fox and Ferret (28 Dec); only the MAN SV truck stands in both.
No drones. Dev builds only: every new unit is in dev-only-units.json. Rows from the 'uk' reserved block."""
import json

SPEC, EURO = 91, 5
BRIM = {'HUDName': 'Brimstone 3', 'GroundRange': 1250.0, 'SupplyCost': 175.0}   # the JAGM-MR round (two-mode seeker, top attack); from a plane the reach of the Maverick it stands in for
# From a helicopter (Osama 26 Dec 2026 18:1x: "give it an extra 200 armory range over the JAGM, right now its way too far"): 1100, which the card shows as 2,200 m; the
# JAGM-MR has 1000. From the ground 1000 (BRIMG). unit: (weapon's HUDName, round fields that differ)
HELICOPTER = {'UK Apache AH-64E': ('Brimstone 3', {'GroundRange': 1100.0})}
# key: (HUDName of the weapon, round to copy instead of the weapon's own or None, round fields)
NEW = {
    'METEOR': ('Meteor', None, {'HUDName': 'Meteor', 'LowAltRange': 4500.0, 'HighAltRange': 4500.0, 'MaxSpeed': 1035.0, 'Acceleration': 180.0, 'BurnTime': 5.5, 'SupplyCost': 450.0}),   # Osama 28 Dec 21:59: "9000m range and its max speed is 10% slower and its acceleration is 10% slower, BUT it gets 5.5s burn time" (AMRAAM: 1150, 200). The 5,000 m and 9.0 s of 24 Dec were BA Codex's own guess
    'ASRAAM': ('ASRAAM', None, {'HUDName': 'ASRAAM', 'LowAltRange': 1500.0, 'HighAltRange': 1500.0, 'MaxSeekerDistance': 1500.0, 'MaxSpeed': 900.0, 'Acceleration': 300.0, 'SupplyCost': 300.0}),
    'PAVEWAY': ('Paveway IV', None, {'HUDName': 'Paveway IV 500lb'}),
    # A small cruise missile, not a glide bomb (Osama 24 Dec 20:29: "It should be a cruise missile. How many does an F-35 carry?"): the game's JSM cruise weapon and round
    # in the bomb's bay rack, four to a bay as on the real F-35B (eight inside). A
    # small warhead that dives on the target (its reach: see below), and it homes on a laser spot like the game's MAKO, so the squads' designators can put it on a moving vehicle.
    # Slower than the other cruise missiles, 250 against 300, so air defence has more time to shoot it down (Osama 20:39: "Spear 3 are a bit slower than normal
    # cruise missiles so they're easier to shoot down").
    # Reach (Osama 26 Dec 2026 18:1x: "spear 3 can have longer range 7000 armory range", then "actually 8000"): 4000, which the card shows as 8,000 m; the big
    # cruise missiles have 5000.
    'SPEAR': ('SPEAR 3', 502, {'HUDName': 'SPEAR 3', 'Damage': 17.0, 'StressDamage': 300.0, 'PenetrationAtMinRange': 250.0, 'PenetrationAtGroundRange': 250.0, 'HealthAOERadius': 20.0,
                               'StressAOERadius': 30.0, 'GroundRange': 4000.0, 'MaxSpeed': 250.0, 'LaserGuided': True, 'MaxSeekerDistance': 1000.0, 'IsTopArmorArmorAttack': True, 'SupplyCost': 400.0}),
    'BRIM': ('Brimstone 3', 936, BRIM),
    'CRV7': ('CRV-7', None, {'HUDName': 'CRV-7 70mm'}),   # the British Apache's rocket; the Hydra's numbers
    'SPEARX3': None,   # the same round on the Typhoon's three-round launcher (set below)
    'STORM': ('Storm Shadow', None, {'HUDName': 'Storm Shadow', 'Damage': 70.0, 'PenetrationAtMinRange': 250.0, 'PenetrationAtGroundRange': 250.0, 'SupplyCost': 1500.0}),
    'FCASW': ('FC/ASW', None, {'HUDName': 'FC/ASW', 'Damage': 70.0, 'PenetrationAtMinRange': 250.0, 'PenetrationAtGroundRange': 250.0, 'MaxSpeed': 600.0, 'SupplyCost': 2500.0}),
    # From the Wildcat (Osama 26 Dec 2026 18:1x: "helo martlet should not be able to engage infantry", "just helos and vehicles", "and aircraft"): TargetType 60 =
    # vehicles 4, helicopters 8, planes 16 and ships 32 (which every anti-tank missile has); no infantry (2) and no fire on a ground position (1). The round is the
    # base game's guided rocket that already does this, the Fletcher of the M-SHORAD and the LMTV War Pig (501: laser-guided, homes on aircraft, proximity fuse), not the
    # plain APKWS of the pod. A plane high up is in reach at half the distance, as with the Stinger (1000 low, 500 high). The squads' Martlet is eurocorp_infantry_1224's.
    'MARTLET': ('Martlet', 501, {'HUDName': 'Martlet', 'Damage': 6.0, 'PenetrationAtMinRange': 80.0, 'PenetrationAtGroundRange': 80.0, 'HealthAOERadius': 5.0, 'GroundRange': 900.0, 'LowAltRange': 900.0,
                                 'HighAltRange': 450.0, 'MinimalRange': 50.0, 'IgnoreCover': 0.6, 'TargetType': 60, 'SupplyCost': 60.0}),
    'BRIMG': ('Brimstone 3', 936, {**BRIM, 'GroundRange': 1000.0}),   # from the ground: the same missile, less range
}
# key: (weapon row to copy instead of the swapped one, weapon fields); rounds per rack; price of a loadout option by a part of its name
WSRC = {'SPEAR': (655, {'MagazineSize': 4, 'HUDIcon': 'GBU53'}), 'SPEARX3': (655, {'MagazineSize': 3, 'HUDIcon': 'GBU53'}),
        'SPEARX6': (655, {'MagazineSize': 6, 'HUDIcon': 'GBU53'}), 'MARTLET': (None, {'MagazineSize': 5})}
QTY = {'SPEAR': 4, 'SPEARX3': 3, 'SPEARX6': 6, 'MARTLET': 5}
COST = {'SPEAR 3': 60}
NEW['SPEARX3'] = NEW['SPEARX6'] = NEW['SPEAR']
AAM = {118: 'METEOR', 231: 'METEOR', 113: 'ASRAAM'}
UI = (('3x GBU-53 StormBreaker', '4x SPEAR 3'), ('AIM-120 AMRAAM', 'Meteor'), ('AIM-120', 'Meteor'), ('AIM-9 Sidewinder', 'ASRAAM'), ('AIM-9', 'ASRAAM'), ('AGM-65 Maverick', 'Brimstone 3'), ('GBU-54 LJDAM 500lb', 'Paveway IV 500lb'),
      ('GBU-53 StormBreaker', 'SPEAR 3'), ('Custom_Option_8xJAGM', '8x Brimstone 3'), ('Custom_Option_14xAPKWS', '10x Martlet'), ('Custom_Option_38xHydra', '38x CRV-7'), ('HJ-10 FNF', '8x Brimstone 3'))
# Name: HUDName, parent unit, parent's Name, cost, cards, weapon swaps, weapons dropped, loadout slots dropped (part of the name), default option per slot (part of name: part of UIName),
# extra options (slot, UIName, cost, donor unit, donor pylon, swaps, option fields to set), unit fields
# Prices of the planes (Osama 26 Dec 2026 18:1x: "make sure planes are priced similar to existing faction planes"; 18:59: "Don't compare to Korean fighters or other planes that
# aren't released. Obviously they're not balanced"): only planes of the released specs of the United States, Russia and China count, never a preview spec (Blue Dragon, the
# European ones) or the ROC. Typhoon FGR4 160 as the F-15E (it was 190; J-16 and J-10C 155, Su-35S and MiG-35 165); F-35A and F-35B 265 as theirs; Tempest 340 between the
# F-22 (305) and the J-36 (445); A400M 100 as the C-130J; C-17 150 as theirs.
# Dauphin II: body, sound, size and pictures of the base game's AS-365 Dauphin (unit 532). Osama 28 Dec 17:49 "we already have a dauphin model from vanilla ... we should just use that". The body
# is content of the game's DLC 2, so the card keeps the game's own DLC 2 gate, as Sky Sabre and the base game's Dauphin have it. The other numbers stay those of the card.
AS365 = {'ModelFileName': 'DLC2_AS365_Dauphin', 'PortraitFileName': 'DLC2/AS365_DAUPHIN/AS365_DAUPHIN', 'ThumbnailFileName': 'DLC2_AS360-label',
         'AudioPreset': 'UNIT_SOUND_PRESET_BALT_LIT_HEL_AS365 Dauphin', 'Length': 9.0, 'Width': 2.0, 'Height': 3.0, 'ContentMembership': 2}
UNITS = {
    'UK Typhoon FGR4': ('Typhoon FGR4', 1405, 'DE Eurofighter Typhoon', 160, 2, {**AAM, 387: 'BRIM'}, (230, 393, 394, 385, 389, 373), (), {'Middle': 'Brimstone', 'Inner': 'Storm Shadow'},
                        [('Inner', '2x Storm Shadow', 140, 297, 911, {655: 'STORM'}, ('Turret1Id', 'Turret2Id'), {'MobilityId': 136, 'OptionPicture': 'JSM'}),
                         ('Inner', '2x Paveway IV 500lb', 40, 295, 531, {375: 'PAVEWAY'}, ('Turret1Id', 'Turret2Id'), {'MobilityId': 136, 'OptionPicture': 'GBU54'}),
                         ('Middle', '2x Paveway IV 500lb', 40, 295, 531, {375: 'PAVEWAY'}, ('Turret3Id', 'Turret4Id'), {'OptionPicture': 'GBU54'}),
                         # Osama 20:37: "For the typhoon it should be 6 SPEAR 3 then the 12": the two CMO loads as two options of one slot, in that order
                         ('Middle', '6x SPEAR 3', 90, 295, 550, {392: 'SPEARX3'}, ('Turret3Id', 'Turret4Id'), {'OptionPicture': 'GBU53'}),
                         ('Middle', '12x SPEAR 3', 180, 295, 550, {392: 'SPEARX6'}, ('Turret3Id', 'Turret4Id'), {'OptionPicture': 'GBU53'})], {}),
    # The United Kingdom is buying 12 F-35A (announced June 2025; Osama 20:3x "Oh they have F-35A" / "Or will get it"). Loadouts after CMO's British F-35A: Meteor,
    # Paveway IV, SPEAR 3 and Brimstone in the bays, ASRAAM on the wingtips. No nuclear bomb.
    'UK F-35A Lightning': ('F-35A Lightning', 294, 'F-35A', 265, 2, {**AAM, 375: 'PAVEWAY', 392: 'SPEAR'}, (377, 391, 376, 395, 655, 2002025), (), {'F35A': 'SPEAR 3'},
                           [('LeftBay', '3x Brimstone 3', 60, 1405, 542, {387: 'BRIM'}, ('Turret1Id',), {'OptionPicture': 'AGM_65_MISSILE'}),
                            ('RightPylon', '3x Brimstone 3', 60, 1405, 542, {387: 'BRIM'}, ('Turret2Id',), {'OptionPicture': 'AGM_65_MISSILE'})], {}),
    'UK F-35B Lightning': ('F-35B Lightning', 295, 'F-35B', 265, 2, {**AAM, 375: 'PAVEWAY', 392: 'SPEAR'}, (376, 391), (), {'Bay': 'SPEAR 3'}, [], {}),
    'UK Tempest': ('Tempest', 297, 'F-22 Raptor', 340, 1, {**AAM, 375: 'PAVEWAY', 392: 'SPEAR', 655: 'FCASW'}, (376, 391, 675, 2002025), ('stealth coating',), {'Bay': 'Meteor'},
                   [('LeftBay', '1x FC/ASW', 90, 297, 911, {655: 'FCASW'}, ('Turret1Id',), {'OptionPicture': 'JSM'}), ('RightBay', '1x FC/ASW', 90, 297, 911, {655: 'FCASW'}, ('Turret2Id',), {'OptionPicture': 'JSM'})],
                   {'Stealth': 0.45, 'CurrentStealth': 0.45}),
    'UK A400M Atlas': ('A400M Atlas', 302, 'C-130J-30 Hercules', 100, 2, {}, (), (), {}, [], {}),
    # Osama 24 Dec 20:45: "Is there an older apache we can give them": Apache AH.1 (WAH-64D), CMO 2044: laser Hellfire and CRV-7 rockets. The game's AH-64D Apache
    # (the cheaper one, four to a card) without the guided rockets.
    'UK Apache AH1': ('Apache AH1', 19, 'AH-64D Apache', 90, 4, {15: 'CRV7', 545: 'CRV7'}, (66, 546, 223, 548), (), {}, [], {}),
    'UK Apache AH-64E': ('Apache AH-64E', 270, 'AH-64E Guardian', 120, 2, {1029: 'BRIM'}, (), (), {}, [], {}),
    # CMO: the Martlet helicopter is the Navy's Wildcat HMA.2, 10 or 20 missiles (five to a launcher); the Army's AH.1 is a transport.
    'UK Wildcat HMA2': ('Wildcat HMA2', 7044, 'TEST UK Lynx AH', 80, 3, {223: 'MARTLET', 548: 'MARTLET'}, (12, 611, 15, 545, 85, 542), ('Wingtip',), {'Pylons': 'Martlet'}, [], {}),
    'UK Chinook H-47ER': ('Chinook H-47ER', 274, 'MH-47G SOAR', 120, 2, {}, (), (), {}, [], {}),
    # Osama 24 Dec 20:41: "Are all the aircraft made? You can also make cards for units we don't have models for": the British aircraft CMO lists that were still
    # missing, as plain copies of the nearest aircraft of the game (seats after CMO's troop loads). Manned only; no drones.
    'UK Merlin HC4': ('Merlin HC4', 153, 'CH-53E Super Stallion', 100, 2, {}, (), (), {}, [], {'InfantrySlots': 24}),             # commando transport, CMO 4273: 24 troops
    'UK AW149': ('AW149', 81, 'UH-60M Blackhawk', 80, 3, {}, (), (), {}, [], {'InfantrySlots': 16}),                         # New Medium Helicopter, CMO 8263 (2028): 16 troops
    'UK Dauphin II': ('Dauphin II', 260, 'MH-60X Silent Hawk', 90, 2, {}, (), (), {}, [], {'InfantrySlots': 10, **AS365}),    # the special forces' unmarked helicopter: quiet, unarmed
    'UK Wildcat AH1': ('Wildcat AH1', 732, 'FA UH-1Y Venom Recon', 65, 3, {}, (), (), {}, [], {'InfantrySlots': 6}),             # Army reconnaissance, CMO 3373: 6 troops
    'UK C-17 Globemaster': ('C-17 Globemaster III', 305, 'C-17 Globemaster', 150, 1, {}, (), (), {}, [], {}),               # CMO 4275
    'UK Shadow R1': ('Shadow R1', 447, 'RQ-7 Shadow', 60, 2, {}, (), (), {}, [], {'Stealth': 1.0, 'CurrentStealth': 1.0}),   # manned King Air surveillance plane, CMO 5453; no drone's stealth
    'UK DragonFire': ('DragonFire', 1446, 'PLA Lynx 6x6 Laser Weapon', 90, 2, {}, (), (), {}, [], {}),
    'UK Wolfram': ('Wolfram', 936, 'PLA HJ-10', 160, 2, {2019707: 'BRIMG'}, (2009619,), (), {'loadout': 'Brimstone'}, [], {}),
    'UK M270B1': ('M270B1 MLRS', 190, 'M270A2 GMLRS', 275, 1, {}, (), (), {}, [], {}),   # its card moves to the mech spec (80) in osama_orders_1317_1229.early(): Osama 29 Dec 2026 13:46 "UK gets the extended range version in its mech spec"
}
# Osama 25 Dec 18:56: "we have so many shared units between SAS And the UK Mech spec, we never share unless its a logistic truck". Only the truck stands in both specs; the check for
# every spec is in unit_standards.py (one_spec). The Iron Division keeps Challenger 3, Ajax, Archer and Sky Sabre (the Boxer MIV moved here on 1 Jan 2027, V876)
SHARED = {'TEST UK MAN SV': 6}
# Cards that move from the Iron Division to this spec, and how many (None: as many as it had). Helicopters: Osama 24 Dec 19:4x "Helos go to SAS spec"; Stormer HVM: 25 Dec 18:58
# "star streak sup vehicle goes to SAS"; Jackal 2 and LSV: the special forces' vehicles; Mastiff PPV and Land Rover 101: only squads of this spec ride them (Virgil, 25 Dec).
# Saladin, Fox and Ferret: Osama 28 Dec 17:47 "move saladin fox and ferret to the SAS spec"
MOVED = {'TEST UK Lynx AH': None, 'TEST UK Scout AH.1': None, 'TEST UK Stormer HVM': 2, 'TEST UK Jackal 2 MWMIK': 4, 'TEST UK LSV': 4,
         'TEST UK Mastiff PPV': None, 'TEST UK Land Rover 101': None, 'TEST UK FV601 Saladin': None, 'TEST UK FV721 Fox': None, 'TEST UK Ferret': None, 'TEST UK Boxer MIV': None}
# Osama 20:02 "Do they have starstreak and marlets? They're unique weapons": the Stormer HVM was a Linebacker copy that fired Stingers. Its missile launchers become the
# squads' Starstreak (the same round, one home for the numbers), 20 missiles as the real vehicle (8 ready, 12 inside); the Hellfire package goes. No Martlet on it
# (Osama 20:20: "Let's not mix the star streak and martlet"). unit: (weapons to turn, weapons dropped, Starstreak missiles)
STORMER = ('TEST UK Stormer HVM', (26, 953), (616,), 20)
SLOTS = [f'Turret{i}Id' for i in range(12)]


def helicopter_rounds(t, g, ok):
    """HELICOPTER: the unit's launchers get a round of their own with the fields that differ. euro_packages_1225 calls it as the last step of the uk block, so the new round
    takes the number after the last one and no other round moves."""
    U, W, A = t['Units'], t['WeaponsJson'], t['AmmunitionsJson']; out = {}
    for name, (hud, fields) in HELICOPTER.items():
        uid, = [i for i, u in U.items() if u and u['Name'] == name]
        wa = [r for r in t['WeaponAmmunitionsJson'].values() if r and r['UnitId'] == uid and W[r['WeaponId']]['HUDName'] == hud]
        old = {r['AmmunitionId'] for r in wa}; ok(len(old) == 1 and U[uid]['Type'] == 8, (name, 'a helicopter with one round of', hud, sorted(old))); old = old.pop()
        new = g.add('AmmunitionsJson', A[old], {'Name': A[old]['Name'].strip() + ' helicopter', **fields})
        for r in wa: g.put('WeaponAmmunitionsJson', r['Id'], {'AmmunitionId': new})
        out[name] = {'round': new, **fields}
    return out


def apply(t, g, ok, rec):
    U, W, A, T, S, SA = (t[k] for k in ('Units', 'WeaponsJson', 'AmmunitionsJson', 'TurretsJson', 'SpecializationsJson', 'SpecializationAvailabilitiesJson'))

    def rows(tab, **kw):
        return sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])

    ok(SPEC in S and S[SPEC]['Name'] == 'EU United Kingdom SAS Preview' and S[SPEC]['CountryId'] == EURO, 'spec 91 made by eurocorp_infantry_1224')
    byname = {u['Name']: i for i, u in U.items() if u}
    wnew, anew, tnew = {}, {}, {}

    def weapon(wid, key):
        if (wid, key) not in wnew:
            base, wf = WSRC.get(key, (wid, {})); base = base or wid
            wnew[(wid, key)] = g.add('WeaponsJson', W[base], {'Name': f"UK {NEW[key][0]} ({W[base]['Name'].strip()})", 'HUDName': NEW[key][0], **wf})
        return wnew[(wid, key)]

    def round_(aid, key):
        src = NEW[key][1] or aid
        k2 = (src, json.dumps(NEW[key][2], sort_keys=True))   # two keys with one definition share the round (SPEAR 3 in fours and in threes)
        if k2 not in anew:
            ok(src in A, ('round to copy', key, src))
            anew[k2] = g.add('AmmunitionsJson', A[src], {'Name': f"UK {NEW[key][0]} ({A[src]['Name'].strip()})", **NEW[key][2]})
        return anew[k2]

    def pylon(tid, swap):
        """The pylon itself when none of its weapons changes, else a copy that carries the new weapons."""
        tw = rows('TurretWeaponsJson', TurretId=tid)
        keys = tuple(sorted((r['WeaponId'], swap[r['WeaponId']]) for r in tw if r['WeaponId'] in swap))
        if not keys: return tid
        if (tid, keys) not in tnew:
            ok(not T[tid].get('ParentTurretId') and not any(x and x.get('ParentTurretId') == tid for x in T.values()), ('pylon stands alone', tid))
            new = g.add('TurretsJson', T[tid], {'Name': f"UK {T[tid]['Name'].strip()} {'+'.join(NEW[k][0] for _, k in keys)}"})
            for r in tw: g.add('TurretWeaponsJson', r, {'TurretId': new, 'WeaponId': weapon(r['WeaponId'], swap[r['WeaponId']]) if r['WeaponId'] in swap else r['WeaponId']})
            tnew[(tid, keys)] = new
        return tnew[(tid, keys)]

    on = {tid: set() for tid in T}   # weapons per pylon
    for r in t['TurretWeaponsJson'].values():
        if r: on.setdefault(r['TurretId'], set()).add(r['WeaponId'])
    card = rows('SpecializationAvailabilitiesJson', UnitId=byname['DE Eurofighter Typhoon'])[0]
    ride = rows('TransportAvailabilitiesJson')[0]
    out = {}
    for name, (hud, parent, pname, cost, cards, swap, drop, dropmods, default, extra, fields) in UNITS.items():
        ok(U[parent]['Name'] == pname and name not in byname, (name, 'parent', U[parent]['Name']))
        gone = lambda tid: bool(on.get(tid)) and on[tid] <= set(drop)
        d = dict(U[parent]); d.pop('Id')
        d.update({'Name': name, 'HUDName': hud, 'Cost': cost, 'OriginalCost': 0, 'Description': None, 'OriginalName': None, 'DisplayInArmory': True, 'CountryId': EURO, 'ContentMembership': -1, **fields})
        uid = g.add('Units', d)
        for tab in ('UnitArmorsJson', 'UnitPropulsionsJson', 'UnitAbilitiesJson', 'SensorUnitsJson'):
            for r in rows(tab, UnitId=parent): g.add(tab, r, {'UnitId': uid})
        tu = rows('TurretUnitsJson', UnitId=parent)
        have = set()
        for r in tu:
            if gone(r['TurretId']): continue
            new = pylon(r['TurretId'], swap)
            if new not in have: g.add('TurretUnitsJson', r, {'UnitId': uid, 'TurretId': new}); have.add(new)
        loaded = set()

        def ammo(src_unit, wid, sw):
            for r in rows('WeaponAmmunitionsJson', UnitId=src_unit, WeaponId=wid):
                w2, a2 = (weapon(wid, sw[wid]), round_(r['AmmunitionId'], sw[wid])) if wid in sw else (wid, r['AmmunitionId'])
                q = {'Quantity': QTY[sw[wid]]} if wid in sw and sw[wid] in QTY else {}
                if (w2, a2) not in loaded: g.add('WeaponAmmunitionsJson', r, {'UnitId': uid, 'WeaponId': w2, 'AmmunitionId': a2, **q}); loaded.add((w2, a2))
        for wid in sorted({r['WeaponId'] for r in rows('WeaponAmmunitionsJson', UnitId=parent)} - set(drop)): ammo(parent, wid, swap)
        nopt, mods = 0, {}
        for m in rows('ModificationsJson', UnitId=parent):
            if any(x.lower() in m['Name'].lower() for x in dropmods): continue
            nm = g.add('ModificationsJson', m, {'UnitId': uid}); mods[m['Name']] = nm; kept = []
            had = any(o.get('IsDefault') for o in rows('OptionsJson', ModificationId=m['Id']))   # some slots mark no option: the pylon rows carry the default
            for o in rows('OptionsJson', ModificationId=m['Id']):
                if any(o.get(k) and gone(o[k]) for k in SLOTS): continue
                ui = o.get('UIName') or ''
                for a, b in UI:
                    if any(NEW[k][0] in b for k in set(swap.values())): ui = ui.replace(a, b)
                price = next(({'Cost': c} for part, c in COST.items() if part in ui), {})
                kept.append(g.add('OptionsJson', o, {'ModificationId': nm, 'UIName': ui, 'IsDefault': bool(o.get('IsDefault')), **price, **{k: pylon(o[k], swap) for k in SLOTS if o.get(k)}})); nopt += 1
            ok(kept, (name, m['Name'], 'slot keeps an option'))
            for part, uiname, ocost, donor, dtid, dsw, slots, ofields in extra:
                if part.lower() not in m['Name'].lower(): continue
                new = pylon(dtid, dsw)
                if new not in have: g.add('TurretUnitsJson', tu[0], {'UnitId': uid, 'TurretId': new}); have.add(new)
                for wid in on[dtid]: ammo(donor, wid, dsw)
                tpl = t['OptionsJson'][kept[0]]
                kept.append(g.add('OptionsJson', tpl, {'ModificationId': nm, 'Name': f'UK {name} {uiname}', 'UIName': uiname, 'Cost': ocost, 'IsDefault': False, 'Order': len(kept),
                                                       **ofields, **{k: new for k in slots}})); nopt += 1
            want = next((v for k, v in default.items() if k.lower() in m['Name'].lower()), None)
            opts = [t['OptionsJson'][i] for i in kept]
            if want and any(want in (o.get('UIName') or '') for o in opts):
                for o in opts: g.put('OptionsJson', o['Id'], {'IsDefault': want in (o.get('UIName') or '') and not any(x['Id'] < o['Id'] and want in (x.get('UIName') or '') for x in opts)})
            elif had and not any(o.get('IsDefault') for o in opts): g.put('OptionsJson', kept[0], {'IsDefault': True})   # its default option was dropped
            ok(sum(bool(t['OptionsJson'][i].get('IsDefault')) for i in kept) == (1 if had or want else 0), (name, m['Name'], 'default option as on the parent'))
        used = {t['OptionsJson'][o['Id']][k] for m in mods.values() for o in rows('OptionsJson', ModificationId=m) for k in SLOTS if o.get(k)}
        ok(used <= have, (name, 'every pylon of an option is on the unit', sorted(used - have)))
        g.add('SpecializationAvailabilitiesJson', card, {'UnitId': uid, 'SpecializationId': SPEC, 'MaxAvailabilityXp0': cards})
        byname[name] = uid
        out[name] = {'unit': uid, 'hud': hud, 'parent': pname, 'cost': cost, 'cards': cards, 'options': nopt,
                     'weapons': sorted({W[r['WeaponId']]['HUDName'] for r in rows('WeaponAmmunitionsJson', UnitId=uid)})}
    for name, n in SHARED.items():
        ok(name in byname and rows('SpecializationAvailabilitiesJson', UnitId=byname[name], SpecializationId=80), (name, 'has an Iron Division card'))
        g.add('SpecializationAvailabilitiesJson', rows('SpecializationAvailabilitiesJson', UnitId=byname[name], SpecializationId=80)[0], {'SpecializationId': SPEC, 'MaxAvailabilityXp0': n})
    name, turn, drop, n_hvm = STORMER
    sid = byname[name]; hvm, = rec['eurocorp_infantry']['rounds']['HVM']
    ok(A[hvm]['HUDName'] == 'Starstreak HVM', 'the squads\' Starstreak round')
    new_w = {w: g.add('WeaponsJson', W[w], {'Name': f"UK Starstreak ({W[w]['Name'].strip()})", 'HUDName': 'Starstreak'}) for w in turn}
    tmap = {}
    for r in rows('TurretUnitsJson', UnitId=sid):
        tid = r['TurretId']
        if on.get(tid) and on[tid] & set(drop): g.remove('TurretUnitsJson', r['Id']); tmap[tid] = None; continue
        if on.get(tid, set()) & set(turn):
            nt = g.add('TurretsJson', T[tid], {'Name': f"UK {T[tid]['Name'].strip()} Starstreak"})
            for x in rows('TurretWeaponsJson', TurretId=tid): g.add('TurretWeaponsJson', x, {'TurretId': nt, 'WeaponId': new_w.get(x['WeaponId'], x['WeaponId'])})
            g.put('TurretUnitsJson', r['Id'], {'TurretId': nt}); tmap[tid] = nt
    for r in rows('WeaponAmmunitionsJson', UnitId=sid):
        if r['WeaponId'] in drop: g.remove('WeaponAmmunitionsJson', r['Id'])
        elif r['WeaponId'] in turn:
            nw = new_w[r['WeaponId']]
            g.put('WeaponAmmunitionsJson', r['Id'], {'WeaponId': nw, 'AmmunitionId': hvm, 'Quantity': n_hvm, 'Order': 0})
    left = 0
    for mm in rows('ModificationsJson', UnitId=sid):
        for o in rows('OptionsJson', ModificationId=mm['Id']):
            ts = [o[k] for k in SLOTS if o.get(k)]
            if any(tmap.get(x, x) is None for x in ts): g.remove('OptionsJson', o['Id']); continue
            if any(x in tmap for x in ts):
                gun = 'the 30 mm gun' if 'M-SHORAD' in (o.get('UIName') or '') else 'the 25 mm gun'
                g.put('OptionsJson', o['Id'], {**{k: tmap.get(o[k], o[k]) for k in SLOTS if o.get(k)}, 'UIName': f'Starstreak, {gun}', 'ConcatenateWithUnitName': None}); left += 1
    ok(left == 2 and not any(W[r['WeaponId']]['HUDName'] in ('FIM-92 Stinger', 'Hellfire') for r in rows('WeaponAmmunitionsJson', UnitId=sid)), ('Stormer HVM fires Starstreak, no Stinger or Hellfire', left))
    for name, n in MOVED.items():
        c = rows('SpecializationAvailabilitiesJson', UnitId=byname[name], SpecializationId=80)
        ok(len(c) == 1, (name, 'one Iron Division card to move'))
        g.put('SpecializationAvailabilitiesJson', c[0]['Id'], {'SpecializationId': SPEC, **({'MaxAvailabilityXp0': n} if n else {})})
    ok(not any(U[c['UnitId']]['Type'] == 8 for c in rows('SpecializationAvailabilitiesJson', SpecializationId=80)), 'no helicopter card left in the Iron Division')
    # the squads of the spec ride in the Chinook and jump from the A400M
    lifts = [byname[n] for n in UNITS if U[byname[n]].get('InfantrySlots')]
    rides = 0
    for c in rows('SpecializationAvailabilitiesJson', SpecializationId=SPEC):
        if U[c['UnitId']]['Type'] != 2: continue
        men = len(rows('SquadMembersJson', UnitId=c['UnitId']))
        for v in lifts:
            if U[v]['InfantrySlots'] >= men: g.add('TransportAvailabilitiesJson', ride, {'SpecializationAvailabilityId': c['Id'], 'UnitId': v}); rides += 1
    ok(rides >= 60, ('squads with an air ride', rides))
    kinds = {}
    for c in rows('SpecializationAvailabilitiesJson', SpecializationId=SPEC): kinds[U[c['UnitId']]['Type']] = kinds.get(U[c['UnitId']]['Type'], 0) + 1
    rec['uk_sas'] = {'units': out, 'shared': SHARED, 'new_weapons': sorted({NEW[k][0] for _, k in wnew}), 'cards_by_type': kinds}
    return {'new_units': len(out), 'cards': sum(kinds.values()), 'by_type': kinds, 'new_weapons': rec['uk_sas']['new_weapons']}
