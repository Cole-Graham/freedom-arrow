"""PzH 2000 (1425) = the Koalitsiya (232), firing faster and driving slower (Osama 1 Jan 2027 16:35 to 16:4x, Virgil V1009: "in game it should be a copy of the koalitsiya BUT it shoots really fast, 3 shells in 10 seconds", "but make it slow", "like 60 speed").
- Gun: the two rows of the 2A88 with the reload 4.0 to 5.0 -> 3.0 to 3.67 s and not autoloaded (16:42: "its a koalitsiya but not autoloaded", V1012). Name L52, picture and sound of the PzH. Row 646 stays: the base game's own PzH cards and the Primus 52 fire it.
- Shells: copies of the three of the 2A88 under 155 mm names. Two loads as the Koalitsiya: 70 HE; 50 HE-RAP and 20 guided, +70. No smoke shells any more, the Koalitsiya has none.
- Armour 40 / 30 / 30 / 30 (row 180); the armour choice leaves, it would buy nothing. Smoke launcher of the Koalitsiya (one charge), the PzH had none.
- Speed 60 road, 45 off road, 20 reverse; a row of its own, the Primus 52 had the same one. 300 points (Virgil: 260 for the copy, 40 for the rate).
- Roof gun (MG3), model, pictures, sounds and two cards a deck stay."""
PZH, KOA, PRIMUS = 'DE PzH 2000', '2S35 Koalitsiya-SV', 7522
LOOK = {'Id', 'Name', 'HUDName', 'HUDIcon', 'HUDMultiplier', 'UiOptions', 'ModelFileName', 'AudioPreset', 'FXPreset', 'VfxCountPerShot', 'VfxCountPerShotMax', 'IsDefault'}


