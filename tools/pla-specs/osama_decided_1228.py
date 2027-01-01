"""The second evening list for Europe, 28 Dec 2026, 22:3x to 22:4x PST. Osama: "if there's outstanding issues you decide yourself"; the decisions are Virgil's (V279) unless a line says otherwise. Runs last in the 'euro' block.

rounds()  "ok why are we just making up goofy stats for random weapons?": a missile of ours has the numbers of the base game's row it was copied from; name, picture and model stay its own.
          ASRAAM = AIM-9. MICA IR and MICA EM = the Taiwanese rows (made later, so their numbers stand here and check() compares them; the Taiwanese MICA IR is the AIM-9's row). Starstreak = RBS 70 Bolid (Stormer HVM: the vehicle row; on foot with the Stinger J's range, Osama 21:4x). Mistral 3 on foot = the Unimog's Mistral-3.
          Brimstone 3 = JAGM-MR. FC/ASW (no unit carries it) = JSM. Storm Shadow, SCALP-EG and Taurus = JASSM, priced as it (euro_packages_1225.PRICE, 'jassm'). SPEAR 3 flies as the JSM with the warhead of the GBU-53 (V282). Folgore HE = the SPG-9's OG-9V.
          Prices: ASRAAM and MICA IR were already charged as the AIM-9. The two foot teams 60 and 65 -> 50, the base game's RBS 70 team with the same missile numbers.
          Since 29 Dec 14:00 the Starstreak also hits vehicles (GROUND, Osama's numbers) and its team costs 70.
prices()  FV432 Bulldog 25 -> 50 (the base game charges 25 for reactive armour); Antitankgroep Spike LR2 100 -> 85 (the German MELLS-Trupp with the same missile: 75).
names()   Sky Sabre and Grifo fire CAMM and CAMM-ER: own rows with every number of the AMRAAM and AMRAAM-ER of the NASAMS.
sead()    The British F-35A gets the Dutch F-35A's Light SEAD (AGM-88G AARGM-ER), the same pylons and price.
cards()   Netherlands: AS532U2 Cougar (every number of our EC225, whose model it shows) and AH-64D Apache (the base game's). Italy: MAN HX77 supply truck (as France), Pegaso (every number of the French CAESAR) and Hitfire 155
          (of the German RCH 155), with their models. Dev only."""
import osama_mars_1228
EURO, NL, IT = 5, 92, 90
KEEP = ('Id', 'Name', 'HUDName', 'HUDIcon', 'ModelFileName')
FOOT = {'LowAltRange': 1000.0, 'HighAltRange': 500.0}
# Osama 29 Dec 2026 14:00 (#virgil-fable): "starstreak can engage ground at 1300m range and it has KE 150 penetration and the team is now 70 pts for iron division".
# Both Starstreak rounds (on foot and on the Stormer HVM: one missile): vehicles and ships join the target mask (24 aircraft and helicopters + 36, the mask of the game's
# anti-tank rounds = 60), 650 stored = 1,300 m on the card, a kinetic hit of 150 at any range (a missile does not slow down as a shell does). Everything else stays the RBS 70's.
# The team's price in rounds(): 65 -> 50 on 28 Dec, 70 since this order.
GROUND = {'TargetType': 60, 'GroundRange': 650.0, 'ArmorTargeted': 1, 'PenetrationAtMinRange': 150.0, 'PenetrationAtGroundRange': 150.0}
# Osama 1 Jan 2027 02:40 "Brimstone 3 should also be able to engage helos", 02:5x "apaches can engage helos with brimstone at 1800 range" (Virgil V879, V883): the Apache's round takes helicopters into its mask (36 -> 44, as the base game's Hellfire of the M-SHORAD, round
# 166), 900 stored = 1,800 m. That one has a proximity fuse (20) and a blast (25) as well, as every guided round of the game that hits helicopters; this one has to hit: to be seen in a test
HELO = {'TargetType': 44, 'LowAltRange': 900.0}
SDB, WARHEAD = 297, ('Damage', 'StressDamage', 'PenetrationAtMinRange', 'PenetrationAtGroundRange', 'HealthAOERadius', 'StressAOERadius', 'OverpressureRadius', 'IgnoreCover', 'SupplyCost', 'ResupplyTime')
# our round: (row to copy, fields that differ or stay)
ROUNDS = {'UK ASRAAM (Missile A2A AIM9 Plane)': 59, 'EU MICA IR (UK ASRAAM (Missile A2A AIM9 Plane))': 59, 'EU Starstreak HVM': 573, 'EU Starstreak HVM (on foot)': 599, 'EU Mistral 3': 601,
          'UK Brimstone 3 (Missile AT Hellfire JAGM-MR)': 936, 'UK Brimstone 3 (Missile AT Hellfire JAGM-MR) helicopter': 936, 'UK SPEAR 3 (Missile Cruise JSM)': 502, 'UK FC/ASW (Missile Cruise JSM)': 502, 'UK Storm Shadow (Missile Cruise JSM)': 302, 'EU SCALP-EG (UK Storm Shadow (Missile Cruise JSM))': 302, 'EU Taurus KEPD 350 (UK Storm Shadow (Missile Cruise JSM))': 302, 'EU 80mm HE': 525}

