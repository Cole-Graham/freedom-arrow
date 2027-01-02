"""Pacific Union, a new nation (country 6), with two Korean and two Japanese specs. Osama 30 Dec 2026 01:37 to 01:51 PST, passed on by Virgil (V421, V423, V424): "this is the pacific union", "for
previews ... Korea and Japan specs"; flag FA_PACIFIC_UNION_FLAG (sun over waves, his second picture, "Use this flag instead").
- Playable in dev builds (Virgil V467, 6a): the names say no "(Preview)", so PreviewDots.cs leaves CREATE open, and all four specs take the battlegroup slots and points of SIZE, China's Medium Combined Arms Brigade:
  the mechanized spec with places in every category (Russia's Mechanized has none for helicopters, and these specs have some). Bots never draw them (AiDeck.DevSpecs).
- In a release it would be a preview like Eurocorp: every spec name ends in "(Preview)", battlegroup size 0, CREATE locked.
- Dev builds only. PUBLIC = True is the one step that puts it into a release in place of "Blue Dragon (Preview)"; that needs Osama's word (Virgil V423, 1). Units on dev-only-units.json stay out of a release either way.
- Blue Dragon (spec 23, USA) is the same idea of November. One unit has one country, so its cards move here with their numbers (saved decks have none: it was never playable) and the empty spec hides.
vehicles() (Virgil V423, 3): the Korean and Japanese vehicles and aircraft the base game has the model of. Every number is the one of the unit it copies: price, armour, weapons, optics. Loadouts the
country does not have are left out (KEEP), nothing is added or renamed. The two AH-1S stand on the AH-1W and the HMV on the Humvee, their closest relatives in the game. Three of the types serve in both specs
of a country; one unit stands in one spec only, so the second spec has another variant (K55A1 and K55A1 (ROKMC); UH-60JA of the army and UH-60J of the air force).
F-15SE (Osama 31 Dec 2026 09:32: "Japan's air spec should get the silent eagle", Virgil V642): copy of our own F-15SE in the American airborne spec (5), which keeps its card; the model comes through MODEL_OF in tools/native-models/native_hook.py.
Not here: K9 (Osama hid the card in November for its look), Type 74 (he had the cards removed on 26 November; Virgil V425), trucks. Nothing seen in the game.
Later: Taiwan and an Australian mechanized spec join (his words). Rows come from the 'pacific' reserved block."""
PUBLIC = False
NATION, TAG = 'Pacific Union', ' (Preview)'   # the nation's shown name stands here only
COUNTRY, OLD, TEMPLATE, SIZE = 6, 23, 90, 21   # SIZE: PLAGF Medium Combined Arms Brigade; OLD: Blue Dragon; TEMPLATE: Italy (Preview), battlegroup size 0
MARINES, ARMORED, MECH, SOG = 110, 111, 112, 113
SPECS = {   # id: (internal name, shown name, icon, description)
    MARINES: ('PU Korea Marines Preview', 'Korea: 2nd Marine Division', 'FA_KR_MARINES', 'Republic of Korea Marine Corps with Army, Navy and Air Force support; stats, models and prices are a first proposal.'),
    ARMORED: ('PU Korea Armored Preview', 'Korea: Capital Mechanized Infantry Division', 'FA_KR_ARMORED', 'Korean tanks and infantry fighting vehicles; stats, models and prices are a first proposal.'),
    MECH: ('PU Japan Mechanized Preview', 'Japan: 2nd Division', 'FA_JP_MECH', 'Japanese mechanized and motorized infantry with light tanks; stats, models and prices are a first proposal.'),
    SOG: ('PU Japan Special Forces Preview', 'Japan: Special Operations Group', 'FA_JP_SOG', 'Japanese special forces, amphibious and airborne troops; stats, models and prices are a first proposal.'),
}
MOVES = {   # internal name: spec
    'K263 Vulcan': MARINES, 'M48A5K': MARINES, 'F-35B (ROKN)': MARINES, 'KF-21 Block 1': MARINES,
    'K2 Black Panther': ARMORED, 'K21 KNIFV': ARMORED, 'TEST KR K21 105': MARINES, 'TEST KR AS21 Redback': MARINES, 'K200 KIFV': ARMORED, 'KR K-SAM Chunma': ARMORED, 'T-80U (ROK)': ARMORED,
    'KF-21 Boramae': ARMORED, 'BD Korean Riflemen': ARMORED,
    'Type 90': MECH, 'Type 16 MCV': MECH, 'Type 89 FV': MECH, 'Type 87 AW': MECH, 'Type 93 Kin-SAM': MECH, 'TEST JP Type 87 RCV': MECH, 'TEST JP RCV (P)': SOG, 'BD Japanese Riflemen': MECH,
    'F-2A': SOG,
    'Type 10': MECH,   # Osama 1 Jan 2027 02:2x: "add the type 10 wtf" (Virgil V866; V423 2 had it without a card)
}


