"""Orders of Osama, 29 Dec 2026, 13:17 to 13:46 PST (#virgil-fable): "France add a Nuclear Rafale that's 1500 pts"; "France and Germany don't have PRSM";
"Germany's M270 and the French one are not the extended range versions, UK gets the extended range version in its mech spec";
"we're going to replace the sMG-Trup over the panzergren MG3 team. sMG-Trupp is 7 man and has 3 MG3 Feldlafette and the rest of have rifles, they'res 60 pts".
(The other lines of the same half hour are where their cards are made: the SAED squad, the seven-man Panzergrenadiere and the new sMG-Trupp in eurocorp_infantry_1224.py, the
Jaguar's gun and reverse speed in euro_vehicle_weapons_1229.py, the two squad pictures in osama_cards_squads_1229.py.)

- Rafale B F3-R, France (spec 24), dev only, one card: the nuclear strike plane of the Forces aériennes stratégiques. A copy of the Rafale C F3-R card (body, speed, jammer, gun) with one
  package: one ASMP-A on the centre station (the F-16 body's station 9, where the base game hangs the jammer pod), MICA IR on the wingtips and MICA EM on the outer pylons.
  ASMP-A = the base game's Kh-102 Nuke, its one nuclear cruise missile (Tu-160): round and launcher row in every number (Osama 28 Dec: no made-up stats). The pylon is the SCALP-EG's,
  and the missile in flight shows the same body. Price as the base game writes its nuclear bombers: the plane's price (145, the Rafale C F3-R's) plus the package, together 1500.
  The package carries the Kh-102 package's two time fields (TimeModifierRefund, TimeModifierResurrect).
  It shows our Rafale C, a single-seater (tools/native-models/native_hook.py MODEL_OF); Osama has no two-seat model (28 Dec 18:17).
- M270: the LRU and the MARS II were exact copies of the M270A2 GMLRS, PrSM package included. First order: neither army has the PrSM. Second order, half an hour later: theirs is
  not the extended range launcher. Both cards are now copies of the base game's M270A1 MLRS (osama_mars_1228.py, osama_orders_0340_1229.py): 200 points, rockets of 5,500 m instead
  of 6,200 m, HE and cluster at +40. The M270A1's one ballistic package is the ATACMS, which neither army has either (Virgil's decision, by his reason for the PrSM): the package,
  its launcher row on the card and its rounds leave both cards. In mod/option-ids.json the slot and the HE and cluster lines keep their numbers under the new names; the PrSM lines
  are marked 'gone: '.
- M270B1 (United Kingdom): the extended range launcher, the copy of the M270A2 GMLRS with its PrSM as it was. Its one card moves from the Special Air Service spec (91) to the
  mech spec (80, Iron Division: the launchers belong to the 3rd Division's deep fires). One spec a unit, so the SAS spec no longer has it.
- Panzergrenadiere MG3 (EU DE MG-Gruppe): the squad leaves, the sMG-Trupp stands in its place in the German spec. Its line stays in eurocorp_infantry_1224.SQUADS and the
  unit is taken out here with every row, so that no later squad gets another number; its number stays empty.
- Ajax Recce (14:03: "ajax needs a recon version (what would the british call recon, recce?) where its just the vehicle"): a second card beside the Ajax in the Iron Division,
  dev only. A copy of the Ajax card (hull, options, three cards; its 40 mm gun comes with euro_vehicle_weapons_1229.py) changed as the base game changes its own Bradley into its
  recon vehicle, the M7 BFIST: Recon tab and role, Very Good Optics, a laser designator in place of the supply ability, and the same price step (M2A3 65 -> BFIST 70: Ajax 70 ->
  75). No seats, his word (the BFIST has three). It shows the Ajax's model (native_hook.MODEL_OF). The British Army's own name for the turreted vehicle is plain Ajax, its
  troop carrier is the Ares; "Recce" is the Army's word for reconnaissance.
- Ajax v2 (14:09: "I downloaded new Ajax and Areas models, Ares is new, the Ajax we can make it V2 so that we can compare"): a card beside the Ajax for his new Ajax model, as
  the v2 cards of 28 Dec: every number of the Ajax card, dev only, Iron Division. It shows the old Ajax until a native set has a model under its own name
  (native_hook.OWN_FIRST). The Ares card comes with its model (BA Codex).
- Skyranger 30 for Germany (14:15, of the Skyranger in his Boxer model pack: "I think this model sky ranger we can give to Germany"; just before: "I don't really want to replace
  the current RCT30 and Skyrangers we have now because they're good"): the Skyranger 30 we have stays in the marine spec (92) with its model. A twin card 'DE Skyranger 30 v2'
  in Germany's own spec (25) takes the pack's model: every number of the old card, dev only. It shows the old model until a native set has one under its name (OWN_FIRST).
early() runs last in the 'euro' block, so that no number moves: the cards and the package. late() runs at the end of the batch after the European vehicle weapons, whose rows keep
their numbers that way: the ASMP-A's round, launcher row and pylon, and the package's centre station. verify() follows it. Nothing here has been seen in the game."""
EMPTY, FR, TOTAL = 160, 24, 1500
SRC, NAME, HUD = 'FR Rafale C', 'FR Rafale B', 'Rafale B F3-R'
PACKAGE = 'Nuclear strike (ASMP-A)'
NO_MISSILE = ('FR LRU', 'DE MARS II')   # copies of the M270A1 MLRS without its ATACMS package
M270B1, MECH, SAS = 'UK M270B1', 80, 91
AJAX, RECCE, RECCE_HUD, BRADLEY, BFIST = 'TEST UK Ajax', 'UK Ajax Recce', 'Ajax Recce', 'M2A3 Bradley', 'M7 BFIST'
AJAX2, AJAX2_HUD = 'UK Ajax v2', 'Ajax v2'
SKY, SKY2, SKY_HUD, GERMANY = 'DE Skyranger 30', 'DE Skyranger 30 v2', 'Skyranger 30', 25
SQUAD_OUT, SQUAD_IN = 'EU DE MG-Gruppe', 'EU DE sMG-Trupp'
LINKS = ('UnitArmorsJson', 'UnitPropulsionsJson', 'UnitAbilitiesJson', 'SensorUnitsJson')
FIELDS = [f'Turret{i}Id' for i in range(21)]
OWN = {'Id', 'Name', 'HUDName', 'ModelFileName'}


