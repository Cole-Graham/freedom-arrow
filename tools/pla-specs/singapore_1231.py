"""Singapore: 3rd Singapore Division, a spec of the Pacific Union, dev builds only. Osama 31 Dec 2026 22:45: "make Singapore with online resaerach and the notes we had"; research, list and names Virgil V821; his faction plan of 27 Dec has Singapore
in the Pacific nation with Korea, Japan and Taiwan. Built like the Pacific specs (pacific_union_1230.py, pacific_infantry_1230.py): each card is a unit of its own, each weapon and vehicle an exact copy of ONE row, only names are new.
Left out because no row outside a DLC carries it: an RBS 70 team on foot, a Spike car. The base game's G-Wagen (no DLC) has an RBS 70 mount, so the missile stands on the car. Vehicles that need a model (Leopard 2SG, Hunter, Bionix II, Terrex, Bronco,
Belrex, Primus ...) have no card. Prices: BA Codex's proposals, passed by Virgil (V823: Guards 60). The H225M is our EC225, the same helicopter. Weapon pictures are the parents' until their own are drawn.
SAR 21 MMS: the version with rails, for the shock infantry: the shock rifle round of an M4A1, as the K2C1 beside the K2. MAG 58: our FN MAG row with a carrier."""
import pacific_infantry_1230 as PI
import pacific_union_1230 as PU
SPEC = 114
ROW = ('PU Singapore Preview', 'Singapore: 3rd Singapore Division', 'FA_SG_DIV', "The Singapore Army's combined arms division with the air force; stats, models and prices are a first proposal.")
VEHICLES = {   # internal name: (card name, the unit it copies, spec, cards)
    'SG F-15SG': ('F-15SG', 'F-15E Strike Eagle', SPEC, 2), 'SG F-16C': ('F-16C Block 52+ (RSAF)', 'F-16C Fighting Falcon', SPEC, 2), 'SG F-35B': ('F-35B (RSAF)', 'F-35B', SPEC, 2), 'SG F-35A': ('F-35A (RSAF)', 'F-35A', SPEC, 1),
    'SG AH-64D': ('AH-64D Apache (RSAF)', 'AH-64D Longbow', SPEC, 2), 'SG CH-47F': ('CH-47F Chinook (RSAF)', 'CH-47 Chinook', SPEC, 2), 'SG C-130H': ('C-130H (RSAF)', 'C-130J-30 Hercules', SPEC, 2), 'SG H225M': ('H225M (RSAF)', 'ROC EC225', SPEC, 4),
    'SG HIMARS': ('M142 HIMARS (SAF)', 'M142 HIMARS', SPEC, 2), 'SG G-Wagen': ('MB 290 G-Wagen', 'BALT G-Wagen', SPEC, 6), 'SG M113A2 Ultra': ('M113A2 Ultra', 'M113A3', SPEC, 6), 'SG M113 Mortar': ('M113 Ultra Mortar Carrier', 'M1064A3', SPEC, 3),
}
KEEP = {'SG G-Wagen': {'Custom_Slot_Weapon_package': ('Custom_Option_M2_HMG', 'RBS-70')}}
WEAPONS = {   # as in pacific_infantry_1230.WEAPONS
    'SAR21': (50, 'M4A1', 'SAR 21', {}, [(16, None)], 160), 'SAR21MMS': (50, 'M4A1', 'SAR 21 MMS', {}, [(357, None)], 160), 'SAR21GL': (58, 'M203', 'SAR 21 M203', {}, [(29, None)], 48), 'ULTIMAX': (60, 'M249E3', 'Ultimax 100', {}, [(51, None)], 400), 'IAR6940': (51, 'M27 IAR', 'Colt IAR6940', {}, [(619, None)], 160),
    'MATADOR': ('RGW 90', 'RGW 90', 'MATADOR', {}, [('90mm HEDP', None)], 1), 'STK40': (75, 'Mk19 AGL', 'STK 40 AGL', {}, [(50, None)], 192), 'CIS50': (206, 'M2 Browning', 'CIS 50MG', {}, [(19, None)], 400),
}
REUSE = {'HK': ('HK 416A5', 240), 'FNMAG': ('MAG 58', 400), 'M110': (54, 40, 100), 'M107': (56, 275, 30), 'IGLA': (160, 106, 3), 'SPIKELR': (697, 2000177, 4), 'SPIKESR': (644, 2000173, 1)}
S = {   # as in pacific_infantry_1230.S: card name, spec, LIKE, price, cards, armour, stealth, ability, movement, body, men, other quantities
    'SG Infantry': ('Infantry Section (SAF)', SPEC, 57, 45, 8, PI.LINE, 2, PI.GRENADE, PI.WALK, PI.ARMY, [(3, 'SAR21', None), (1, 'SAR21', 'SAR21GL'), (1, 'SAR21', 'MATADOR'), (2, 'ULTIMAX', None)], {}),
    'SG Guards': ('Guards', SPEC, 64, 60, 6, PI.SHOCK, 2, PI.GRENADE, PI.DROP, PI.AIRBORNE, [(2, 'SAR21MMS', None), (1, 'SAR21MMS', 'SAR21GL'), (1, 'SAR21MMS', 'MATADOR'), (1, 'M110', None), (1, 'IAR6940', None), (1, 'FNMAG', None)], {}),
    'SG Commandos': ('Commandos', SPEC, 150, 65, 3, PI.ELITE, 2, PI.SMOKE4, PI.DROP, PI.DELTA, [(3, 'HK', None), (1, 'HK', 'MATADOR'), (1, 'IAR6940', None), (1, 'M110', None)], {}),
    'SG SOTF': ('Special Operations Task Force', SPEC, 177, 60, 3, PI.ELITE, 3, PI.SCOUT, PI.DROP, PI.DELTA, [(3, 'HK', None), (1, 'HK', 'SPIKESR')], {}),
    'SG Spike LR': ('Spike LR Team (SAF)', SPEC, 66, 90, 4, PI.LINE, 2, PI.HEAVY, PI.WALK, PI.ARMY, [(3, 'SAR21', None), (1, 'SAR21', 'SPIKELR')], {}),
    'SG Igla': ('Igla Team (SAF)', SPEC, 371, 45, 6, PI.LINE, 2, PI.AIRDEF, PI.WALK, PI.ARMY, [(2, 'SAR21', None), (2, 'SAR21', 'IGLA')], {}),
    'SG STK 40 AGL': ('STK 40 AGL Team', SPEC, 149, 40, 4, PI.LINE, 2, PI.HEAVY, PI.WALK, PI.ARMY, [(2, 'SAR21', None), (2, 'STK40', None)], {}),
    'SG CIS 50MG': ('CIS 50MG Team', SPEC, 148, 35, 4, PI.LINE, 2, PI.HEAVY, PI.WALK, PI.ARMY, [(2, 'SAR21', None), (2, 'CIS50', None)], {}),
    'SG Guards Snipers': ('Guards Snipers', SPEC, 68, 75, 3, PI.SHOCK, 3, PI.SCOUT, PI.DROP, PI.SNIPER, [(1, 'M110', None), (1, 'M107', None)], {}),
}
NAMES = {*VEHICLES, *S}


def spec(t, g, ok, rec, dev):
    """inside the 'pacific' ID block"""
    if not dev: return 'dev builds only'
    R = t['SpecializationsJson']; ok(SPEC not in R, 'spec 114 free'); name, ui, icon, text = ROW
    g.put('SpecializationsJson', SPEC, {**{k: v for k, v in R[PU.SOG].items() if k != 'Id'}, 'Name': name, 'UIName': ui, 'Icon': icon, 'UIDescription': text}); ok(R[SPEC]['CountryId'] == PU.COUNTRY, 'Pacific Union'); return ui


def units(t, g, ok, rec, dev, heli):
    """inside the 'singapore' ID block; after every section that tunes one of the sources"""
    if not dev: return 'dev builds only'
    PU.KEEP.update(KEEP); cars = PU.vehicles(t, g, ok, rec, dev, heli, VEHICLES); PI.CARD[SPEC] = 'SG'; PI.RIDES[SPEC] = ('SG G-Wagen', 'SG M113A2 Ultra', 'SG H225M', 'SG CH-47F')
    squads = PI.squads(t, g, ok, rec, dev, S, WEAPONS, REUSE); return {'vehicles': cars, 'squads': squads, 'rides': PI.rides(t, g, ok, dev)}
