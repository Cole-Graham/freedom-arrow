"""The model packs Osama bought on 29 Dec 2026 (14:03 to 14:27 PST, #virgil-fable; passed on by Virgil, V315 to V324): what shows on the models, and the Ares.
"Ajax can add bar armor as a protection option and the RWS as a weapon option, ares gets the cage armor optional too, camoflage is the recon version"; "Bulldog we have a mortar, then we have the basic green and
black unarmored, then the bar armor, then the Iraq 2007, then the RWS, 4 variants"; "Warrior variants, this replaces our baseline warrior"; "scimitar we have a lot of paints and ugrade packages";
"build all of these models and with the next set of changes build a new dev candidate". All dev only.

How the game shows an armour choice: the armour row names a part of the vehicle's own model (ArmorsJson.ModelFileName), which UnitModelBuilder.InitArmors switches on. So each choice below has an armour row
of its own that names our part (NODES); no other number of the row differs from the row it copies, except where this list says so.
- Cage step (Virgil V315/V316, the base game's Custom_Option_Cage_armor): +10, HEAT 150 front, sides and rear, KE as the plain vehicle.
- UK Ajax v2 (7251): plain and "Bar armour"; the BUSK and BUSK III kits leave this card. New weapon slot: none (default), or the L111A1 HMG on the remote station, +10: the base game's price for the same gun on
  the roof of a turreted vehicle (Leopard 2A8, Custom_Option_M2_HMG). The gun is the M2 Browning's row, 200 rounds as on every base game carrier. The Iron Fist choice keeps its price and abilities; it no longer
  names a turret, because the weapon slot does.
- UK Ares (7259): the Ajax's hull, armour, speed and engine choice, no turret, four seats; the M2 station of the M1283 AMPV under its British name. 25 points, the price of the M1283 AMPV in the mod (50 in the base
  game), the one carrier with this armour (100 / 80 / 60) and this station. Cage step. Every squad of the Iron Division with four men or fewer rides it.
- UK Ares Recce (7260): the Ares with the step from the M2A3 Bradley to the M7 BFIST, as the Ajax Recce: recon tab and role, Very Good Optics, laser designator for the supplies, +5 points. It keeps its seats and riders.
- UK Bulldog v2 (7253): plain = the M113A3's own armour (row 148), 25 points; "Bar armour" = the M113A3's cage (row 149), +10; "Iraq 2007" = the old Bulldog card's armour (Osama 28 Dec: HEAT 700 front and
  sides, KE 75), +25, so that this vehicle costs what the old card costs. New weapon choice: the L111A1 HMG on the remote station, free, the price of the M2 on the M1283 AMPV.
- UK Warrior (7001): "Applique armour" is the card's +10 choice under a new name; "TES(H)" is new: the Bradley's BUSK III numbers as the mod has them, +25.
- UK FV107 Scimitar (7255): "Bar armour", the cage step, beside the base game's own Custom_Option_Uparmored.
- Mirage 2000D RMV (Virgil V324): its two loadouts with ONE heavy store (SCALP-EG, GBU-50) carry it on the centre station; station 1 is a wing pylon.
early() runs last in the 'euro' block; late() after the European vehicle weapons: a turret row of its own for every vehicle whose station or turret is a prefab of ours (tools/native-models/native_hook.py TURRETS).
Nothing here has been seen in the game."""
EMPTY, MECH = 160, 80
AJAX2, ARES, ARES_R, BULL2, WARRIOR, SCIM, MIRAGE = 'UK Ajax v2', 'UK Ares', 'UK Ares Recce', 'UK Bulldog v2', 'UK Warrior', 'UK FV107 Scimitar', 'FR Mirage 2000D RMV'
CAGE = {'HeatArmorFront': 150, 'HeatArmorSides': 150, 'HeatArmorRear': 150}
CAGE_UI, HMG_UI = 'Custom_Option_Cage_armor', 'L111A1 HMG'
SLOTS = [f'Turret{i}Id' for i in range(21)]
ABIL = [f'Ability{i}Id' for i in range(1, 4)]
# vehicle -> (base game's turret prefab -> our prefab). A row of its own per vehicle; native_hook.TURRETS puts the address in once a set has it.
OWN_TURRETS = {'UK Ajax v2': 'ajaxv2', 'UK Ajax Recce': 'ajaxrecce', ARES: 'ares', ARES_R: 'aresrecce', BULL2: 'bulldog', 'UK FV432 Mortar': 'fv432mortar', SCIM: 'scimitar', 'UK Stormer HVM v2': 'stormerv2', 'TEST UK Boxer MIV': 'boxermiv',
               'DE GTK Boxer v2': 'gtkboxerv2', 'DE Skyranger 30 v2': 'skyrangerv2'}