def _tools(t, ok):
    rows = lambda tab, **kw: sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])
    def one(tab, name):
        ids = [i for i, r in t[tab].items() if r and (r.get('Name') or '').strip() == name]; ok(len(ids) == 1, (name, 'one row in', tab, ids)); return ids[0]
    return rows, one


def early(t, g, ok, rec):
    U, W, A, T = (t[k] for k in ('Units', 'WeaponsJson', 'AmmunitionsJson', 'TurretsJson')); rows, one = _tools(t, ok); out = {'no missile': {}}
    weapons = lambda tid: [r['WeaponId'] for r in rows('TurretWeaponsJson', TurretId=tid)]
    options = lambda uid: [o for m in rows('ModificationsJson', UnitId=uid) for o in rows('OptionsJson', ModificationId=m['Id'])]

    # the Panzergrenadiere MG3 squad leaves
    s = one('Units', SQUAD_OUT); n = one('Units', SQUAD_IN); cards = {r['Id'] for r in rows('SpecializationAvailabilitiesJson', UnitId=s)}; gone = 0
    ok(U[s]['Type'] == 2 and U[s]['HUDName'] == 'Panzergrenadiere MG3' and len(rows('SquadMembersJson', UnitId=n)) == 7 and U[n]['Cost'] == 60, (SQUAD_OUT, 'the squad that leaves', SQUAD_IN, 'seven men, 60 points'))
    for i in [i for i, r in t['TransportAvailabilitiesJson'].items() if r and r['SpecializationAvailabilityId'] in cards]: g.remove('TransportAvailabilitiesJson', i); gone += 1
    for tab in t:
        if tab == 'Units': continue
        for i in [i for i, r in t[tab].items() if r and r.get('UnitId') == s]: g.remove(tab, i); gone += 1
    g.remove('Units', s); out['squad out'] = {'unit': s, 'hud': 'Panzergrenadiere MG3', 'rows': gone, 'in its place': U[n]['HUDName']}

    # the French and the German launcher: the M270A1 MLRS without its ballistic missile
    for name in NO_MISSILE:
        u = one('Units', name); atacms = [o for o in options(u) if o['UIName'] == 'Custom_Option_ATACMS_ballistic']; ok(len(atacms) == 1 and U[u]['Cost'] == 200, (name, 'a copy of the M270A1 MLRS: 200 points, one ATACMS package')); tid = atacms[0]['Turret0Id']
        ok(all(A[r['AmmunitionId']]['HUDName'] == 'ATACMS' for w in weapons(tid) for r in rows('WeaponAmmunitionsJson', UnitId=u, WeaponId=w)), (name, 'the ATACMS launcher row'))
        g.remove('OptionsJson', atacms[0]['Id'])
        for r in rows('TurretUnitsJson', UnitId=u, TurretId=tid): g.remove('TurretUnitsJson', r['Id'])
        for w in weapons(tid):
            for r in rows('WeaponAmmunitionsJson', UnitId=u, WeaponId=w): g.remove('WeaponAmmunitionsJson', r['Id'])
        out['no missile'][name] = {'unit': u, 'cost': U[u]['Cost'], 'packages': {o['UIName']: o['Cost'] for o in options(u)},
                                   'rockets_m': sorted({2 * A[r['AmmunitionId']]['GroundRange'] for r in rows('WeaponAmmunitionsJson', UnitId=u)})}

    # the British launcher: to the mech spec
    b = one('Units', M270B1); card, = rows('SpecializationAvailabilitiesJson', UnitId=b)
    ok(card['SpecializationId'] == SAS and U[b]['Cost'] == 275 and any('PrSM' in A[r['AmmunitionId']]['Name'] for r in rows('WeaponAmmunitionsJson', UnitId=b)), (M270B1, 'in the SAS spec, the M270A2 GMLRS with its PrSM'))
    g.put('SpecializationAvailabilitiesJson', card['Id'], {'SpecializationId': MECH}); out[M270B1] = {'unit': b, 'spec': MECH, 'cards': card['MaxAvailabilityXp0'], 'cost': U[b]['Cost']}

    # the card
    p = one('Units', SRC); ok(not any(u and u.get('Name') == NAME for u in U.values()) and U[p]['Type'] == 16 and U[p]['HUDName'] == 'Rafale C F3-R', (NAME, 'name free; the source is the Rafale C F3-R'))
    heavy, = [o for o in options(p) if o['UIName'] == 'Heavy CAP (MICA EM)']; tip, em = heavy['Turret7Id'], heavy['Turret5Id']
    ok([W[w]['HUDName'] for x in (tip, em) for w in weapons(x)] == ['MICA IR', 'MICA EM'] and heavy['Turret9Id'] == EMPTY, 'Rafale C: MICA IR on the tips, MICA EM on the outer pylons, the centre station empty')
    d = dict(U[p]); d.pop('Id'); d.update({'Name': NAME, 'HUDName': HUD, 'OriginalCost': 0, 'Description': None, 'OriginalName': None, 'DisplayInArmory': True}); uid = g.add('Units', d)
    for tab in LINKS:
        for r in rows(tab, UnitId=p): g.add(tab, r, {'UnitId': uid})
    link = rows('TurretUnitsJson', UnitId=p); gun = [r for r in link if any(W[w]['Type'] == W[88]['Type'] for w in weapons(r['TurretId']))]; ok(len(gun) == 1, (SRC, 'one gun', len(gun)))
    carried = [gun[0]['TurretId'], EMPTY, tip, em]
    for x in carried: g.add('TurretUnitsJson', link[0], {'UnitId': uid, 'TurretId': x})
    for r in rows('WeaponAmmunitionsJson', UnitId=p):
        if any(r['WeaponId'] in weapons(x) for x in carried): g.add('WeaponAmmunitionsJson', r, {'UnitId': uid})
    g.add('SpecializationAvailabilitiesJson', rows('SpecializationAvailabilitiesJson', UnitId=p)[0], {'UnitId': uid, 'SpecializationId': FR, 'MaxAvailabilityXp0': 1})
    slot, = rows('ModificationsJson', UnitId=p); nm = g.add('ModificationsJson', slot, {'UnitId': uid, 'Name': f'EU loadout {NAME}', 'UIName': 'Custom_Slot_Weapon_package', 'Order': 0})
    nuke, = [o for o in t['OptionsJson'].values() if o and o.get('UIName') == 'Custom_Option_Kh102_nuke']
    at = {f'Turret{i}Id': EMPTY for i in range(1, 10)}; at.update({'Turret7Id': tip, 'Turret8Id': tip, 'Turret5Id': em, 'Turret6Id': em})   # station 9: late()
    no = g.add('OptionsJson', heavy, {**{k: 0 for k in FIELDS}, **at, 'ModificationId': nm, 'Name': f'EU {NAME} {PACKAGE}', 'UIName': PACKAGE, 'Cost': TOTAL - U[uid]['Cost'], 'OptionPicture': nuke['OptionPicture'],
                                 'IsDefault': True, 'Order': 0, 'TimeModifierRefund': nuke['TimeModifierRefund'], 'TimeModifierResurrect': nuke['TimeModifierResurrect']})
    out[NAME] = {'unit': uid, 'hud': HUD, 'copy_of': f'{SRC} ({p})', 'plane': U[uid]['Cost'], 'package': TOTAL - U[uid]['Cost'], 'cards': 1, 'option': no}
    # after the Rafale B, which keeps its number 7249 (it is in build 608)
    # Ajax Recce: the Ajax card with the base game's step from the M2A3 Bradley to the M7 BFIST
    import osama_mars_1228
    aj, br, bf = (one('Units', n) for n in (AJAX, BRADLEY, BFIST)); AB = t['AbilitiesJson']
    ok(U[bf]['CategoryType'] == 0 and U[bf]['Role'] == 13 and U[aj]['CategoryType'] == 2 and U[aj]['InfantrySlots'] == 7 and U[bf]['Stealth'] == U[aj]['Stealth'], 'the BFIST: recon tab and role; the Ajax: vehicles tab, seven seats')
    eye, = [r['SensorId'] for r in rows('SensorUnitsJson', UnitId=bf) if t['SensorsJson'][r['SensorId']].get('IsDefault')]
    laser, = [r['AbilityId'] for r in rows('UnitAbilitiesJson', UnitId=bf) if AB[r['AbilityId']]['Name'].strip() == 'Laser Veh']
    supply, = [r['AbilityId'] for r in rows('UnitAbilitiesJson', UnitId=aj) if AB[r['AbilityId']]['Name'].strip() == 'Supply Light']
    c = osama_mars_1228.clone(t, g, ok, AJAX, RECCE, RECCE_HUD, MECH); rc = c['unit']
    g.put('Units', rc, {'CategoryType': 0, 'Role': U[bf]['Role'], 'InfantrySlots': 0, 'Cost': U[aj]['Cost'] + U[bf]['Cost'] - U[br]['Cost']})
    sen, = rows('SensorUnitsJson', UnitId=rc); g.put('SensorUnitsJson', sen['Id'], {'SensorId': eye})
    for r in rows('UnitAbilitiesJson', UnitId=rc, AbilityId=supply): g.put('UnitAbilitiesJson', r['Id'], {'AbilityId': laser})
    swapped = 0
    for o in options(rc):
        new = {k: laser for k in ('Ability1Id', 'Ability2Id', 'Ability3Id') if o.get(k) == supply}
        if new: g.put('OptionsJson', o['Id'], new); swapped += 1
    ok(swapped == 2 and not rows('TransportAvailabilitiesJson', UnitId=rc), (RECCE, 'laser for supply in both protection packages; nobody rides it', swapped))
    out[RECCE] = {'unit': rc, 'hud': RECCE_HUD, 'copy_of': c['copy_of'], 'cost': U[rc]['Cost'], 'cards': c['cards'], 'tab': 'Recon', 'optics': t['SensorsJson'][eye]['Name'], 'seats': 0}
    c = osama_mars_1228.clone(t, g, ok, AJAX, AJAX2, AJAX2_HUD, MECH); out[AJAX2] = {k: c[k] for k in ('unit', 'copy_of', 'cost', 'cards')}   # after the Recce: 7251
    ok([r['SpecializationId'] for r in rows('SpecializationAvailabilitiesJson', UnitId=one('Units', SKY))] == [92], (SKY, 'in the marine spec'))
    c = osama_mars_1228.clone(t, g, ok, SKY, SKY2, SKY_HUD, GERMANY); out[SKY2] = {k: c[k] for k in ('unit', 'copy_of', 'cost', 'cards')}   # 7252
    rec['osama_orders_1317_1229'] = out; return out


