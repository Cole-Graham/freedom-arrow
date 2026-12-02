"""F-15SE Silent Eagle (card first made by thread 1572407822849810463 at 16:0x as an F-15EX copy, 1b703b3f; model work/f15se-1201. Osama 1 Dec 2026 16:1x PST: "add the F-15SE Silent Eagle to Airborne, it has the same stats as the EX but 900 speed and
850 turn (armory stats, F-15E and F-15EX also get these). It gets 1.5 stealth. Loadouts: Heavy CAP +160: 8x AMRAAMS, 2x AIM-9; Mixed SEAD +150:
4x AMRAAMS, 4xHARM, 2x AIM-9; SEAD +130: 2x AMRAAMS, 4xHARM").
- New card 'F-15SE Silent Eagle' = copy of the F-15EX Eagle II (289): price 150, armour, sensor, abilities, gun, turret and ammo rows. Its
  model is the blue dragons thread's F-15SE (FAModels key = this Name). 2 cards in spec 5 Airborne, as the F-15EX.
- Stealth 1.25 (raw 1/1.25 = 0.8, Stealth and CurrentStealth); 16:2x Osama: 'Silent eagle should be 1.25 stealth' (was 1.5).
- Loadouts: the EX's outer / inner / fuselage pylon slots are replaced by one 'Weapons' slot with Osama's three packages; each fills the EX's
  19 hardpoints (1-8 outer, 9-10 inner, 11-19 fuselage) with the EX's own pylon turrets, unused points empty (160). Heavy CAP is the default.
  The designation pod slot stays as on the EX.
- Speed 900: the Arsenal speed is the mobility row's MaxSpeedRoad; rows 197 / 198 (F-15E and F-15EX only, also linked by the SE) 810 -> 900.
  'Turn 850' is not applied: no turn field holds a value in that range (TurnRate is 100 on the fast jets); asked in the thread.
Runs inside the plb block (new rows)."""
EX, F15E, AIRBORNE = 289, 287, 5
NAME = 'F-15SE Silent Eagle'
STEALTH = round(1 / 1.25, 4)   # Osama 1 Dec 16:2x: 'Silent eagle should be 1.25 stealth' (was 1.5)
MOBILITY = (197, 198)
AIM9, AMRAAM1, AMRAAM_OUT, HARM_OUT, HARM_IN, EMPTY = 300, 173, 548, 997, 554, 160
WEAPON_MODS = (313, 315, 316)   # EX outer, inner, fuselage pylon slots
LOADOUTS = (   # (Name, UIName, cost, picture, {hardpoint: turret})
    ('Weapons F15SE HeavyCAP', 'Heavy CAP (8x AIM-120, 2x AIM-9)', 160, 'AMRAAM_MISSILE',
     {1: AIM9, 2: AIM9, **{i: AMRAAM_OUT for i in range(3, 9)}, 11: AMRAAM1, 12: AMRAAM1}),
    ('Weapons F15SE MixedSEAD', 'Mixed SEAD (4x AIM-120, 4x HARM, 2x AIM-9)', 150, 'AGM88_HARM',
     {1: AIM9, 2: AIM9, 3: AMRAAM_OUT, 4: AMRAAM_OUT, 5: HARM_OUT, 8: HARM_OUT, 9: HARM_IN, 10: HARM_IN, 11: AMRAAM1, 12: AMRAAM1}),
    ('Weapons F15SE SEAD', 'SEAD (2x AIM-120, 4x HARM)', 130, 'AGM88_HARM',
     {5: HARM_OUT, 8: HARM_OUT, 9: HARM_IN, 10: HARM_IN, 11: AMRAAM1, 12: AMRAAM1}),
)