def _tools(t, ok):
    rows = lambda tab, **kw: sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])
    def one(tab, name):
        ids = [i for i, r in t[tab].items() if r and (r.get('Name') or '').strip() == name]; ok(len(ids) == 1, (name, 'one row in', tab, ids)); return ids[0]
    return rows, one


def early(t, g, ok, rec):
    import osama_mars_1228
    U, W, A, T, AR, AB, S = (t[k] for k in ('Units', 'WeaponsJson', 'AmmunitionsJson', 'TurretsJson', 'ArmorsJson', 'AbilitiesJson', 'SensorsJson')); rows, one = _tools(t, ok); out = {}
    guns = lambda tid: rows('TurretWeaponsJson', TurretId=tid)
    slot = lambda uid, ui: next(iter([m for m in rows('ModificationsJson', UnitId=uid) if m['UIName'] == ui]), None)
    opts = lambda m: sorted(rows('OptionsJson', ModificationId=m['Id']), key=lambda o: o['Order'] or 0)

    def armour(name, plan):
        """plan: [(UIName, picture, price, source armour row, our part or None, own numbers, the option of the slot it keeps or None)]; the first is the default. Every option names a row of the card's own."""
        uid = one('Units', name); m = slot(uid, 'Custom_Slot_Armor'); have = {o['UIName']: o for o in opts(m)}; ok(have, (name, 'an armour slot')); tpl = next(iter(have.values())); made = []
        for n, (ui, pic, cost, src, node, own, keep) in enumerate(plan):
            row = g.add('ArmorsJson', AR[src], {'Name': f"UKP {name} {ui.replace('Custom_Option_', '')} ({AR[src]['Name'].strip()})", 'ModelFileName': node, 'IsDefault': n == 0, **own}); f = {'ArmorId': row, 'UIName': ui, 'Cost': cost, 'Order': n, 'OptionPicture': pic, 'IsDefault': n == 0}
            if keep: g.put('OptionsJson', have.pop(keep)['Id'], f)
            else: g.add('OptionsJson', tpl, {**f, 'ModificationId': m['Id'], 'Name': f"Armor {name} {ui.replace('Custom_Option_', '')}"})
            made.append(row)
        for o in have.values(): g.remove('OptionsJson', o['Id'])
        ua = rows('UnitArmorsJson', UnitId=uid); ok(ua, (name, 'armour rows'))
        for r in ua[1:]: g.remove('UnitArmorsJson', r['Id'])
        g.put('UnitArmorsJson', ua[0]['Id'], {'ArmorId': made[0]})
        for x in made[1:]: g.add('UnitArmorsJson', ua[0], {'UnitId': uid, 'ArmorId': x})
        out[name] = {'unit': uid, 'cost': U[uid]['Cost'], 'armour': {t['ArmorsJson'][x]['Name']: [AR[x]['ModelFileName'], *(AR[x][k] for k in ('KinArmorFront', 'KinArmorSides', 'KinArmorRear', 'HeatArmorFront', 'HeatArmorSides', 'HeatArmorRear'))] for x in made}}
        return uid
    def armour_of(name, ui):   # the armour row an option of the card names now
        o = next(o for o in opts(slot(one('Units', name), 'Custom_Slot_Armor')) if o['UIName'] == ui); return o['ArmorId']

    ampv, leo = one('Units', 'M1283 AMPV'), one('Units', 'DLC2 Leopard 2A8'); m2 = one('TurretsJson', 'MainTurret AMPV M2'); m2t, = [r for r in rows('TurretUnitsJson', UnitId=ampv) if r['TurretId'] == m2]; hmg, = [r['WeaponId'] for r in guns(m2)]
    m2r, = rows('WeaponAmmunitionsJson', UnitId=ampv, WeaponId=hmg); add_on = next(o['Cost'] for o in opts(slot(leo, 'Custom_Slot_Weapon_package')) if o['UIName'] == 'Custom_Option_M2_HMG'); on_carrier = next(o for o in opts(slot(ampv, 'Custom_Slot_Weapon_package')) if o['UIName'] == 'Custom_Option_M2_HMG')
    ok((U[ampv]['Cost'], add_on, on_carrier['Cost'], m2r['Quantity'], W[hmg]['HUDName'].strip()) == (25, 10, 0, 200, 'M2 Browning'), ('the AMPV 25 points, its M2 station free with 200 rounds, the M2 on a tank turret +10', U[ampv]['Cost'], add_on, on_carrier['Cost'], m2r['Quantity']))

    # --- Ajax v2
    a = one('Units', AJAX2); m = slot(a, 'Custom_Slot_Armor'); plain = armour_of(AJAX2, 'Custom_Option_Default'); ok([AR[plain][k] for k in ('KinArmorFront', 'KinArmorSides', 'KinArmorRear')] == [100, 80, 60], (AJAX2, 'the Bradley\'s plain armour'))
    ps = slot(a, 'Custom_Slot_Protection_system'); base, = [o for o in opts(ps) if o['UIName'] == 'Custom_Option_None']; fist, = [o for o in opts(ps) if o['UIName'] == 'Custom_Option_IronFist_APS']; t0 = base['Turret0Id']
    link = {r['TurretId']: r for r in rows('TurretUnitsJson', UnitId=a)}; ok(set(link) == {t0, fist['Turret0Id']} and [x['WeaponId'] for x in guns(t0)] == [x['WeaponId'] for x in guns(fist['Turret0Id'])], (AJAX2, 'two turret rows with the same guns, plain and Iron Fist'))
    tow = [x for x in guns(t0) if W[x['WeaponId']]['HUDName'].strip().startswith('TOW')]; ok(len(tow) == 1, (AJAX2, 'the Bradley turret\'s missile place, free on the Ajax'))
    twin = {}
    for key, gun in (('sight', None), ('rws', hmg)):   # two turrets of the card's own: with the big sight, with the station in its place (the gun stands where the Bradley's TOW stood)
        twin[key] = g.add('TurretsJson', T[t0], {'Name': f'UKP ajaxv2 {key} ({T[t0]["Name"].strip()})', 'IsDefault': gun is None})
        for x in guns(t0):
            if x['Id'] == tow[0]['Id']:
                if gun: g.add('TurretWeaponsJson', x, {'TurretId': twin[key], 'WeaponId': gun})
            else: g.add('TurretWeaponsJson', x, {'TurretId': twin[key]})
        g.add('TurretUnitsJson', link[t0], {'UnitId': a, 'TurretId': twin[key]})
    for r in link.values(): g.remove('TurretUnitsJson', r['Id'])
    for r in rows('WeaponAmmunitionsJson', UnitId=a, WeaponId=tow[0]['WeaponId']): g.remove('WeaponAmmunitionsJson', r['Id'])
    g.add('WeaponAmmunitionsJson', m2r, {'UnitId': a})
    for o in (base, fist): g.put('OptionsJson', o['Id'], {'Turret0Id': 0})
    ws = g.add('ModificationsJson', slot(ampv, 'Custom_Slot_Weapon_package'), {'UnitId': a, 'Name': f'Weapons {AJAX2}'}); tpl = on_carrier
    for n, (ui, pic, cost, key) in enumerate((('Custom_Option_None', 'EMPTY', 0, 'sight'), (HMG_UI, on_carrier['OptionPicture'], add_on, 'rws'))):
        g.add('OptionsJson', tpl, {'ModificationId': ws, 'Name': f'MainTurret {AJAX2} {key}', 'UIName': ui, 'OptionPicture': pic, 'Cost': cost, 'Order': n, 'IsDefault': n == 0, 'Turret0Id': twin[key]})
    armour(AJAX2, [('Custom_Option_Default', 'ARMOR1', 0, plain, None, {}, 'Custom_Option_Default'), (CAGE_UI, 'ARMOR2', 10, plain, 'Brat', CAGE, None)]); out[AJAX2]['station'] = add_on

    # --- Bulldog v2
    b = one('Units', BULL2); p113, c113, iraq = 148, 149, armour_of('UK Bulldog', 'Custom_Option_Default')
    ok((AR[p113]['Name'].strip(), AR[c113]['Name'].strip()) == ('Armor M113A3 Base', 'Armor M113A3 SLAT'), 'the M113A3 rows'); ok([AR[iraq][k] for k in ('KinArmorFront', 'HeatArmorFront', 'HeatArmorSides')] == [75, 700, 700] and U[one('Units', 'M113A3')]['Cost'] in (25, 30), ('the old Bulldog\'s armour; the M113A3\'s price', AR[iraq], U[one('Units', 'M113A3')]['Cost']))
    g.put('Units', b, {'Cost': 25}); armour(BULL2, [('Custom_Option_Default', 'ARMOR1', 0, p113, None, {}, 'Custom_Option_Default'), ('Custom_Option_Cage_armor_smoke', 'SMOKE_ARMOR', 10, c113, 'Armored', {}, 'Custom_Option_Cage_armor_smoke'), ('Iraq 2007', 'ARMOR3', 25, iraq, 'Iraq', {}, None)])
    m = slot(b, 'Custom_Slot_Armor'); d, c, i = opts(m); g.put('OptionsJson', i['Id'], {k: d.get(k) or 0 for k in ABIL})   # the Iraq kit carries what the plain hull carries (the new option was copied from the slot's first one)
    wm = slot(b, 'Custom_Slot_Weapon_package'); w0 = opts(wm)[0]; bt = w0['Turret0Id']; ok([W[x['WeaponId']]['HUDName'].strip() for x in guns(bt)] == ['M2 Browning'], (BULL2, 'the M2 on the cupola'))
    st = g.add('TurretsJson', T[bt], {'Name': f'UKP bulldog rws ({T[bt]["Name"].strip()})', 'HorizontalRotationSpeed': T[m2]['HorizontalRotationSpeed'], 'IsDefault': False})   # the game shows every default turret of a unit: with the copied True the station stood on the Bulldog in all three loadouts (Osama 30 Dec 2026, 02:33)
    for x in guns(bt): g.add('TurretWeaponsJson', x, {'TurretId': st, 'WeaponId': hmg})
    g.add('TurretUnitsJson', [r for r in rows('TurretUnitsJson', UnitId=b) if r['TurretId'] == bt][0], {'UnitId': b, 'TurretId': st})
    g.add('OptionsJson', w0, {'ModificationId': wm['Id'], 'Name': f'MainTurret {BULL2} station', 'UIName': 'L111A1 HMG, remote station', 'Cost': on_carrier['Cost'], 'Order': len(opts(wm)), 'IsDefault': False, 'Turret0Id': st}); out[BULL2]['station'] = on_carrier['Cost']

    # --- Warrior, Scimitar
    wa, wb = armour_of(WARRIOR, 'Custom_Option_Default'), armour_of(WARRIOR, 'Custom_Option_BUSK'); wc = armour_of('TEST UK Ajax', 'Custom_Option_BUSK3'); cost3 = next(o['Cost'] for o in opts(slot(one('Units', 'TEST UK Ajax'), 'Custom_Slot_Armor')) if o['UIName'] == 'Custom_Option_BUSK3'); ok(cost3 == 25, ('BUSK III of the Bradley', cost3))
    armour(WARRIOR, [('Custom_Option_Default', 'ARMOR1', 0, wa, None, {}, 'Custom_Option_Default'), ('Applique armour', 'ARMOR2', 10, wb, 'Brat', {}, 'Custom_Option_BUSK'), ('TES(H)', 'ARMOR3', cost3, wc, 'Brat', {}, None)])   # 1.0.1b: the public model has one armour kit, TES(H) shows it too (Osama 2 Jan 2027: "warrior doesn't need to be updated")
    # the Warrior TOW stands on the pack's Warrior since 30 Dec 2026 (Osama, V445): the same three choices, from armour rows of its own card
    wt = 'UK Warrior TOW'; ta, tb = armour_of(wt, 'Custom_Option_Default'), armour_of(wt, 'Custom_Option_BUSK')
    armour(wt, [('Custom_Option_Default', 'ARMOR1', 0, ta, None, {}, 'Custom_Option_Default'), ('Applique armour', 'ARMOR2', 10, tb, 'Brat', {}, 'Custom_Option_BUSK'), ('TES(H)', 'ARMOR3', cost3, wc, 'Brat2', {}, None)])
    sa, sb = armour_of(SCIM, 'Custom_Option_Default'), armour_of(SCIM, 'Custom_Option_Uparmored')
    armour(SCIM, [('Custom_Option_Default', 'ARMOR1', 0, sa, None, {}, 'Custom_Option_Default'), ('Custom_Option_Uparmored', 'ARMOR2', 10, sb, 'Armored', {}, 'Custom_Option_Uparmored'), (CAGE_UI, 'ARMOR3', 10, sa, 'Bars', CAGE, None)])

    # --- Ares and Ares Recce
    c = osama_mars_1228.clone(t, g, ok, 'TEST UK Ajax', ARES, 'Ares', MECH); r = c['unit']; base_game = U[ampv]
    ok([AR[armour_of('TEST UK Ajax', 'Custom_Option_Default')][k] for k in CAGE] == [AR[x['ArmorId']][k] for x in rows('UnitArmorsJson', UnitId=ampv)[:1] for k in CAGE], 'the Ajax\'s armour is the AMPV\'s')
    ps = slot(r, 'Custom_Slot_Protection_system'); keep_abil = [o for o in opts(ps) if o['UIName'] == 'Custom_Option_None'][0]
    for x in ('TurretUnitsJson', 'WeaponAmmunitionsJson'):
        for y in rows(x, UnitId=r): g.remove(x, y['Id'])
    g.add('TurretUnitsJson', m2t, {'UnitId': r}); g.add('WeaponAmmunitionsJson', m2r, {'UnitId': r})
    for o in opts(ps): g.put('OptionsJson', o['Id'], {'Turret0Id': 0})
    g.put('Units', r, {'Cost': base_game['Cost'], 'Role': base_game['Role'], 'CategoryType': base_game['CategoryType'], 'InfantrySlots': 4, 'ModelFileName': base_game['ModelFileName']})
    plain = armour_of(ARES, 'Custom_Option_Default'); armour(ARES, [('Custom_Option_Default', 'ARMOR1', 0, plain, None, {}, 'Custom_Option_Default'), (CAGE_UI, 'ARMOR2', 10, plain, 'Armored', CAGE, None)])
    ride = rows('TransportAvailabilitiesJson')[0]; squads = []
    for x in rows('SpecializationAvailabilitiesJson', SpecializationId=MECH):
        u = U.get(x['UnitId'])
        if u and u['Type'] == 2 and 0 < len(rows('SquadMembersJson', UnitId=u['Id'])) <= 4: g.add('TransportAvailabilitiesJson', ride, {'SpecializationAvailabilityId': x['Id'], 'UnitId': r}); squads.append(u['HUDName'])
    ok(squads, (ARES, 'squads of four men or fewer in the Iron Division')); out[ARES].update(cards=c['cards'], seats=4, riders=squads)
    c = osama_mars_1228.clone(t, g, ok, ARES, ARES_R, 'Ares Recce', MECH); q = c['unit']; bf, br = one('Units', 'M7 BFIST'), one('Units', 'M2A3 Bradley')
    eye, = [x['SensorId'] for x in rows('SensorUnitsJson', UnitId=bf) if S[x['SensorId']].get('IsDefault')]; laser, = [x['AbilityId'] for x in rows('UnitAbilitiesJson', UnitId=bf) if AB[x['AbilityId']]['Name'].strip() == 'Laser Veh']; supply, = [x['AbilityId'] for x in rows('UnitAbilitiesJson', UnitId=q) if AB[x['AbilityId']]['Name'].strip() == 'Supply Light']
    g.put('Units', q, {'CategoryType': 0, 'Role': U[bf]['Role'], 'Cost': U[r]['Cost'] + U[bf]['Cost'] - U[br]['Cost']}); sen, = rows('SensorUnitsJson', UnitId=q); g.put('SensorUnitsJson', sen['Id'], {'SensorId': eye})
    for x in rows('UnitAbilitiesJson', UnitId=q, AbilityId=supply): g.put('UnitAbilitiesJson', x['Id'], {'AbilityId': laser})
    for mm in rows('ModificationsJson', UnitId=q):
        for o in opts(mm):
            new = {k: laser for k in ABIL if o.get(k) == supply}
            if new: g.put('OptionsJson', o['Id'], new)
    am = slot(q, 'Custom_Slot_Armor'); d, cage = opts(am); g.remove('OptionsJson', cage['Id'])   # the camouflage covers the hull: no cage on this one
    for x in rows('UnitArmorsJson', UnitId=q):
        if x['ArmorId'] != d['ArmorId']: g.remove('UnitArmorsJson', x['Id'])
    for x in rows('TransportAvailabilitiesJson', UnitId=r): g.add('TransportAvailabilitiesJson', x, {'UnitId': q})
    out[ARES_R] = {'unit': q, 'cost': U[q]['Cost'], 'cards': c['cards'], 'seats': U[q]['InfantrySlots'], 'tab': 'Recon', 'optics': S[eye]['Name']}

    # --- Mirage 2000D: one heavy store hangs in the middle
    mi = one('Units', MIRAGE); moved = []
    for mm in rows('ModificationsJson', UnitId=mi):
        for o in opts(mm):
            wing = [k for k in SLOTS[1:7] if o.get(k) and o[k] != EMPTY and guns(o[k])]
            if wing == ['Turret1Id'] and o['Turret9Id'] in (0, EMPTY, None): g.put('OptionsJson', o['Id'], {'Turret9Id': o['Turret1Id'], 'Turret1Id': EMPTY}); moved.append(o['UIName'])
    ok(sorted(moved) == ['Heavy strike (GBU-50)', 'Standoff strike (SCALP-EG)'], (MIRAGE, 'the two loadouts with one heavy store', moved)); out[MIRAGE] = {'to the centre station': moved}
    rec['uk_packs_1229'] = out; return out