def nation(t, g, ok, rec, dev):
    """the country and its four specs; before the squads and vehicles"""
    if not (dev or PUBLIC): return 'not in this build (Blue Dragon stays)'
    C, S = t['CountriesJson'], t['SpecializationsJson']
    ok(COUNTRY not in C and not any(s in S for s in SPECS), 'country 6 and specs 110 to 113 free')
    ok(S[TEMPLATE]['UIName'].endswith('(Preview)') and not any(v for k, v in S[TEMPLATE].items() if k.endswith(('Slots', 'Points'))), 'Italy preview with battlegroup size 0')
    size = {k: v for k, v in S[SIZE].items() if k.endswith(('Slots', 'Points'))}; ok(all(v for k, v in size.items() if not k.startswith('Logistics')), (S[SIZE]['Name'], 'a place in every category', size))
    tag = '' if dev else TAG; more = size if dev else {}; note = '' if dev else 'PREVIEW. '
    g.put('CountriesJson', COUNTRY, {**{k: v for k, v in C[5].items() if k != 'Id'}, 'Name': NATION, 'UIName': NATION + tag, 'FlagFileName': 'FA_PACIFIC_UNION_FLAG'})
    for i, (name, ui, icon, text) in SPECS.items():
        g.put('SpecializationsJson', i, {**{k: v for k, v in S[TEMPLATE].items() if k != 'Id'}, **more, 'Name': name, 'UIName': ui + tag, 'Icon': icon, 'UIDescription': note + text, 'CountryId': COUNTRY, 'ShowInHangar': True})
    return {i: S[i]['UIName'] for i in SPECS}


def moves(t, g, ok, rec, dev):
    """the cards of Blue Dragon; after every section that adds one there or takes one away"""
    if not (dev or PUBLIC): return 'not in this build (Blue Dragon stays)'
    S, SA, TA, U = (t[k] for k in ('SpecializationsJson', 'SpecializationAvailabilitiesJson', 'TransportAvailabilitiesJson', 'Units'))
    ok(S[OLD]['UIName'] == 'Blue Dragon (Preview)', 'Blue Dragon')
    cards = {U[r['UnitId']]['Name']: i for i, r in SA.items() if r and r['SpecializationId'] == OLD}
    ok(set(cards) == set(MOVES), ('every Blue Dragon card has a place', set(cards) ^ set(MOVES)))
    for name, spec in MOVES.items():
        card = cards[name]; uid = SA[card]['UnitId']
        ok([i for i, r in SA.items() if r and r['UnitId'] == uid] == [card], (name, 'one card'))
        g.put('Units', uid, {'CountryId': COUNTRY, **({'HUDName': name.split(' (')[0]} if name in ('F-35B (ROKN)', 'T-80U (ROK)') else {})})
        g.put('SpecializationAvailabilitiesJson', card, {'SpecializationId': spec})
    g.put('SpecializationsJson', OLD, {'ShowInHangar': False})
    out = {S[i]['UIName']: sorted(U[r['UnitId']]['HUDName'] for r in SA.values() if r and r['SpecializationId'] == i) for i in SPECS}
    ok(not any(r and r['SpecializationId'] == OLD for r in SA.values()) and all(out.values()), 'Blue Dragon is empty, each new spec has a card')
    ok(all(U[r['UnitId']]['CountryId'] == COUNTRY for r in SA.values() if r and r['SpecializationId'] in SPECS), 'every card of the specs is Pacific Union')
    rec['pacific_union_1230'] = out
    return {k: len(v) for k, v in out.items()}


