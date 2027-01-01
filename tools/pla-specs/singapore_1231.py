"""Singapore: 3rd Singapore Division, a spec of the Pacific Union, dev builds only. Osama 31 Dec 2026: 22:45 "make Singapore with online resaerach and the notes we had"; 22:49 "give it all" (the 33 placeholder units of the tab Singapore in the
model sheet); 23:02 "singapore gets m1301 isv but they're called LSV"; 23:04 "Singapore's flavor is that it goes from reservist to SF not really a lot in between", "and their IFV's". Lists, names, sources and prices Virgil V821 to V837.
Built like the Pacific specs (pacific_union_1230.py, pacific_infantry_1230.py): each card is a unit of its own, each weapon, round and vehicle an exact copy of ONE row; only names are new.
Three legs: reservists (NS, M16S1, line armour, many cards), special forces (elite armour, their own guns, few cards), the IFVs; between them only the Armoured Infantry, the IFVs' dismounts.
PLACEHOLDERS: cards that show another vehicle until their own model is there; the card text says so. The list with stand-ins is the tab Singapore (one place); BODY below names the body where it is not the one the numbers come from.
- Hunter AFV: the Puma's numbers (30 mm, two Spike LR; its mounts are the Redback's) on the Redback. Bionix II: the K21 without its TOW. Bionix 40/50: the K200 with the Mk19 and the M2 on one mount, as the AAVP-7A1 has them; the name [shared mount] gives the mount its second weapon point (SharedMount.cs, as for the CM-34).
- Hunter Spike: the Stryker ATGM with the Spike LR of the Puma, eight of them. Mechanised Igla: the Avenger with one pod and without its .50 on the M113 (one weapon on that body, as on the real one); launcher of the Stinger, round of the Igla. Bronco 3 Mortar: the M1064A3's 120 mm on the CM-22.
Left out, no row outside a DLC: RBS 70 team on foot, SPYDER (NASAMS is a DLC unit), STINGER gun drone team (no armed small drone), Taurus Adder (no small robot with an anti-air gun), a Spike on the G-Wagen or the ISV (no mount).
No air-burst round for a 40 mm under-barrel launcher in any row; no squad of the base game flies a drone, so the army's Steel Net Section waits until one can.
Weapon pictures are the parents' until their own are drawn."""
import pacific_infantry_1230 as PI
import pacific_union_1230 as PU
SPEC = 114
ROW = ('PU Singapore Preview', 'Singapore: 3rd Singapore Division', 'FA_SG_DIV', "National servicemen, a small top of special forces and the army's own infantry fighting vehicles; stats, models and prices are a first proposal.")
VEHICLES = {   # internal name: (card name, the unit it copies, spec, cards)
    'SG F-15SG': ('F-15SG', 'F-15E Strike Eagle', SPEC, 2), 'SG F-16C': ('F-16C Block 52+ (RSAF)', 'F-16C Fighting Falcon', SPEC, 2), 'SG F-35B': ('F-35B (RSAF)', 'F-35B', SPEC, 2), 'SG F-35A': ('F-35A (RSAF)', 'F-35A', SPEC, 1),
    'SG AH-64D': ('AH-64D Apache (RSAF)', 'AH-64D Longbow', SPEC, 2), 'SG CH-47F': ('CH-47F Chinook (RSAF)', 'CH-47 Chinook', SPEC, 2), 'SG C-130H': ('C-130H (RSAF)', 'C-130J-30 Hercules', SPEC, 2), 'SG H225M': ('H225M (RSAF)', 'ROC EC225', SPEC, 4),
    'SG HIMARS': ('M142 HIMARS (SAF)', 'M142 HIMARS', SPEC, 2), 'SG G-Wagen': ('MB 290 G-Wagen', 'BALT G-Wagen', SPEC, 6), 'SG M113A2 Ultra': ('M113A2 Ultra', 'M113A3', SPEC, 6), 'SG M113 Mortar': ('M113 Ultra Mortar Carrier', 'M1064A3', SPEC, 3),
    'SG LSV': ('LSV Mk II', 'M1301 ISV', SPEC, 6),   # the army's Light Strike Vehicle has a 7.62 mm machine gun or the 40 mm AGL; its Spike has no mount on the ISV
}
IFV = {
    'SG Hunter': ('Hunter AFV', 'DE Puma', SPEC, 6), 'SG Hunter 105': ('Hunter 105', 'TEST KR K21 105', SPEC, 4), 'SG Hunter Spike': ('Hunter Spike', 'Stryker ATGM', SPEC, 4), 'SG Hunter AD': ('Hunter AD', 'DE Skyranger 30', SPEC, 3),
    'SG Bionix II': ('Bionix II', 'K21 KNIFV', SPEC, 6), 'SG Bionix 40/50': ('Bionix 40/50', 'K200 KIFV', SPEC, 8), 'SG Terrex ICV': ('Terrex ICV', 'Stryker ICV', SPEC, 8), 'SG Terrex s5 HED': ('Terrex s5 HED', 'DE Boxer CRV', SPEC, 4), 'SG Titan': ('Titan 8x8', 'Stryker ICV', SPEC, 4),
}
TAB = {
    'SG Leopard 2SG': ('Leopard 2SG', 'DE Leopard 2A6', SPEC, 2), 'SG Bronco 3': ('Bronco 3', 'UK BvS10 Viking', SPEC, 4), 'SG Belrex Mortar': ('Belrex Mortar', 'Stryker MC', SPEC, 3), 'SG Bronco 3 Mortar': ('Bronco 3 Mortar', 'M1064A3', SPEC, 3),
    'SG SSPH Primus': ('SSPH Primus', 'M109A6 Paladin', SPEC, 3), 'SG Primus 52': ('Primus 52', 'DE PzH 2000', SPEC, 1), 'SG SLWH Pegasus': ('SLWH Pegasus', 'PLA Lynx 66 120 mm Mortar-Howitzer', SPEC, 3),
    'SG SIGMA 155': ('SIGMA 155', 'TEST UK Archer', SPEC, 2), 'SG Mechanised Igla': ('Mechanised Igla', 'AN/TWQ-1 Avenger', SPEC, 4), 'SG Aster 30': ('Aster 30 SAMP/T (RSAF)', 'Patriot PAC-3', SPEC, 2), 'SG Jaeger 6': ('Jaeger 6', 'TEST CN Robot Wolf', SPEC, 4),
    'SG Terrex Mothership': ('Terrex Mothership', 'Stryker RV', SPEC, 2), 'SG A-4SU': ('A-4SU Super Skyhawk', 'AV-8B Harrier II Plus', SPEC, 3),
}
PROTOTYPE, IDEA = ('Hunter 105', 'Terrex s5 HED', 'Bronco 3 Mortar', 'Jaeger 6', 'Terrex Mothership'), ('Hunter Spike', 'Hunter AD', 'Primus 52')
BODY = {'SG Hunter': 'TEST KR AS21 Redback', 'SG Mechanised Igla': 'M113A3', 'SG Bronco 3 Mortar': 'ROC CM-22'}   # the body where it is not the source's
PRICE = {'SG Bionix II': 50, 'SG Hunter Spike': 75, 'SG Mechanised Igla': 80}   # where a weapon of the source is gone or another one is there; all others cost what the source costs
W_, A_, E_ = 'Custom_Slot_Weapon_package', 'Custom_Slot_Armor', ('Custom_Option_Default', 'Custom_Option_SRAT2_ERA')
KEEP = {
    'SG G-Wagen': {W_: ('Custom_Option_M2_HMG', 'RBS-70')}, 'SG HIMARS': {'Custom_Slot_Ammunition': ('Custom_Option_HE_warheads',)}, 'SG LSV': {W_: ('Custom_Option_M240_machinegun', 'Custom_Option_Mk19_AGL')},
    'SG Hunter Spike': {W_: ('Custom_Option_TOW2A_ATGM',)}, 'SG Bionix 40/50': {W_: ('Custom_Option_Mk19_AGL',)}, 'SG Terrex ICV': {W_: ('Custom_Option_M2_HMG', 'Custom_Option_Mk19_AGL'), A_: E_},
    'SG Titan': {W_: ('Dragoon',), A_: E_}, 'SG Belrex Mortar': {A_: E_}, 'SG Mechanised Igla': {W_: ('Custom_Option_Single_stinger_pod',)},
    'SG Terrex Mothership': {W_: ('Custom_Option_M2_HMG', 'Custom_Option_Mk19_AGL', 'Custom_Option_M240_machinegun', 'Custom_Option_Bushmaster2_autocannon')},
    'SG A-4SU': {'Custom_Slot_Outer_pylons': ('Custom_Option_Empty', '2x AIM-9 Sidewinder'), 'Custom_Slot_Middle_pylons': ('2x AIM-9 Sidewinder', '2x AGM-65 Maverick', '2x GBU-54 LJDAM 500lb'),
                 'Custom_Slot_Inner_pylons': ('2x AGM-65 Maverick', '4x GBU-54 LJDAM 500lb', 'Custom_Option_24xZuni', 'Custom_Option_2xFuel'), 'Custom_Slot_Centerline': ('Custom_Option_Empty', 'Custom_Option_Designation_pod')},
}
RGW = {'HUDIcon': 'FA_PLA_WP_EU_RGW90'}   # Osama 31 Dec 2026, 23:57: "matador you can just use the german one": the same launcher, one picture
WEAPONS = {   # as in pacific_infantry_1230.WEAPONS
    'M16S1': (362, 'M16A4', 'M16S1', {}, [(16, None)], 160), 'ULTIMAX': (60, 'M249E3', 'Ultimax 100 Mk 8', {}, [(51, None)], 400), 'MATADOR': ('RGW 90', 'RGW 90', 'MATADOR', RGW, [('90mm HEDP', None)], 1), 'MATADORAS': (1031, 'SMAW-D HIT', 'MATADOR-AS', RGW, [(937, '90mm anti-structure')], 1),
    'STK40': (75, 'Mk19 AGL', 'STK 40 AGL', {}, [(50, None)], 192), 'CIS50': (206, 'M2 Browning', 'CIS 50MG', {}, [(19, None)], 400),
    'BR18': (50, 'M4A1', 'BR18', {}, [(16, None)], 160), 'IAR6940': (51, 'M27 IAR', 'Colt IAR6940E-SG', {}, [(619, None)], 160),
    'SAR21MMS': (722, 'M4A1 URG-I', 'SAR 21 MMS', {}, [(358, '5.56 Ultra')], 160), 
    'HECATE': (764, 'AXMC', 'PGM Mini-Hecate', {}, [(389, None)], 40), 'HK417': (532, 'SCAR Mk.20', 'HK417', {}, [(391, None)], 100),
    # Osama 1 Jan 2027 (Virgil V860 B, V861 C, V864), see pacific_infantry_1230.WEAPONS. AME: ST Engineering's rifles of the Singapore Airshow of February 2026. The corner-shot SAR 21 RCF and the CPW are names on guns that play differently, not their own numbers
    'A514': (210, 'HK 416 D10RS', 'AME-A514', {}, [(469, None)], 160), 'A514GL': (58, 'M203', 'AME-A514GL', {}, [(29, None)], 48), 'A516L': (51, 'M27 IAR', 'AME-A516L', {}, [(619, None)], 160), 'A520SS': (532, 'SCAR Mk.20', 'AME-A520SS', {}, [(391, None)], 100), 'A510': (522, 'Kord 6P68', 'AME-A510', {}, [(620, '5.56x45mm short')], 160),
    'CPW': (188, 'VSS', 'CPW', {}, [(375, '4.6x30mm')], 100), 'SHARP': (54, 'M110', 'SAR 21 SMASH', {}, [(40, '5.56 Ultra')], 100), 'RCF': (527, 'AN-94', 'SAR 21 RCF', {}, [(568, '5.56 Ultra')], 180), 'ABMS': (365, 'MTL-30', 'STK 40 ABMS', {}, [(273, '40 mm air-burst')], 100),
    'STK40B': (203, 'Mk 47 ALGL', 'STK 40 Mk 2', {}, [(279, None)], 192), 'MGL': (68, 'M32 MGL', 'Milkor MGL', {}, [(470, None)], 120), 'SLAP': (959, 'KPV', 'CIS 50MG SLAP', {}, [(163, '12.7 mm SLAP')], 400),
}
REUSE = {'HK': ('HK 416A5', 240), 'HKS': (210, 469, 160), 'FNMAG': ('MAG 58', 400), 'M203': (363, 29, 48), 'M110': (540, 370, 100), 'IGLA': (160, 106, 3), 'SPIKELR': (697, 2000177, 4), 'SPIKESR': (644, 2000173, 1), 'ADS': (182, 366, 160), 'DP64': (184, 117, 80), 'GM94': (166, 911, 120)}
ROUND = {('SG SOTF', 'A514'): '5.56 Ultra', ('SG Commandos', 'A514'): '5.56 Ultra', ('SG NDU', 'HKS'): '5.56 Ultra', ('SG SOTF', 'GM94'): '43 mm thermobaric'}   # the same round under another name; the GM-94's real round is thermobaric, the base game's row only has a name for it
S = {   # as in pacific_infantry_1230.S: card name, spec, LIKE, price, cards, armour, stealth, ability, movement, body, men, other quantities
    # reservists
    'SG NS Infantry': ('NS Infantry Section', SPEC, 57, 35, 10, PI.LINE, 2, PI.GRENADE, PI.WALK, PI.ARMY, [(2, 'M16S1', None), (1, 'M16S1', 'M203'), (2, 'M16S1', 'MATADOR'), (2, 'ULTIMAX', None)], {}),
    'SG NS Engineers': ('Combat Engineers (NS)', SPEC, 146, 40, 4, PI.LINE, 2, PI.GRENADE, PI.WALK, PI.ARMY, [(2, 'M16S1', None), (3, 'M16S1', 'MATADORAS'), (1, 'ULTIMAX', None)], {}),
    'SG Spike LR': ('Spike LR Team (NS)', SPEC, 66, 75, 4, PI.LINE, 2, PI.HEAVY, PI.WALK, PI.ARMY, [(3, 'M16S1', None), (1, 'M16S1', 'SPIKELR')], {}),
    'SG Igla': ('Igla Team (NS)', SPEC, 371, 45, 6, PI.LINE, 2, PI.AIRDEF, PI.WALK, PI.ARMY, [(2, 'M16S1', None), (2, 'M16S1', 'IGLA')], {}),
    'SG STK 40 AGL': ('STK 40 AGL Team (NS)', SPEC, 149, 35, 4, PI.LINE, 2, PI.HEAVY, PI.WALK, PI.ARMY, [(2, 'M16S1', None), (2, 'STK40', None)], {}),
    'SG CIS 50MG': ('CIS 50MG Team (NS)', SPEC, 148, 30, 4, PI.LINE, 2, PI.HEAVY, PI.WALK, PI.ARMY, [(2, 'M16S1', None), (2, 'CIS50', None)], {}),
    'SG NS Scouts': ('Scouts (NS)', SPEC, 277, 35, 4, PI.LINE, 2.5, PI.SCOUT, PI.WALK, PI.RECON, [(3, 'M16S1', None), (1, 'M16S1', 'M203')], {}),
    'SG Spike SR': ('Spike SR Team (NS)', SPEC, 74, 35, 4, PI.LINE, 2, PI.GRENADE, PI.WALK, PI.ARMY, [(2, 'M16S1', 'SPIKESR')], {}),
    # regulars: the one squad between, the dismounts of the IFVs
    'SG Armoured Infantry': ('Armoured Infantry (SAF)', SPEC, 57, 45, 8, PI.SHOCK, 2, PI.GRENADE, PI.WALK, PI.ARMY, [(4, 'BR18', None), (1, 'BR18', 'MATADOR'), (1, 'IAR6940', None)], {}),
    # special forces
    'SG Guards': ('Guards', SPEC, 64, 85, 4, PI.ELITE, 2, PI.GRENADE, PI.DROP, PI.AIRBORNE, [(1, 'SAR21MMS', None), (1, 'SHARP', None), (1, 'SAR21MMS', 'ABMS'), (2, 'SAR21MMS', 'MATADOR'), (1, 'IAR6940', None), (1, 'FNMAG', None)], {}),
    'SG Commandos': ('Commandos', SPEC, 150, 85, 3, PI.ELITE, 2, PI.SMOKE4, PI.DROP, PI.DELTA, [(1, 'RCF', None), (1, 'A514', 'A514GL'), (1, 'SAR21MMS', 'MATADOR'), (1, 'A510', None), (1, 'MGL', None), (1, 'A516L', None)], {}),
    'SG Commando Snipers': ('Commando Snipers', SPEC, 68, 60, 2, PI.SHOCK, 3, PI.SCOUT, PI.DROP, PI.SNIPER, [(1, 'M110', None), (1, 'HECATE', None)], {}),
    'SG SOTF': ('Special Operations Task Force', SPEC, 177, 75, 2, PI.ELITE, 3, PI.SCOUT, PI.DROP, PI.DELTA, [(1, 'A514', None), (1, 'A514', 'SPIKESR'), (1, 'A514', 'GM94'), (1, 'A520SS', None)], {}),
    'SG NDU': ('Naval Diving Unit', SPEC, 276, 65, 2, PI.ELITE, 2.5, PI.SCOUT, PI.SWIM, PI.DELTA, [(1, 'HKS', None), (1, 'ADS', 'DP64'), (1, 'CPW', None), (1, 'HK417', None)], {}),
}
LATE = {   # a call of its own at the end of the block: no unit above gets another number (saved decks)
    'SG STK 40 Mk 2': ('STK 40 AGL Mk 2 Team', SPEC, 149, 50, 2, PI.ELITE, 2, PI.HEAVY, PI.DROP, PI.ARMY, [(2, 'SAR21MMS', None), (2, 'STK40B', None)], {}),
    'SG CIS 50MG SLAP': ('CIS 50MG SLAP Team', SPEC, 148, 45, 2, PI.ELITE, 2, PI.HEAVY, PI.DROP, PI.ARMY, [(2, 'SAR21MMS', None), (2, 'SLAP', None)], {}),
}
_CAR, _AIR = ('SG G-Wagen', 'SG M113A2 Ultra'), ('SG H225M', 'SG CH-47F', 'SG LSV')
RIDES = {**{n: _CAR for n in ('SG NS Infantry', 'SG NS Engineers', 'SG Spike LR', 'SG Igla', 'SG STK 40 AGL', 'SG CIS 50MG', 'SG Spike SR')}, 'SG NS Scouts': (*_CAR, 'SG LSV'), **{n: _AIR for n in ('SG Guards', 'SG Commandos', 'SG Commando Snipers', 'SG SOTF', 'SG NDU', 'SG STK 40 Mk 2', 'SG CIS 50MG SLAP')},
         'SG Armoured Infantry': ('SG Hunter', 'SG Bionix II', 'SG Bionix 40/50', 'SG Terrex ICV', 'SG Titan')}