def late(t, g, ok, rec):
    """A turret row of its own for each vehicle whose turret prefab is ours: 'UKP <prefab> <base game's prefab>'. Same guns, same numbers; the model address comes from native_hook.TURRETS."""
    T = t['TurretsJson']; rows, one = _tools(t, ok); out = {}
    for name, key in OWN_TURRETS.items():
        uid = one('Units', name); to = {}
        for r in rows('TurretUnitsJson', UnitId=uid):
            x = T[r['TurretId']]
            if not x.get('ModelFileName'): continue
            if 'UKP ' in x['Name']: tag = x['Name'][x['Name'].index('UKP ') + 4:].split(' (')[0].replace(' ', '_')
            else: tag = key + '_' + x['ModelFileName'].split('/')[-1].lower()
            new = g.add('TurretsJson', x, {'Name': f'UKP {tag}'}); to[r['TurretId']] = new; out.setdefault(name, []).append(tag)
            for w in rows('TurretWeaponsJson', TurretId=r['TurretId']): g.add('TurretWeaponsJson', w, {'TurretId': new})
            g.put('TurretUnitsJson', r['Id'], {'TurretId': new})
        ok(to, (name, 'a turret model of its own'))
        ok(not any(T[i].get('ParentTurretId') in to for i in [r['TurretId'] for r in rows('TurretUnitsJson', UnitId=uid)]), (name, 'nothing stands on a turret that got a new row'))
        for m in rows('ModificationsJson', UnitId=uid):
            for o in rows('OptionsJson', ModificationId=m['Id']):
                f = {k: to[o[k]] for k in SLOTS if o.get(k) in to}
                if f: g.put('OptionsJson', o['Id'], f)
    rec['uk_packs_1229']['turrets'] = out; return out