# our EC225 is the base game's Mi-38T with these fields (tools/roc/roc.py, made later in the batch; check() compares)
COUGAR = {'Cost': 80, 'InfantrySlots': 24, 'PortraitFileName': 'FA_ROC_VEH_EC225-Portrait', 'ThumbnailFileName': 'FA_PLA_VEH_ROC_EC225'}
MICA, MICA_EM = 'EU MICA EM (Missile A2A AMRAAM Plane)', {'TargetType': 24, 'RotationSpeed': 180.0}


def _tools(t, ok):
    rows = lambda tab, **kw: sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])
    def one(tab, name): ids = [i for i, r in t[tab].items() if r and (r.get('Name') or '').strip() == name]; ok(len(ids) == 1, (name, 'one row in', tab, ids)); return ids[0]
    return rows, one


def rounds(t, g, ok, rec):
    A, U = t['AmmunitionsJson'], t['Units']; rows, one = _tools(t, ok); out = {}
    for name, src in ROUNDS.items():
        p = src; keep = KEEP; own = FOOT if 'on foot' in name else {k: A[SDB][k] for k in WARHEAD} if 'SPEAR' in name else HELO if name.endswith('helicopter') else {}
        if 'Starstreak' in name: ok(A[p]['TargetType'] == 24 and A[p]['ArmorTargeted'] == 2 and not A[p]['GroundRange'], (name, 'the donor: against aircraft only')); own = {**own, **GROUND}
        ids = [i for i, a in A.items() if a and (a['Name'] or '').strip() == name]; ok(len(ids) in ((1, 2) if 'Brimstone' in name else (1,)), (name, ids))
        for i in ids:
            new = {k: own.get(k, v) for k, v in A[p].items() if k not in keep and A[i][k] != own.get(k, v)}; was = {k: A[i][k] for k in new}
            if new: g.put('AmmunitionsJson', i, new)
            ok(all(A[i][k] == own.get(k, v) for k, v in A[p].items() if k not in keep), (name, 'as', A[p]['Name'])); out[f"{A[i]['HUDName']} {i}"] = {'as': f"{A[p]['HUDName'].strip()} {p}", 'changed': {k: [was[k], new[k]] for k in new}}
    for name, (was, now) in {'EU FR Mistral 3': (60, 50), 'EU UK Starstreak': (65, 70)}.items(): u = one('Units', name); ok(U[u]['Cost'] == was, (name, U[u]['Cost'])); g.put('Units', u, {'Cost': now})
    m = one('AmmunitionsJson', MICA); out[f'MICA EM {m}'] = {'as': 'ROC MICA EM', 'changed': {k: [A[m][k], v] for k, v in MICA_EM.items()}}; g.put('AmmunitionsJson', m, MICA_EM); rec['euro_heli_ammo'] = {str(m): 1250.0}   # it may fire at helicopters now, at the Taiwanese missile's 2,500 m
    rec['osama_rounds_1228'] = out; return out