H1, H2 = 'Custom_Option_14xHydra', 'Custom_Option_38xHydra'
F35 = ('1x AIM-120 AMRAAM', '2x AIM-120 AMRAAM')
KEEP = {   # unit: {slot: options}; a slot that is not named keeps all of its options
    'KR BMP-3': {'Custom_Slot_Weapon_package': ('Custom_Option_Default',), 'Custom_Slot_Armor': ('Custom_Option_Default',)},
    'KR KAAV7A1': {'Custom_Slot_Armor': ('Custom_Option_Default', 'Custom_Option_Addon_armor')}, 'JP AAV7A1': {'Custom_Slot_Armor': ('Custom_Option_Default', 'Custom_Option_Addon_armor')},
    'KR AH-1S': {'Custom_Slot_Inner_pylons': (H1, H2), 'Custom_Slot_Outer_pylons': (H1, H2, 'Custom_Option_4xTOW2', 'Custom_Option_8xTOW2')},
    'JP AH-1S': {'Custom_Slot_Inner_pylons': (H1, H2), 'Custom_Slot_Outer_pylons': (H1, H2, 'Custom_Option_4xTOW2', 'Custom_Option_8xTOW2')},
    'KR F-35A': {f'Custom_Slot_{b}_bay': (*F35, '1x GBU-54 LJDAM 500lb', '1x GBU-56 LJDAM 2000lb', '4x GBU-53 StormBreaker') for b in ('Portside', 'Starboard')},
    'JP F-35A': {f'Custom_Slot_{b}_bay': (*F35, '1x GBU-54 LJDAM 500lb', 'Custom_Option_1xJSM') for b in ('Portside', 'Starboard')},
    'JP HMV': {'Custom_Slot_Armor': ('Custom_Option_Default',), 'Custom_Slot_Weapon_package': ('Custom_Option_Unarmed', 'Custom_Option_M2_HMG')},
    'JP M270': {'Custom_Slot_Ammunition': ('Custom_Option_HE_warheads',)},
    'JP AH-64D': {f'Custom_Slot_{b}_pylons': ('Custom_Option_8xHellfire_FF', H2) for b in ('Inner', 'Outer')},
    'JP V-22B': {'Custom_Slot_Weapon_package': ('Custom_Option_Unarmed',)},
    'KR KF-5E': {'Custom_Slot_Weapon_package': ('Light CAP (AIM-9)', 'CAS (70 mm rocket)', 'Light strike (Mk82 Snakeye)')},
    'KR KF-16U': {'Custom_Slot_Middle_pylons': ('4x GBU-54 LJDAM 500lb', '2x GBU-56 LJDAM 2000lb', '2x AIM-120 AMRAAM', '2x AIM-9 Sidewinder'), 'Custom_Slot_Inner_pylons': ('Custom_Option_2xFuel', '4x GBU-54 LJDAM 500lb', '2x GBU-56 LJDAM 2000lb', 'Custom_Option_Empty')},
    'JP F-15JSI': {'Custom_Slot_Outer_pylons': ('2x AIM-9, 2x AIM-120', '4x AIM-9 Sidewinder', '4x AIM-120 AMRAAM', '8x AIM-120 AMRAAM', '8x AIM-9 Sidewinder', '6x AIM-9, 2x AIM-120', '4x AIM-120, 4x AIM-9', '6x AIM-120, 2x AIM-9'), 'Custom_Slot_Designation_pod': ('Custom_Option_Empty',),
                   'Custom_Slot_Inner_pylons': ('Custom_Option_2xFuel', '4x AIM-120 AMRAAM', '2x AGM-158 JASSM'), 'Custom_Slot_Fuselage': ('Custom_Option_Empty', '4x AIM-120 AMRAAM', '8x AIM-120 AMRAAM', '3x AGM-158 JASSM')},
    'KR 500MD': {f'Custom_Slot_{b}_pylon': ('Custom_Option_7xHydra',) for b in ('Portside', 'Starboard')},   # no TOW in any row for this mount
    'JP SeaGuardian': {'Custom_Slot_Inner_pylons': ('Custom_Option_Empty',), 'Custom_Slot_ECM': ('Custom_Option_Default',)},   # unarmed
    'JP UH-2': {'Custom_Slot_Door_guns': ('Custom_Option_2xM240',), 'Custom_Slot_Rear_Pylons': ('Custom_Option_Empty',)},
}
VEHICLES = {   # internal name: (card name, the unit it copies, spec, cards)
    'KR KAAV7A1': ('KAAV7A1', 'AAVP-7A1', MARINES, 6), 'KR K55A1 Marines': ('K55A1', 'M109A6 Paladin', MARINES, 2), 'KR UH-60P': ('UH-60P Black Hawk', 'UH-60M Blackhawk', MARINES, 6),
    'KR CH-47D': ('CH-47D Chinook', 'CH-47 Chinook', MARINES, 2), 'KR AH-1S': ('AH-1S Cobra', 'AH-1W Supercobra', MARINES, 4), 'KR F-15K': ('F-15K Slam Eagle', 'F-15E Strike Eagle', MARINES, 2),
    'KR KF-16': ('KF-16', 'F-16C Fighting Falcon', MARINES, 2), 'KR F-35A': ('F-35A', 'F-35A', MARINES, 2), 'KR C-130J': ('C-130J-30', 'C-130J-30 Hercules', MARINES, 2),
    'KR BMP-3': ('BMP-3', 'BMP-3', ARMORED, 4), 'KR K55A1': ('K55A1', 'M109A6 Paladin', ARMORED, 3), 'KR M270': ('M270A1 MLRS', 'M270 MLRS', ARMORED, 2),
    'KR Patriot PAC-3': ('Patriot PAC-3', 'Patriot PAC-3', ARMORED, 2), 'KR AH-64E': ('AH-64E Apache', 'NL AH-64E Apache', ARMORED, 2),
    'JP HMV': ('HMV', 'Humvee', MECH, 6), 'JP M270': ('M270 MLRS', 'M270A2 GMLRS', MECH, 2), 'JP Patriot PAC-3 MSE': ('Patriot PAC-3 MSE', 'Patriot PAC-3 MSE', MECH, 2),
    'JP UH-60JA': ('UH-60JA', 'UH-60M Blackhawk', MECH, 6), 'JP AH-1S': ('AH-1S Cobra', 'AH-1W Supercobra', SOG, 2),
    'JP AAV7A1': ('AAV7A1', 'AAVP-7A1', SOG, 4), 'JP V-22B': ('V-22B Osprey', 'MV-22B Osprey', SOG, 4), 'JP UH-60J': ('UH-60J', 'UH-60M Blackhawk', SOG, 4),
    'JP CH-47JA': ('CH-47JA Chinook', 'CH-47 Chinook', SOG, 2), 'JP AH-64D': ('AH-64DJP Apache Longbow', 'AH-64D Longbow', SOG, 2), 'JP F-15J': ('F-15J Eagle', 'F-15C Eagle', SOG, 2),
    'JP F-35A': ('F-35A', 'F-35A', SOG, 2), 'JP C-130H': ('C-130H', 'C-130J-30 Hercules', SOG, 2),
}
LATER = {   # added after dev builds had the units above and the squads: a call of its own at the end, so that no unit there gets another number (saved decks)
    'JP F-15SE': ('F-15SE Silent Eagle', 'F-15SE Silent Eagle', SOG, 2),
}
MORE = {   # from 1 Jan 2027 on, in a number block of its own (pacific2): the 'pacific' block ends with cards that still wait for a model
    'KR Robot Dog': ('Armed Robot Dog', 'TEST CN Robot Wolf', MARINES, 4),   # Korea's trial of August 2024; the rows of Singapore's Jaeger 6 (Virgil V860 B 8, V864)
    'KR K1A2': ('K1A2', 'K1A1', MARINES, 2),   # Osama 1 Jan 2027 02:2x: "So there's K1E1 for Korea armored, their marines get K1A1 and K1A2" (Virgil V870): the A2 differs in electronics, not in gun or armour
    # Units of other countries that Korea and Japan have bought or built: Osama 1 Jan 2027 02:2x "we can fill in some US equipment for the japanese specs surely?", "I feel like korea and japan need some fleshing out, some units from other factions (that they import equipment
    # from) should help round them out" (Virgil V865 B, V869). Every number is the original's, loadouts the country does not have are left out (KEEP). "no f-22 for japan" (02:35)
    'KR RQ-4B': ('RQ-4B Global Hawk', 'RQ-4 Global Hawk', MARINES, 2), 'KR KF-5E': ('KF-5E Tiger II', 'ROC F-5F', MARINES, 4), 'KR KF-16U': ('KF-16U', 'F-16V Viper', ARMORED, 2), 'KR 500MD': ('500MD Defender', 'AH-6 Killer Egg', ARMORED, 4),
    'JP RQ-4B': ('RQ-4B Global Hawk', 'RQ-4 Global Hawk', SOG, 2), 'JP SeaGuardian': ('MQ-9B SeaGuardian', 'ROC MQ-9B', SOG, 4), 'JP UH-2': ('UH-2', 'UH-1Y Venom', SOG, 4),
    'JP Type 73': ('Type 73 Truck', 'LMTV', MECH, 6),   # without helicopters no ride of the 2nd Division has a seat for each of the eight men of the Chu-MAT team; on the LMTV, its closest relative in the game
    'JP F-15JSI': ('F-15JSI', 'F-15EX Eagle II', SOG, 2), 'KR M110A2': ('M110A2', 'ROC M110A2', ARMORED, 2),   # Virgil V868, V869, V897: Japan's rebuilt F-15J is close to the EX; Korea has used the M110A2, and ours has a model of its own
    # one unit stands in one spec only (docs/development/UNIT-STANDARDS.md), so what both of Japan's specs have is a copy (V897 4)
    'JP F-2A 2D': ('F-2A', 'F-2A', MECH, 2), 'JP F-15J 2D': ('F-15J Eagle', 'JP F-15J', MECH, 2), 'JP Kin-SAM SOG': ('Type 93 Kin-SAM', 'Type 93 Kin-SAM', SOG, 2),
    # US kit for the Special Operations Group: Osama 1 Jan 2027 03:3x, "Yes for Japan SOG" (Virgil V898 2). The base game's units, no loadout left out; the ISV carries its squads as there
    'JP Flyer GMV': ('Flyer GMV', 'Flyer GMV', SOG, 2), 'JP M1301 ISV': ('M1301 ISV', 'M1301 ISV', SOG, 2), 'JP M142 HIMARS': ('M142 HIMARS', 'M142 HIMARS', SOG, 2),
}
MAIN = VEHICLES
LINKS = ('UnitArmorsJson', 'UnitPropulsionsJson', 'UnitAbilitiesJson', 'SensorUnitsJson', 'TurretUnitsJson', 'WeaponAmmunitionsJson')
TURRETS, ABILITIES = [f'Turret{i}Id' for i in range(21)], [f'Ability{i}Id' for i in (1, 2, 3)]