def verify(t, ok, rec):
    """At the end of the batch: prices and armour as ordered, every armour choice names an armour row, the station's gun is the M2 Browning in every number."""
    U, W, AR, O = (t[k] for k in ('Units', 'WeaponsJson', 'ArmorsJson', 'OptionsJson')); rows, one = _tools(t, ok); got = {}
    num = ('KinArmorFront', 'KinArmorSides', 'KinArmorRear', 'HeatArmorFront', 'HeatArmorSides', 'HeatArmorRear')
    want = {AJAX2: (70, [(0, None, [100, 80, 60, 100, 80, 60]), (10, 'Brat', [100, 80, 60, 150, 150, 150])]), ARES: (25, [(0, None, [100, 80, 60, 100, 80, 60]), (10, 'Armored', [100, 80, 60, 150, 150, 150])]), ARES_R: (30, [(0, None, [100, 80, 60, 100, 80, 60])]),
            BULL2: (25, [(0, None, [30, 20, 20, 30, 20, 20]), (10, 'Armored', [60, 40, 20, 150, 140, 120]), (25, 'Iraq', [75, 75, 75, 700, 700, 20])]), WARRIOR: (50, None), SCIM: (40, [(0, None, [80, 40, 30, 80, 40, 30]), (10, 'Armored', [80, 40, 30, 150, 140, 130]), (10, 'Bars', [80, 40, 30, 150, 150, 150])])}
    for name, (cost, plan) in want.items():
        uid = one('Units', name); m, = [m for m in rows('ModificationsJson', UnitId=uid) if m['UIName'] == 'Custom_Slot_Armor']; os_ = sorted(rows('OptionsJson', ModificationId=m['Id']), key=lambda o: o['Order'] or 0)
        have = [(o['Cost'] or 0, AR[o['ArmorId']]['ModelFileName'] or None, [AR[o['ArmorId']][k] for k in num]) for o in os_]; got[name] = [U[uid]['Cost'], *have]
        ok(U[uid]['Cost'] == cost and (plan is None or have == plan) and {o['ArmorId'] for o in os_} == {r['ArmorId'] for r in rows('UnitArmorsJson', UnitId=uid)}, (name, 'price and armour as ordered', U[uid]['Cost'], have))
    a, r = one('Units', AJAX2), one('Units', ARES); skip = {'Id', 'Name', 'HUDName', 'HUDIcon'}; m2, = [w for w in W.values() if w and w['Name'].strip() == t['WeaponsJson'][18]['Name'].strip()]
    for uid in (a, r, one('Units', BULL2)):
        l = [W[x['WeaponId']] for x in rows('WeaponAmmunitionsJson', UnitId=uid) if W[x['WeaponId']]['HUDName'] == 'L111A1 HMG']; ok(len(l) == 1 and not [k for k in m2 if m2[k] != l[0][k] and k not in skip], (U[uid]['Name'], 'the station\'s gun is the M2 Browning in every number'))
    return got