def check(t, ok, rec):
    """after the ROC rows (dev builds)"""
    A = t['AmmunitionsJson']; by = {(a['Name'] or '').strip(): a for a in A.values() if a}
    if 'ROC MICA EM' not in by: return 'no ROC rows'
    for a, b in ((MICA, 'ROC MICA EM'), ('EU MICA IR (UK ASRAAM (Missile A2A AIM9 Plane))', 'ROC MICA IR')): ok(all(by[a][k] == v for k, v in by[b].items() if k not in KEEP), (a, 'as', b, {k: (by[a][k], v) for k, v in by[b].items() if k not in KEEP and by[a][k] != v}))
    ok(rec['roc_shawn_1209']['heli_ammo'][str(by['ROC MICA EM']['Id'])] == next(iter(rec['euro_heli_ammo'].values())), 'the same reach against helicopters'); U = {u['Name']: u for u in t['Units'].values() if u}; ok(all(U['NL AS532U2 Cougar'][k] == U['ROC EC225'][k] for k in ('Cost', 'InfantrySlots', 'Role', 'Stealth', 'Weight')), 'the Cougar as our EC225'); return 'as the Taiwanese rows'


def prices(t, g, ok, rec):
    rows, one = _tools(t, ok); out = {}
    for name, (was, now) in {'UK Bulldog': (25, 50), 'EU NL Spike': (100, 85)}.items(): u = one('Units', name); ok(t['Units'][u]['Cost'] == was, (name, t['Units'][u]['Cost'])); g.put('Units', u, {'Cost': now}); out[name] = [was, now]
    rec['osama_prices_1228'] = out; return out


def names(t, g, ok, rec):
    W, A, T = t['WeaponsJson'], t['AmmunitionsJson'], t['TurretsJson']; rows, one = _tools(t, ok); new = {}
    for tid, w, a, name in ((1007, 772, 464, 'CAMM'), (1037, 774, 603, 'CAMM-ER')):
        ok([r['WeaponId'] for r in rows('TurretWeaponsJson', TurretId=tid)] == [w] and {r['AmmunitionId'] for r in rows('WeaponAmmunitionsJson', WeaponId=w)} == {a}, (tid, 'the NASAMS row'))
        na, nw, nt = g.add('AmmunitionsJson', A[a], {'Name': f'EU {name}', 'HUDName': name}), g.add('WeaponsJson', W[w], {'Name': f'EU {name}', 'HUDName': name}), g.add('TurretsJson', T[tid], {'Name': f'EU MainTurret {name}'}); g.add('TurretWeaponsJson', rows('TurretWeaponsJson', TurretId=tid)[0], {'TurretId': nt, 'WeaponId': nw}); new[tid] = (nt, w, nw, a, na, name)
    out = {'rounds': {n[5]: n[4] for n in new.values()}, 'weapons': {n[5]: n[2] for n in new.values()}, 'units': {}}
    for unit in ('TEST UK Sky Sabre', 'IT Grifo'):
        u = one('Units', unit); ui = {}
        for tid, (nt, w, nw, a, na, name) in new.items():
            r, = rows('TurretUnitsJson', UnitId=u, TurretId=tid); g.put('TurretUnitsJson', r['Id'], {'TurretId': nt}); r, = rows('WeaponAmmunitionsJson', UnitId=u, WeaponId=w); g.put('WeaponAmmunitionsJson', r['Id'], {'WeaponId': nw, 'AmmunitionId': na})
            o, = [o for m in rows('ModificationsJson', UnitId=u) for o in rows('OptionsJson', ModificationId=m['Id']) if o['Turret0Id'] == tid]; g.put('OptionsJson', o['Id'], {'Turret0Id': nt, 'UIName': f'6x {name}'}); ui[f'6x {name}'] = o['Cost']
        out['units'][unit] = ui
    rec['osama_camm_1228'] = out; return out


def sead(t, g, ok, rec):
    U = t['Units']; rows, one = _tools(t, ok); a, b = one('Units', 'UK F-35A Lightning'), one('Units', 'NLDE F-35A Lightning II'); (ma,), (mb,) = rows('ModificationsJson', UnitId=a), rows('ModificationsJson', UnitId=b); o, = [o for o in rows('OptionsJson', ModificationId=mb['Id']) if 'SEAD' in o['UIName']]
    old = rows('OptionsJson', ModificationId=ma['Id']); at = {o[f'Turret{i}Id'] for i in range(1, 21) if o[f'Turret{i}Id']}; have = {r['TurretId'] for r in rows('TurretUnitsJson', UnitId=a)}
    g.add('OptionsJson', o, {'ModificationId': ma['Id'], 'Name': f"EU UK F-35A Lightning {o['UIName']}", 'IsDefault': False, 'Order': max(x['Order'] or 0 for x in old) + 1})
    for i in sorted(at - have): g.add('TurretUnitsJson', next(r for r in rows('TurretUnitsJson', UnitId=b) if r['TurretId'] == i), {'UnitId': a})
    fires = {r['WeaponId'] for r in rows('WeaponAmmunitionsJson', UnitId=a)}
    for w in sorted({r['WeaponId'] for i in at for r in rows('TurretWeaponsJson', TurretId=i)} - fires): g.add('WeaponAmmunitionsJson', rows('WeaponAmmunitionsJson', UnitId=b, WeaponId=w)[0], {'UnitId': a})
    rec['osama_uk_sead_1228'] = {'unit': a, 'loadout': o['UIName'], 'cost': o['Cost']}; return rec['osama_uk_sead_1228']