PLACEHOLDERS = {**IFV, **TAB}
NAMES = {*VEHICLES, *PLACEHOLDERS, *S, *LATE}


def spec(t, g, ok, rec, dev):
    """inside the 'pacific' ID block"""
    if not dev: return 'dev builds only'
    R = t['SpecializationsJson']; ok(SPEC not in R, 'spec 114 free'); name, ui, icon, text = ROW
    g.put('SpecializationsJson', SPEC, {**{k: v for k, v in R[PU.SOG].items() if k != 'Id'}, 'Name': name, 'UIName': ui, 'Icon': icon, 'UIDescription': text}); ok(R[SPEC]['CountryId'] == PU.COUNTRY, 'Pacific Union'); return ui


def units(t, g, ok, rec, dev, heli):
    """inside the 'singapore' ID block; after every section that tunes one of the sources"""
    if not dev: return 'dev builds only'
    PU.KEEP.update(KEEP); cars = PU.vehicles(t, g, ok, rec, dev, heli, VEHICLES); PI.CARD[SPEC] = 'SG'; PI.RIDES[SPEC] = (); PI.RIDES_OF.update(RIDES)
    squads = PI.squads(t, g, ok, rec, dev, S, WEAPONS, REUSE); shown = PU.vehicles(t, g, ok, rec, dev, heli, PLACEHOLDERS); placeholders(t, g, ok, rec)
    U, A, WA = t['Units'], t['AmmunitionsJson'], t['WeaponAmmunitionsJson']; by = {u['Name']: i for i, u in U.items() if u}; wid = PI.MADE[tuple(WEAPONS)][0]; new = {}
    for (name, key), hud in ROUND.items():
        (r,) = [r for r in WA.values() if r and r['UnitId'] == by[name] and r['WeaponId'] == wid[key]]; a = r['AmmunitionId']; new[a] = new.get(a) or g.add('AmmunitionsJson', A[a], {'Name': f'SG {hud}', 'HUDName': hud}); g.put('WeaponAmmunitionsJson', r['Id'], {'AmmunitionId': new[a]})
    return {'vehicles': cars, 'placeholders': shown, 'squads': squads, 'rides': PI.rides(t, g, ok, dev)}