def k1(t, g, ok, dev):
    """K1 and K1A1 from the hidden units to Korea (V870). None of the three has a model of its own yet: until one is bought they show the M1A1 HC, hull and turret (the turret rows' names are what ties them to a model), and the card text says so (V872)"""
    if not (dev or PUBLIC): return 'not in this build'
    U, T = t['Units'], t['TurretsJson']; by = {u['Name']: i for i, u in U.items() if u}; out = {}; body = {k: U[by['M1A1 HC']][k] for k in ('ModelFileName', 'PortraitFileName', 'ThumbnailFileName', 'AudioPreset', 'Length', 'Width', 'Height')}
    TURRET = {'MainTurret M1A2SEP2': 'MainTurret M1A1HC', 'CupolaTurret M1A2SEP2 M2': 'CupolaTurret M1A1HC HMG', 'CupolaTurret M1A2SEP2 M240': 'CupolaTurret M1A1HC MMG'}; ok(all(any(r and r['Name'] == n for r in T.values()) for n in TURRET.values()), 'the turret rows of the M1A1 HC')
    for name, hud, spec, cards in (('K1', 'K1E1', ARMORED, 4), ('K1A1', 'K1A1', MARINES, 3), ('KR K1A2', 'K1A2', MARINES, 2)):
        u = by[name]; (c,) = [r for r in t['SpecializationAvailabilitiesJson'].values() if r and r['UnitId'] == u]; ok(c['MaxAvailabilityXp0'] == cards and c['SpecializationId'] in (27, spec), (name, 'hidden until now', c)); out[hud] = U[u]['Cost']
        g.put('SpecializationAvailabilitiesJson', c['Id'], {'SpecializationId': spec}); g.put('Units', u, {'HUDName': hud, 'CountryId': COUNTRY, 'DisplayInArmory': True, **body, 'Description': 'Placeholder model: M1A1 HC. Stats and price are a first proposal.'})
        links = [r for r in t['TurretUnitsJson'].values() if r and r['UnitId'] == u]; new = {}; ok([T[r['TurretId']]['Name'] for r in links] == list(TURRET), (name, 'one turret, two roof guns', links))
        for r in links:
            old = r['TurretId']; new[old] = g.add('TurretsJson', T[old], {'Name': TURRET[T[old]['Name']], 'ParentTurretId': new.get(T[old]['ParentTurretId'])})
            for w in [w for w in t['TurretWeaponsJson'].values() if w and w['TurretId'] == old]: g.add('TurretWeaponsJson', w, {'TurretId': new[old]})
            g.put('TurretUnitsJson', r['Id'], {'TurretId': new[old]})
    return out