def cards(t, g, ok, rec):
    U, SA = t['Units'], t['SpecializationsJson']; rows, one = _tools(t, ok); out = {}; f = osama_mars_1228.clone
    for source, name, hud, spec in (('Mi-38T', 'NL AS532U2 Cougar', 'AS532U2 Cougar', NL), ('AH-64D Apache', 'NL AH-64D Apache', 'AH-64D Apache', NL), ('TEST FR CAESAR', 'IT Pegaso', 'Pegaso', IT), ('DE RCH 155', 'IT Hitfire 155', 'Hitfire 155', IT)): out[hud] = f(t, g, ok, source, name, hud, spec)
    u = out['AS532U2 Cougar']['unit']; g.put('Units', u, COUGAR); out['AS532U2 Cougar']['cost'] = COUGAR['Cost']; seats = U[u]['InfantrySlots']; ch47 = [r for r in rows('TransportAvailabilitiesJson') if U[r['UnitId']]['Name'] == 'NL CH-47F Chinook' or U[r['UnitId']]['HUDName'] == 'CH-47F Chinook' and t['SpecializationAvailabilitiesJson'][r['SpecializationAvailabilityId']]['SpecializationId'] == NL]; n = []
    for r in ch47:
        s = t['SpecializationAvailabilitiesJson'][r['SpecializationAvailabilityId']]['UnitId']
        if len(rows('SquadMembersJson', UnitId=s)) <= seats: g.add('TransportAvailabilitiesJson', r, {'UnitId': u}); n.append(U[s]['HUDName'])
    ok(len(n) >= 8, ('Dutch and German squads that ride the Cougar', n)); out['AS532U2 Cougar']['squads'] = len(n)
    c = one('Units', 'DE MAN HX77'); have = rows('SpecializationAvailabilitiesJson', UnitId=c); ok(U[c]['Role'] == 14 and IT not in {r['SpecializationId'] for r in have}, 'the supply truck, no card in Italy yet'); g.add('SpecializationAvailabilitiesJson', have[0], {'SpecializationId': IT, 'MaxAvailabilityXp0': 6}); out['MAN HX77'] = {'unit': c, 'specs': sorted(r['SpecializationId'] for r in rows('SpecializationAvailabilitiesJson', UnitId=c))}
    rec['osama_cards_more_1228'] = out; return out


def icons(t, g, ok, rec):
    """after the last change of a picture. Osama 28 Dec 2026: "Wildcat Martlet loadouts need to actually look like martlet launchers", 22:3x: he meant the loadout icons. The Wildcat HMA2 showed the Hydra pod"""
    W, O = t['WeaponsJson'], t['OptionsJson']; w = [i for i, r in W.items() if r and r['HUDName'] == 'Martlet' and r['HUDIcon'] == 'HYDRA_x7_PYLON']; o = [i for i, r in O.items() if r and '(Martlet)' in str(r.get('UIName')) and r['OptionPicture'] == 'HYDRA_x7_PYLON']
    ok(len(w) == len(o) == 2, ('two Martlet launchers, two loadouts', w, o)); [g.put('WeaponsJson', i, {'HUDIcon': 'FA_PLA_MARTLET'}) for i in w]; [g.put('OptionsJson', i, {'OptionPicture': 'FA_PLA_LOADOUT_MARTLET'}) for i in o]; rec['osama_martlet_icon_1228'] = {'weapons': w, 'options': {i: O[i]['UIName'] for i in o}}; return rec['osama_martlet_icon_1228']


def apply(t, g, ok, rec): return {f.__name__: f(t, g, ok, rec) for f in (rounds, prices, names, sead, cards)}