def apply(t, g, ok, rec):
    U, SA, M, O, TU = t['Units'], t['SpecializationAvailabilitiesJson'], t['ModificationsJson'], t['OptionsJson'], t['TurretUnitsJson']
    TW, Mb = t['TurretWeaponsJson'], t['MobilityJson']
    rows = lambda tab, **kw: [r for r in sorted(t[tab].values(), key=lambda r: r['Id']) if r and all(r.get(k) == v for k, v in kw.items())]
    ok(U[EX]['HUDName'].strip() == 'F-15EX Eagle II' and U[F15E]['HUDName'].strip() == 'F-15E Strike Eagle', 'F-15EX 289, F-15E 287')
    ok(not any(u and NAME in (u.get('Name'), u.get('HUDName')) for u in U.values()), NAME + ' name free')
    ok({(m['Id'], m['UIName']) for m in rows('ModificationsJson', UnitId=EX) if m['Id'] in WEAPON_MODS} ==
       {(313, 'Custom_Slot_Outer_pylons'), (315, 'Custom_Slot_Inner_pylons'), (316, 'Custom_Slot_Fuselage')}, 'EX pylon slots')
    weap = {tid: {r['WeaponId'] for r in TW.values() if r and r['TurretId'] == tid} for tid in (AIM9, AMRAAM1, AMRAAM_OUT, HARM_OUT, HARM_IN, EMPTY)}
    ok(weap == {AIM9: {113}, AMRAAM1: {118}, AMRAAM_OUT: {118}, HARM_OUT: {395}, HARM_IN: {395}, EMPTY: set()}, ('pylon weapons', weap))
    ex_turrets = {r['TurretId'] for r in rows('TurretUnitsJson', UnitId=EX)}
    ok({AIM9, AMRAAM1, AMRAAM_OUT, HARM_OUT, HARM_IN, EMPTY} <= ex_turrets, 'all pylons are EX turrets')
    wa = {r['WeaponId']: r['Quantity'] for r in rows('WeaponAmmunitionsJson', UnitId=EX)}
    ok(wa.get(113) == 1 and wa.get(118) == 1 and wa.get(395) == 1, ('EX ammo rows: 1 missile per pylon', wa))

    # Arsenal speed 900 on the F-15E / EX mobility rows (the SE links the same rows)
    users = {r['UnitId'] for r in t['UnitPropulsionsJson'].values() if r and r['MobilityId'] in MOBILITY}
    ok(users == {EX, F15E} and all(Mb[m]['MaxSpeedRoad'] == 810.0 for m in MOBILITY), ('F-15E/EX mobility rows', users))
    for m in MOBILITY: g.put('MobilityJson', m, {'MaxSpeedRoad': 900.0})

    tpl = rows('SpecializationAvailabilitiesJson', UnitId=EX)
    ok([(r['SpecializationId'], r['MaxAvailabilityXp0']) for r in tpl] == [(AIRBORNE, 2)], ('EX card row', tpl))
    d = dict(U[EX]); d.pop('Id'); d.update({'Name': NAME, 'HUDName': NAME, 'OriginalName': None, 'Description': None, 'DisplayInArmory': True,
                                           'Stealth': STEALTH, 'CurrentStealth': STEALTH})
    uid = g.add('Units', d)
    for tab in ('UnitArmorsJson', 'UnitPropulsionsJson', 'UnitAbilitiesJson', 'SensorUnitsJson', 'TurretUnitsJson', 'WeaponAmmunitionsJson'):
        for r in rows(tab, UnitId=EX): g.add(tab, r, {'UnitId': uid})
    for m in rows('ModificationsJson', UnitId=EX):
        if m['Id'] in WEAPON_MODS: continue
        nm = g.add('ModificationsJson', m, {'UnitId': uid})
        for o in rows('OptionsJson', ModificationId=m['Id']): g.add('OptionsJson', o, {'ModificationId': nm})
    wm = g.add('ModificationsJson', M[313], {'UnitId': uid, 'Name': 'Weapons F15SE', 'UIName': 'Custom_Slot_Weapon_package', 'Order': 1})
    tmpl = O[1903]
    blank = {f'Turret{i}Id': 0 for i in range(21)}
    for n, (name, ui, cost, pic, pts) in enumerate(LOADOUTS):
        tur = {f'Turret{i}Id': pts.get(i, EMPTY) for i in range(1, 20)}
        g.add('OptionsJson', tmpl, {**blank, **tur, 'ModificationId': wm, 'Name': name, 'UIName': ui, 'Cost': cost, 'OptionPicture': pic,
                                    'IsDefault': n == 0, 'Order': n})
    opts = rows('OptionsJson', ModificationId=wm)
    count = lambda o, tids: sum(1 for i in range(21) if o[f'Turret{i}Id'] in tids)
    ok([(o['Cost'], count(o, {AMRAAM1, AMRAAM_OUT}), count(o, {AIM9}), count(o, {HARM_OUT, HARM_IN}), o['IsDefault']) for o in opts] ==
       [(160, 8, 2, 0, True), (150, 4, 2, 4, False), (130, 2, 0, 4, False)], ('F-15SE loadouts', [o['UIName'] for o in opts]))
    g.add('SpecializationAvailabilitiesJson', tpl[0], {'UnitId': uid})
    ok([r['SpecializationId'] for r in rows('SpecializationAvailabilitiesJson', UnitId=uid)] == [AIRBORNE], NAME + ' in Airborne')
    ok(U[uid]['Stealth'] == U[uid]['CurrentStealth'] == STEALTH and U[uid]['Cost'] == 150, (NAME, 'stealth / price'))
    rec['osama_f15se_1201'] = {'unit': uid, 'stealth': STEALTH, 'cost': 150, 'cards': 2, 'weapons_slot': wm,
                               'loadouts': [(o['Id'], o['UIName'], o['Cost']) for o in opts], 'speed': {m: 900.0 for m in MOBILITY}}
    print('F-15SE 1201', rec['osama_f15se_1201'])