def placeholders(t, g, ok, rec):
    """what differs from the source: another body, another weapon on a mount, the price, names of rounds"""
    U, W, A, T = (t[k] for k in ('Units', 'WeaponsJson', 'AmmunitionsJson', 'TurretsJson')); by = {(u['Name'] or '').strip(): i for i, u in U.items() if u}; rows = lambda tab, **kw: sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])
    def options(u): return [o for m in rows('ModificationsJson', UnitId=u) for o in rows('OptionsJson', ModificationId=m['Id'])]
    def copy_weapon(w, name): return g.add('WeaponsJson', W[w], {'Name': f'SG {name}', 'HUDName': name})
    def copy_round(a, name): return g.add('AmmunitionsJson', A[a], {'Name': f'SG {name}', 'HUDName': name})
    def remount(unit, swap, more=()):
        """own mounts for a unit: swap = {weapon: (weapon, [(round, quantity)]) or None}, more = weapons that join the mount: [(weapon, [(round, quantity)])]"""
        u = by[unit]; links = rows('TurretUnitsJson', UnitId=u); ids = [r['TurretId'] for r in links]; has = {i: [x['WeaponId'] for x in rows('TurretWeaponsJson', TurretId=i)] for i in ids}; main = [i for i in ids if set(has[i]) & (set(swap) or set(has[i]))]; ok(main, (unit, 'a mount with the weapon', has)); new = {}
        for i in main + [i for i in ids if i not in main and T[i].get('ParentTurretId') in main]:
            n = new[i] = g.add('TurretsJson', T[i], {'Name': f'{T[i]["Name"].strip()} [{unit}]' + (' [shared mount]' if more else ''), **({'ParentTurretId': new[T[i]['ParentTurretId']]} if T[i].get('ParentTurretId') in new else {})}); k = 0
            for x in rows('TurretWeaponsJson', TurretId=i):
                if x['WeaponId'] in swap and swap[x['WeaponId']] is None: continue
                g.add('TurretWeaponsJson', x, {'TurretId': n, 'WeaponId': swap[x['WeaponId']][0] if x['WeaponId'] in swap else x['WeaponId']}); k += 1
            if i in main:
                for w, _ in more: g.add('TurretWeaponsJson', rows('TurretWeaponsJson', TurretId=i)[0], {'TurretId': n, 'WeaponId': w, 'Order': k, 'WeaponPriority': k}); k += 1
        for r in links:
            if r['TurretId'] in new: g.put('TurretUnitsJson', r['Id'], {'TurretId': new[r['TurretId']]})
        for o in options(u):
            v = {k: new[o[k]] for k in PU.TURRETS if o.get(k) in new}
            if v: g.put('OptionsJson', o['Id'], v)
        for w in swap:
            old = rows('WeaponAmmunitionsJson', UnitId=u, WeaponId=w); like = dict(old[0])
            for r in old: g.remove('WeaponAmmunitionsJson', r['Id'])
            for a, q in swap[w][1] if swap[w] else (): g.add('WeaponAmmunitionsJson', like, {'UnitId': u, 'WeaponId': swap[w][0], 'AmmunitionId': a, 'Quantity': q, 'Order': 0})
        for w, ammo in more:
            for a, q in ammo: g.add('WeaponAmmunitionsJson', rows('WeaponAmmunitionsJson', UnitId=u)[0], {'WeaponId': w, 'AmmunitionId': a, 'Quantity': q, 'Order': 0})
    def reround(unit, names):
        for a, name in names.items():
            l = [r for r in rows('WeaponAmmunitionsJson', UnitId=by[unit]) if r['AmmunitionId'] == a]; ok(l, (unit, 'fires', A[a]['HUDName'])); n = made.get(name) or made.setdefault(name, copy_round(a, name))
            for r in l: g.put('WeaponAmmunitionsJson', r['Id'], {'AmmunitionId': n})
    made = {}; MODEL = ('ModelFileName', 'PortraitFileName', 'ThumbnailFileName', 'AudioPreset', 'Length', 'Width', 'Height')
    for name, body in BODY.items(): g.put('Units', by[name], {k: U[by[body]][k] for k in MODEL})
    for name, (hud, source, _, _) in PLACEHOLDERS.items():
        kind = 'A prototype in real life. ' if hud in PROTOTYPE else 'An idea of ours, not a real vehicle. ' if hud in IDEA else ''; g.put('Units', by[name], {'Description': f"Placeholder model: {U[by[BODY.get(name, source)]]['HUDName'].strip()}. {kind}Stats and price are a first proposal.", **({'Cost': PRICE[name]} if name in PRICE else {})})
    TOW, SPIKE, MK19, M2 = 25, 714, 21, 18
    ok((W[TOW]['HUDName'].strip(), W[SPIKE]['HUDName'].strip(), W[MK19]['HUDName'].strip(), W[M2]['HUDName'].strip()) == ('TOW-2', 'Spike LR', 'Mk19 AGL', 'M2 Browning'), 'the weapons of the mounts')
    remount('SG Bionix II', {TOW: None}); remount('SG Hunter Spike', {TOW: (SPIKE, [(2000177, 8)])}); remount('SG Bionix 40/50', {}, [(M2, [(19, 200)])])
    remount('SG Mechanised Igla', {26: (copy_weapon(26, 'Igla'), [(106, 12)]), 676: None})
    aster = copy_round(263, 'Aster 30'); remount('SG Aster 30', {347: (copy_weapon(347, 'Aster 30 x16'), [(aster, 16)]), 366: (copy_weapon(366, 'Aster 30 x8'), [(aster, 8)])})
    for w in W.values():
        if w and (w.get('Name') or '').startswith('SG Aster 30'): g.put('WeaponsJson', w['Id'], {'HUDName': 'Aster 30'})
    for u in ('SG M113 Mortar', 'SG Belrex Mortar', 'SG Bronco 3 Mortar'): reround(u, {6: '120mm ER HE', **({422: '120mm PM120'} if u == 'SG Belrex Mortar' else {})})
    for name in PLACEHOLDERS:
        u = by[name]; on = {x['WeaponId'] for r in rows('TurretUnitsJson', UnitId=u) for x in rows('TurretWeaponsJson', TurretId=r['TurretId'])}; ok({r['WeaponId'] for r in rows('WeaponAmmunitionsJson', UnitId=u)} <= on, (name, 'rounds only for its weapons'))
        ok({o[k] for o in options(u) for k in PU.TURRETS if o.get(k)} <= {r['TurretId'] for r in rows('TurretUnitsJson', UnitId=u)}, (name, 'every loadout has its mount'))