def late(t, g, ok, rec):
    """The ASMP-A: the Kh-102 Nuke's round and launcher row on a pylon like the SCALP-EG's, on the centre station of the package."""
    W, A, T = (t[k] for k in ('WeaponsJson', 'AmmunitionsJson', 'TurretsJson')); rows, one = _tools(t, ok); r = rec['osama_orders_1317_1229'][NAME]; uid = r['unit']
    weapons = lambda tid: [x['WeaponId'] for x in rows('TurretWeaponsJson', TurretId=tid)]
    kt = one('TurretsJson', 'BayTurret Tu160 1xKh102'); kw, = weapons(kt); ka, = {x['AmmunitionId'] for x in rows('WeaponAmmunitionsJson', WeaponId=kw)}
    st = one('TurretsJson', 'EU PylonTurret JSM SCALP-EG'); sw, = weapons(st); sa, = {x['AmmunitionId'] for x in rows('WeaponAmmunitionsJson', WeaponId=sw)}
    ok(A[ka]['HUDName'] == 'Kh-102 Nuke' and A[ka]['Damage'] == 666 and A[ka]['TrajectoryType'] == A[sa]['TrajectoryType'], 'the Kh-102 Nuke: a cruise missile as the SCALP-EG')
    na = g.add('AmmunitionsJson', A[ka], {'Name': f"EU ASMP-A ({A[ka]['Name'].strip()})", 'HUDName': 'ASMP-A Nuke', 'ModelFileName': A[sa]['ModelFileName']})
    nw = g.add('WeaponsJson', W[kw], {'Name': f"EU ASMP-A x1 ({W[kw]['Name'].strip()})", 'HUDName': 'ASMP-A Nuke'})
    nt = g.add('TurretsJson', T[st], {'Name': 'EU PylonTurret ASMP-A'})
    for x in rows('TurretWeaponsJson', TurretId=st): g.add('TurretWeaponsJson', x, {'TurretId': nt, 'WeaponId': nw})
    g.add('TurretUnitsJson', rows('TurretUnitsJson', UnitId=uid)[0], {'UnitId': uid, 'TurretId': nt})
    g.add('WeaponAmmunitionsJson', rows('WeaponAmmunitionsJson', WeaponId=kw)[0], {'UnitId': uid, 'WeaponId': nw, 'AmmunitionId': na, 'Quantity': 1})
    ok(t['OptionsJson'][r['option']]['Turret9Id'] == EMPTY, (NAME, 'centre station free')); g.put('OptionsJson', r['option'], {'Turret9Id': nt})
    r.update({'round': na, 'launcher': nw, 'pylon': nt, 'like': [ka, kw]}); return {k: r[k] for k in ('round', 'launcher', 'pylon', 'like')}