def apply(t, g, ok, rec):
    U, O, T, W, A = (t[k] for k in ('Units', 'OptionsJson', 'TurretsJson', 'WeaponsJson', 'AmmunitionsJson')); by = {u['Name']: i for i, u in U.items() if u}; u, k = by[PZH], by[KOA]
    rows = lambda tab, **kw: sorted([r for r in t[tab].values() if r and all(r.get(a) == v for a, v in kw.items())], key=lambda r: r['Id']); options = lambda x: [o for m in rows('ModificationsJson', UnitId=x) for o in sorted(rows('OptionsJson', ModificationId=m['Id']), key=lambda o: o['Order'])]
    same = lambda a, b, but=(): all((a.get(f) or 0) == (b.get(f) or 0) for f in set(a) | set(b) if f not in LOOK and f not in but); keep = {(tab, r['Id']): dict(r) for x in (426, 540, 7019, 7083, PRIMUS, k) if x in U for tab in ('WeaponAmmunitionsJson', 'TurretUnitsJson', 'UnitArmorsJson', 'UnitPropulsionsJson') for r in rows(tab, UnitId=x)}; keep |= {('WeaponsJson', i): dict(W[i]) for i in (325, 326, 646)} | {('AmmunitionsJson', i): dict(A[i]) for i in (228, 229, 412, 607, 611, 152)}
    ok(U[u]['Cost'] == 270 and U[k]['Cost'] == 260 and [o['UIName'] for o in options(k)] == ['Custom_Option_HE_rounds', 'Custom_Option_Extended_range'], ('PzH and Koalitsiya before', U[u]['Cost'], U[k]['Cost'], [o['UIName'] for o in options(k)]))
    links = rows('TurretUnitsJson', UnitId=u); main, = [r for r in links if not T[r['TurretId']]['ParentTurretId']]; roof, = [r for r in links if T[r['TurretId']]['ParentTurretId'] == main['TurretId']]; old = rows('WeaponAmmunitionsJson', UnitId=u); gun0, = {r['WeaponId'] for r in old if W[r['WeaponId']]['Type'] == 111}; ok(gun0 == 646, 'the PzH row of the base game'); look = {f: W[gun0].get(f) for f in ('HUDName', 'HUDIcon', 'AudioPreset')}
    plate, speed, smoke = (rows(tab, UnitId=k)[0][f] for tab, f in (('UnitArmorsJson', 'ArmorId'), ('UnitPropulsionsJson', 'MobilityId'), ('UnitAbilitiesJson', 'AbilityId')))

    # armour, speed, smoke launcher
    armor = g.add('ArmorsJson', t['ArmorsJson'][plate], {'Name': 'Armor PzH 2000', 'IsDefault': True}); first, *more = rows('UnitArmorsJson', UnitId=u); g.put('UnitArmorsJson', first['Id'], {'ArmorId': armor}); [g.remove('UnitArmorsJson', r['Id']) for r in more]
    move = g.add('MobilityJson', t['MobilityJson'][speed], {'Name': 'Tracks PzH 2000', 'MaxSpeedRoad': 60.0, 'MaxCrossCountrySpeed': 45.0, 'MaxSpeedReverse': 20.0}); r, = rows('UnitPropulsionsJson', UnitId=u); g.put('UnitPropulsionsJson', r['Id'], {'MobilityId': move})
    ok(not rows('UnitAbilitiesJson', UnitId=u), 'no ability before'); g.add('UnitAbilitiesJson', rows('UnitAbilitiesJson', UnitId=k)[0], {'UnitId': u})

    # gun, shells, two loads
    slot, = rows('ModificationsJson', UnitId=u, UIName='Custom_Slot_Weapon_package'); one, = rows('OptionsJson', ModificationId=slot['Id'])
    for m in rows('ModificationsJson', UnitId=u):
        if m is not slot and m['Id'] != slot['Id']: [g.remove('OptionsJson', o['Id']) for o in rows('OptionsJson', ModificationId=m['Id'])]; g.remove('ModificationsJson', m['Id'])
    for r in old:
        if r['WeaponId'] == gun0: g.remove('WeaponAmmunitionsJson', r['Id'])
    for r in links: g.remove('TurretUnitsJson', r['Id'])
    name = {'152mm HE': ('155mm HE', 'AMMO_US_ARTILLERY_155'), '152mm HE-RAP': ('155mm HE-RAP', 'AMMO_US_ARTILLERY_155'), '152mm Krasnopol-D': ('155mm Vulcano', 'AMMO_US_ARTILLERY_155_LASER_EXCALIBUR')}; out = {'guns': [], 'shells': {}}
    for n, like in enumerate(options(k)):
        src, = [r['WeaponId'] for r in rows('TurretWeaponsJson', TurretId=like['Turret0Id'])]; gun = g.add('WeaponsJson', W[src], {**look, 'Name': f'Howitzer 155 L52 PzH 2000 {("HE", "long range")[n]}', 'MagazineReloadTimeMin': 3.0, 'MagazineReloadTimeMax': 3.67, 'AutoLoaded': False}); out['guns'].append(gun); ok(same(W[gun], W[src], ('MagazineReloadTimeMin', 'MagazineReloadTimeMax', 'AutoLoaded')) and not W[gun]['AutoLoaded'], 'the 2A88 but for the reload and the autoloader')
        a = g.add('TurretsJson', T[main['TurretId']], {'Name': f'MainTurret PzH 2000 {n}', 'IsDefault': n == 0}); b = g.add('TurretsJson', T[roof['TurretId']], {'Name': f'CupolaTurret PzH 2000 {n}', 'ParentTurretId': a}); tw, = rows('TurretWeaponsJson', TurretId=main['TurretId']); g.add('TurretWeaponsJson', tw, {'TurretId': a, 'WeaponId': gun}); [g.add('TurretWeaponsJson', w, {'TurretId': b}) for w in rows('TurretWeaponsJson', TurretId=roof['TurretId'])]
        for l, x in ((main, a), (roof, b)): g.add('TurretUnitsJson', l, {'TurretId': x})
        for r in rows('WeaponAmmunitionsJson', UnitId=k, WeaponId=src):
            hud, icon = name[A[r['AmmunitionId']]['HUDName']]; s = g.add('AmmunitionsJson', A[r['AmmunitionId']], {'Name': f'Shell 155 L52 PzH 2000 {hud[6:]}', 'HUDName': hud, 'HUDIcon': icon}); ok(same(A[s], A[r['AmmunitionId']]), 'the shell of the 2A88'); g.add('WeaponAmmunitionsJson', r, {'UnitId': u, 'WeaponId': gun, 'AmmunitionId': s}); out['shells'][hud] = [s, r['Quantity'], A[s]['GroundRange'] * 2]
        f = {'UIName': like['UIName'], 'Cost': like['Cost'], 'OptionPicture': like['OptionPicture'], 'Turret0Id': a, 'ArmorId': 0, 'Order': n}
        g.put('OptionsJson', one['Id'], f) if n == 0 else g.add('OptionsJson', O[one['Id']], {**f, 'Name': 'Option PzH 2000 long range'})
    g.put('Units', u, {'Cost': 300})

    o = options(u); ok([(x['UIName'], x['Cost']) for x in o] == [(x['UIName'], x['Cost']) for x in options(k)] == [('Custom_Option_HE_rounds', 0), ('Custom_Option_Extended_range', 70)] and len({x['Turret0Id'] for x in o}) == 2, 'two loads as the Koalitsiya')
    ok(sorted((A[r['AmmunitionId']]['GroundRange'], r['Quantity']) for r in rows('WeaponAmmunitionsJson', UnitId=u) if r['WeaponId'] in out['guns']) == [(2225.0, 70), (2375.0, 20), (2375.0, 50)] and same(t['ArmorsJson'][armor], t['ArmorsJson'][plate]) and [r['SensorId'] for r in rows('SensorUnitsJson', UnitId=u)] == [r['SensorId'] for r in rows('SensorUnitsJson', UnitId=k)], 'shells, armour, sight')
    ok(all(t[tab][i] == r for (tab, i), r in keep.items()), 'the base game PzH, CAESAR, RCH 155, Primus 52 and the Koalitsiya as before'); out |= {'unit': u, 'cost': U[u]['Cost'], 'speed': [60, 45, 20], 'armor': [t['ArmorsJson'][armor][f] for f in ('MaxHealthPoints', 'KinArmorFront', 'KinArmorSides', 'KinArmorRear', 'KinArmorTop')], 'reload': [3.0, 3.67], 'autoloaded': [W[i]['AutoLoaded'] for i in out['guns']]}; rec['osama_pzh_0101'] = out
    return out
