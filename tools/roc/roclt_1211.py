"""ROCLT: M41D upgrade with an M1 turret (Shawn1989 11 Dec 2026 01:5x #roc: "Add a new upgrade to current ROC M41D called ROCLT ... replace the
turret + main gun by a US M1A1 turret including its main gun and machine guns. Then add some ERAs on the front top hull"; Tim Gery 11 Dec 02:4x
#roc: "105mm Main Gun / Price: 40 / Very good optics / Ammo: Load 16 rounds of M900A1 and 20 rounds of M393A1 / After selection, adjust the speed
to 80 km/h forward and 40 km/h in reverse"). Draft: work/roclt-1211/ROCLT-DRAFT.md.
A third option in the M41D weapon-package slot (beside the default and the +10 Fire Control and Optics Upgrade) swaps the card to its own unit
row (ReplaceUnitId), like the vanilla Buk-M2 -> Buk-M3 option: the row is IsUnitModification, has no slots or card of its own, and costs
M41D + option (swap-row rule, audit_swap_prices.py). Its stand-in is the vanilla M1A1 HC (US_M1A1HC), whose prefab has the main gun + coax
(turret 111), the commander's M2 (112) and the loader's M240 (113); the M41D's M551 stand-in has no loader's mount. Own copies of 111/112/113
carry the CM-11's M68E1 105 mm (2900040, reload 3.5-5 s) in place of the M256. Armour = M41D + the CM-11 ERA front step (KE +100, HEAT +400,
draft; Tim did not change it). Optics Good (1, the M41D's own row; Tim Gery 21 Dec 18:2x #roc: "its ROCLT is 'Good'", was Very Good 26). Own mobility copy of the M41D's: road 80, reverse 40, cross-country 55 kept.
Abilities are the M41D's. Until a ROCLT model exists, the game shows the stand-in (an M1A1 HC). Runs last inside g.scope('roc')."""
NAME, HUD, CARD, OPT = 'ROC ROCLT', 'ROCLT', 'ROC M41D', 40
TURRETS = (111, 112, 113)   # M1A1 HC main (M256 + coax M240), commander M2 (parent 111), loader M240 (parent 111)
M256, M68E1 = 42, 2900040
ROUNDS = {'M900A1 APFSDS': 16, 'M393A1 HESH': 20}
ARMOR = {'KinArmorFront': 180, 'HeatArmorFront': 480}
MOBILITY = {'MaxSpeedRoad': 80.0, 'MaxSpeedReverse': 40.0}
SENSOR = 1    # Good Optics, as the M41D default (Tim Gery 21 Dec 18:2x; was 26 Very Good, his 11 Dec value)