def verify(t, ok, rec):
    """At the end of the batch: the ASMP-A is still the Kh-102 Nuke in every number, the card costs 1500 with its one package, no PrSM on the two launchers."""
    U, W, A = (t[k] for k in ('Units', 'WeaponsJson', 'AmmunitionsJson')); rows, one = _tools(t, ok); r = rec['osama_orders_1317_1229'][NAME]; ka, kw = r['like']
    diff = lambda x, y: sorted(k for k in x if x[k] != y[k] and k not in OWN)
    ok(not diff(A[r['round']], A[ka]) and not diff(W[r['launcher']], W[kw]), ('ASMP-A = Kh-102 Nuke in every number', diff(A[r['round']], A[ka]), diff(W[r['launcher']], W[kw])))
    uid = r['unit']; opts = [o for m in rows('ModificationsJson', UnitId=uid) for o in rows('OptionsJson', ModificationId=m['Id'])]
    ok(len(opts) == 1 and opts[0]['IsDefault'] and U[uid]['Cost'] + opts[0]['Cost'] == TOTAL and [x['MaxAvailabilityXp0'] for x in rows('SpecializationAvailabilitiesJson', UnitId=uid)] in ([1], []), (NAME, 'one package, 1500 together, one card (none in a release build: dev only)'))
    ok([(W[x['WeaponId']]['HUDName'], x['Quantity']) for x in rows('WeaponAmmunitionsJson', UnitId=uid, WeaponId=r['launcher'])] == [('ASMP-A Nuke', 1)], (NAME, 'one ASMP-A'))
    ok(not any(u and u.get('Name') == SQUAD_OUT for u in U.values()) and not any(x and x.get('UnitId') == rec['osama_orders_1317_1229']['squad out']['unit'] for tab in t if tab != 'Units' for x in t[tab].values()), (SQUAD_OUT, 'no row left'))
    for name in NO_MISSILE:
        u = one('Units', name); load = rows('WeaponAmmunitionsJson', UnitId=u)
        ok(sorted(A[x['AmmunitionId']]['HUDName'] for x in load) == ['227mm Cluster', '227mm HE'] and {A[x['AmmunitionId']]['GroundRange'] for x in load} == {2750.0} and U[u]['Cost'] == 200
           and sorted((o['UIName'], o['Cost']) for m in rows('ModificationsJson', UnitId=u) for o in rows('OptionsJson', ModificationId=m['Id'])) == [('Custom_Option_Cluster_warheads', 40), ('Custom_Option_HE_warheads', 40)], (name, 'the M270A1: HE and cluster rockets of 5,500 m, no missile'))
    rc, aj = one('Units', RECCE), one('Units', AJAX); gun = lambda u: sorted((W[x['WeaponId']]['HUDName'].strip(), A[x['AmmunitionId']]['HUDName'], x['Quantity']) for x in rows('WeaponAmmunitionsJson', UnitId=u))
    ok(gun(rc) == gun(aj) and any(n == 'CT40 40mm' for n, _, _ in gun(rc)) and (U[rc]['CategoryType'], U[rc]['Role'], U[rc]['InfantrySlots'], U[rc]['Cost']) == (0, 13, 0, U[aj]['Cost'] + 5)
       and [t['SensorsJson'][x['SensorId']]['Name'] for x in rows('SensorUnitsJson', UnitId=rc)] == ['Very Good Optics'], (RECCE, 'the Ajax\'s weapons; recon tab, no seats, Very Good Optics, 5 points over the Ajax', gun(rc)))
    v2 = one('Units', AJAX2); ok(gun(v2) == gun(aj) and all(U[v2][k] == U[aj][k] for k in ('Cost', 'CategoryType', 'Role', 'InfantrySlots', 'Stealth')), (AJAX2, 'the Ajax in every number'))
    ok(gun(one('Units', SKY2)) == gun(one('Units', SKY)) and U[one('Units', SKY2)]['Cost'] == U[one('Units', SKY)]['Cost'], (SKY2, 'the Skyranger 30 in every number'))
    b = one('Units', M270B1); ok([x['SpecializationId'] for x in rows('SpecializationAvailabilitiesJson', UnitId=b)] in ([MECH], []) and {A[x['AmmunitionId']]['GroundRange'] for x in rows('WeaponAmmunitionsJson', UnitId=b) if 'MLRS' in A[x['AmmunitionId']]['Name']} == {3100.0}, (M270B1, 'mech spec, rockets of 6,200 m'))
    return {'ASMP-A': [A[r['round']]['Damage'], A[r['round']]['GroundRange'], A[r['round']]['HealthAOERadius']], NAME: U[uid]['Cost'] + opts[0]['Cost'], 'M270A1 without missile': list(NO_MISSILE), M270B1: MECH}