def vehicles(t, g, ok, rec, dev, heli, VEHICLES=VEHICLES):
    """last of all, so that a copy has every number its source has at the end; heli: helicopter-range.json, whose unit list was made before"""
    from unit_status import DEV_ONLY
    from osama_loadout_names_1224 import NAMES   # runs after this one and knows the source's options only: the copy gets the same names here
    if not (dev or PUBLIC): return 'not in this build'
    U = t['Units']; rows = lambda tab, **kw: sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])
    ids = {}; [ids.setdefault((u.get('Name') or '').strip(), []).append(i) for i, u in U.items() if u]
    spec_huds = {(r['SpecializationId'], (U[r['UnitId']].get('HUDName') or '').strip()) for r in t['SpecializationAvailabilitiesJson'].values() if r and r['UnitId'] in U and U[r['UnitId']]}; card0 = rows('SpecializationAvailabilitiesJson', SpecializationId=MARINES)[0]; out = {}
    ok((VEHICLES is not MAIN or set(KEEP) <= set(VEHICLES) | set(MORE)) and not set(VEHICLES) - DEV_ONLY, ('on dev-only-units.json', sorted(set(VEHICLES) - DEV_ONLY)))
    for name, (hud, source, spec, cards) in VEHICLES.items():
        ok(len(ids.get(source, ())) == 1 and name not in ids and (spec, hud) not in spec_huds, (name, hud, 'one source, new names', ids.get(source))); p, = ids[source]; spec_huds.add((spec, hud)); rec.setdefault('copied_from', {})[name] = source   # model_line_check.py
        u = g.add('Units', {**U[p], 'Name': name, 'HUDName': hud, 'CountryId': COUNTRY, 'DisplayInArmory': True, 'Description': None, 'OriginalName': None, 'OriginalCost': 0, 'ContentMembership': -1})
        ok(U[p]['ContentMembership'] == -1, (source, 'no DLC'))
        kept, gone, keep = [], [], KEEP.get(name, {}); slots = rows('ModificationsJson', UnitId=p)
        ok(set(keep) <= {m['UIName'] for m in slots}, (name, 'slots of', source, [m['UIName'] for m in slots]))
        for m in slots:
            opts = sorted(rows('OptionsJson', ModificationId=m['Id']), key=lambda o: (o.get('Order') or 0, o['Id'])); want = keep.get(m['UIName'])
            mine = [o for o in opts if want is None or o['UIName'] in want]; gone += [o for o in opts if o not in mine]; kept += mine
            ok(mine and (want is None or len(mine) == len(want)) and not any(o.get('ReplaceUnitId') for o in opts), (name, m['UIName'], 'options of', source, [o['UIName'] for o in opts]))
            n = g.add('ModificationsJson', m, {'UnitId': u}); names = NAMES.get(source, {}); std = any(o.get('IsDefault') for o in mine)
            for k, o in enumerate(mine): g.add('OptionsJson', o, {'ModificationId': n, **({'UIName': names[o['Id']][1]} if o['Id'] in names else {}), **({} if len(mine) == len(opts) else {'Order': k, 'IsDefault': bool(o.get('IsDefault')) if std else k == 0})})
        for f, tab, col in ((TURRETS, 'TurretUnitsJson', 'TurretId'), (ABILITIES, 'UnitAbilitiesJson', 'AbilityId')):   # what only a dropped option brought does not come along
            drop = {o[k] for o in gone for k in f if o.get(k)} - {o[k] for o in kept for k in f if o.get(k)}
            for r in rows(tab, UnitId=p):
                if r[col] not in drop: g.add(tab, r, {'UnitId': u})
        for tab in LINKS[:2] + ('SensorUnitsJson',):
            for r in rows(tab, UnitId=p): g.add(tab, r, {'UnitId': u})
        on = {x['WeaponId'] for r in rows('TurretUnitsJson', UnitId=u) for x in rows('TurretWeaponsJson', TurretId=r['TurretId'])}
        for r in rows('WeaponAmmunitionsJson', UnitId=p):
            if r['WeaponId'] in on: g.add('WeaponAmmunitionsJson', r, {'UnitId': u})
        have = {r['WeaponId'] for r in rows('WeaponAmmunitionsJson', UnitId=u)}; more = 0
        for w in sorted(on - have):   # a mount the source's loadouts never use may have no rounds (M1064A3); the packer wants them, so it gets those of the same gun on the unit
            (like, *_) = [x for x in sorted(have) if t['WeaponsJson'][x]['HUDName'] == t['WeaponsJson'][w]['HUDName']]
            for r in rows('WeaponAmmunitionsJson', UnitId=u, WeaponId=like): g.add('WeaponAmmunitionsJson', r, {'WeaponId': w}); more += 1
        ok(on == {r['WeaponId'] for r in rows('WeaponAmmunitionsJson', UnitId=u)}, (name, 'every weapon has its rounds'))
        if not gone: ok(all(len(rows(tab, UnitId=u)) == len([r for r in rows(tab, UnitId=p) if tab != 'WeaponAmmunitionsJson' or r['WeaponId'] in on]) + (more if tab == 'WeaponAmmunitionsJson' else 0) for tab in LINKS), (name, 'every row of', source))   # rounds of a gun the source no longer offers (K21 105: M291) stay behind
        g.add('SpecializationAvailabilitiesJson', card0, {'UnitId': u, 'SpecializationId': spec, 'MaxAvailabilityXp0': cards})
        if p in heli['heliUnits']: heli['heliUnits'] = sorted({*heli['heliUnits'], u})
        out[name] = {'unit': u, 'hud': hud, 'copy_of': f'{source} ({p})', 'cost': U[u]['Cost'], 'cards': cards, 'spec': spec, 'loadouts': len(kept)}
    rec['pacific_union_vehicles_1230'] = {**rec.get('pacific_union_vehicles_1230', {}), **out}
    return {v['hud']: v['cost'] for v in out.values()}