def apply(t, g, ok, rec):
    U, W, T, A = t['Units'], t['WeaponsJson'], t['TurretsJson'], t['AmmunitionsJson']

    def rows(tab, **kw):
        return sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])

    (card,) = [i for i, u in U.items() if u and u.get('Name') == CARD]
    ok(not any(u and u.get('Name') == NAME for u in U.values()) and U[card]['ModelFileName'] == 'US_M551A1', (NAME, 'name free, M41D on M551 stand-in'))
    ok(W[M68E1]['HUDName'].strip() == 'M68E1 105mm' and W[M256]['HUDName'].strip() == 'M256 120mm'
       and [T[i].get('ParentTurretId') for i in TURRETS] == [None, 111, 111], (NAME, 'M68E1, M256, M1A1 HC turret tree'))
    d = dict(U[card])
    d.update({'Name': NAME, 'HUDName': HUD, 'ModelFileName': 'US_M1A1HC', 'IsUnitModification': True, 'Cost': U[card]['Cost'] + OPT, 'OriginalCost': 0})
    uid = g.add('Units', d)
    # armour and mobility: own copies of the M41D's
    for tab, field, target, vals in (('UnitArmorsJson', 'ArmorId', 'ArmorsJson', ARMOR), ('UnitPropulsionsJson', 'MobilityId', 'MobilityJson', MOBILITY)):
        (r,) = rows(tab, UnitId=card)
        new = g.add(target, t[target][r[field]], {'Name': f'{t[target][r[field]]["Name"]} ROCLT', **vals})
        g.add(tab, r, {'UnitId': uid, field: new})
    for r in rows('UnitAbilitiesJson', UnitId=card): g.add('UnitAbilitiesJson', r, {'UnitId': uid})
    (s,) = rows('SensorUnitsJson', UnitId=card); g.add('SensorUnitsJson', s, {'UnitId': uid, 'SensorId': SENSOR})
    # turrets: own copies of the M1A1 HC tree, M68E1 in place of the M256
    new = {}
    for i in TURRETS:
        new[i] = g.add('TurretsJson', T[i], {'Name': T[i]['Name'] + ' ROCLT', **({'ParentTurretId': new[T[i]['ParentTurretId']]} if T[i].get('ParentTurretId') else {})})
        for x in rows('TurretWeaponsJson', TurretId=i): g.add('TurretWeaponsJson', x, {'TurretId': new[i], 'WeaponId': M68E1 if x['WeaponId'] == M256 else x['WeaponId']})
    for r in rows('TurretUnitsJson', UnitId=53):
        if r['TurretId'] in TURRETS: g.add('TurretUnitsJson', r, {'UnitId': uid, 'TurretId': new[r['TurretId']]})
    # rounds: M1A1 HC MG belts; main gun 16 M900A1 + 20 M393A1 (card rounds = Quantity x HUDMultiplier)
    for r in rows('WeaponAmmunitionsJson', UnitId=53):
        if r['WeaponId'] != M256: g.add('WeaponAmmunitionsJson', r, {'UnitId': uid})
    (cm11,) = [i for i, u in U.items() if u and u.get('Name') == 'ROC CM-11']
    byname = {A[r['AmmunitionId']]['HUDName'].strip(): r['AmmunitionId'] for r in rows('WeaponAmmunitionsJson', UnitId=cm11, WeaponId=M68E1)}
    for order, (hud, n) in enumerate(ROUNDS.items()):
        a = byname[hud]; m = A[a].get('HUDMultiplier') or 1
        ok(n % m == 0, (NAME, hud, 'HUDMultiplier', m))
        g.add('WeaponAmmunitionsJson', {'UnitId': uid, 'WeaponId': M68E1, 'AmmunitionId': a, 'Quantity': n // m, 'Order': order})
    # the option: third choice in the M41D weapon-package slot
    (slot,) = [m for m in rows('ModificationsJson', UnitId=card) if m['UIName'] == 'Custom_Slot_Weapon_package']
    opts = rows('OptionsJson', ModificationId=slot['Id'])
    ok([o['UIName'] for o in sorted(opts, key=lambda o: o['Order'])][1:] == ['Fire Control and Optics Upgrade'], (NAME, 'M41D weapon options', [o['UIName'] for o in opts]))
    # 11 Dec 21:0x (0.9.13-dev.7 build, audit_mp_equipment KeyError 'Ability1Id'): a new options row needs every vanilla field, so it is a copy
    # of the slot's default option (no turret, ability, armour or mobility change) with the ROCLT values on top.
    (dflt,) = [o for o in opts if o.get('IsDefault')]
    ok(not any(dflt.get(f) for f in ('ReplaceUnitId', 'ArmorId', 'MobilityId', 'Ability1Id', 'Ability2Id', 'Ability3Id')), (NAME, 'default option template has no swap', dflt['Id']))
    oid = g.add('OptionsJson', dflt, {'ModificationId': slot['Id'], 'Name': 'ROC M41D ROCLT', 'UIName': HUD, 'Order': max(o['Order'] for o in opts) + 1,
                                'Cost': OPT, 'IsDefault': False, 'OptionPicture': 'EMPTY', 'ReplaceUnitId': uid, 'ReplaceUnitName': HUD,
                                **{f'Turret{i}Id': 0 for i in range(21)}})   # turrets come with the swapped unit, as in vanilla swap options
    # readback
    guns = sorted(W[x['WeaponId']]['HUDName'].strip() for x in rows('TurretWeaponsJson') if x['TurretId'] in new.values())
    main = {A[r['AmmunitionId']]['HUDName'].strip(): r['Quantity'] * (A[r['AmmunitionId']].get('HUDMultiplier') or 1) for r in rows('WeaponAmmunitionsJson', UnitId=uid, WeaponId=M68E1)}
    arm = t['ArmorsJson'][rows('UnitArmorsJson', UnitId=uid)[0]['ArmorId']]; mob = t['MobilityJson'][rows('UnitPropulsionsJson', UnitId=uid)[0]['MobilityId']]
    ok(guns == ['M2 Browning', 'M240', 'M240', 'M68E1 105mm'] and main == ROUNDS and all(arm[k] == v for k, v in ARMOR.items())
       and all(mob[k] == v for k, v in MOBILITY.items()) and mob['MaxCrossCountrySpeed'] == 55.0 and not mob['IsAirDroppable']
       and [r['SensorId'] for r in rows('SensorUnitsJson', UnitId=uid)] == [SENSOR] and U[uid]['Cost'] == U[card]['Cost'] + t['OptionsJson'][oid]['Cost']
       and not rows('ModificationsJson', UnitId=uid) and not rows('SpecializationAvailabilitiesJson', UnitId=uid)
       and [T[new[i]].get('ParentTurretId') for i in TURRETS] == [None, new[111], new[111]]
       and all(T[new[i]]['ModelFileName'] == T[i]['ModelFileName'] for i in TURRETS)
       and W[M256]['HUDName'].strip() == 'M256 120mm' and rows('TurretWeaponsJson', TurretId=111)[0]['WeaponId'] == M256,
       (NAME, 'readback', guns, main, {k: arm[k] for k in ARMOR}, {k: mob[k] for k in MOBILITY}))
    out = {'unit': uid, 'option': oid, 'cost': U[uid]['Cost'], 'turrets': new, 'guns': guns, 'rounds': main, 'armor': {k: arm[k] for k in ARMOR},
           'mobility': {k: mob[k] for k in MOBILITY}, 'sensor': SENSOR}
    rec['roc']['roclt_1211'] = out
    return out
