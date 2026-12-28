"""M1E3 Abrams as a tank choice on the Abrams X card, and the M1147 AMP round (Osama 28 Dec 2026 00:10-00:12 PST, Virgil's channel):
"for the M1E3, the top RWS is a HMG and Javelin (4x) ... this is a tank option for the Abrams X, so you either get the Abrams X or M1E3, Also the Abrams X and M1E3 replace their HEAT and HE
with the M1147 Advanced Multi-Purpose (AMP) programmable round , it's 400mm HEAT round with 12 damage"; "M1E3 should be 5-6 second reload but get 850 front armor, it should have good optics,
mobility is 65 forward and 35 reverse"; "so it has the same armor profile as the M1A2 SEPV3".
1. M1147 AMP: a new round, copy of the SEP v3's M1147 HE (proximity fuse, 12 m blast) with 12 damage, 400 mm and the HEAT icon. 24 of it take the place of 16 HEAT and 8 HE. The SEP v3 and the
   European tanks keep their own rounds.
2. The Abrams X card gets a Unit variant slot (vanilla: 2S43 Malva / 2S44 Giatsint-K): Abrams X or M1E3, same price (400). The M1E3's own card goes.
3. The M1E3 (a copy of the Abrams X since 21 Dec) becomes a swap unit as vanilla builds them: no slot of its own, one default row of each kind. Armour = the SEP v3's row (850 / 1,075 front), optics
   Good, 65 / 35 km/h, the Abrams X's gun with autoloader (5-6 s), its APS and smoke. Weapon station: M2 and 4 Javelin (the Stryker's launcher and round) in place of the 30 mm; no loader's M240, the
   model has none.
The M1E3 is on dev-only-units.json: until its line leaves that list (and its model is in the release native set) release_content_1128 takes the M1E3 choice out of a release; the Abrams X
keeps the AMP round there.
4. Its model: "can you please use the vanilla Abrams textures? the current textures kinda suck", "there are these streaks on the textures": new texture layout painted from the SEP v3's own sheet,
native set 0.2.189 (README there). Card icon, photo and the two loadout buttons are made from the new model."""
X, E3 = 'Abrams X', 'M1E3 Abrams'
SLOT = {'Name': 'UnitVariant Abrams X', 'Type': 7, 'UIName': 'Custom_Slot_Unit_variant', 'ThumbnailFileName': None, 'Order': 1}
ICON, PHOTO = 'FA_PLA_VEH_M1E3', 'FA_FOC_7051-Portrait'   # from its own model: side view (icons), tools/cards (photo)
BUTTON = {X: 'FA_PLA_LOADOUT_ABRAMSX', E3: 'FA_PLA_LOADOUT_M1E3'}   # tools/icons-src/make_abrams_variants.py


def apply(t, g, ok, rec):
    U, W, T, O, M, A, MB = (t[k] for k in ('Units', 'WeaponsJson', 'TurretsJson', 'OptionsJson', 'ModificationsJson', 'AmmunitionsJson', 'MobilityJson'))
    rows = lambda tab, **kw: sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])
    hud = lambda w: W[w]['HUDName'].strip()
    (x,), (e,) = ([i for i, u in U.items() if u and u.get('Name') == n] for n in (X, E3))
    ammo = lambda u: [(hud(r['WeaponId']), A[r['AmmunitionId']]['HUDName'].strip(), r['Quantity']) for r in rows('WeaponAmmunitionsJson', UnitId=u)]

    # 1. the round
    he = A[540]; ok((he['HUDName'], he['Damage'], he['PenetrationAtGroundRange'], he['HealthAOERadius'], he['GroundRange'], he['RadioFuseDistance']) == ('M1147 HE', 9.5, 120.0, 12.0, 700.0, 9.5), ('M1147 HE before', he['HUDName'], he['Damage']))
    amp = g.add('AmmunitionsJson', he, {'Name': 'Round 120 M256 M1147 AMP', 'HUDName': 'M1147 AMP', 'HUDIcon': A[2]['HUDIcon'], 'Damage': 12.0, 'PenetrationAtMinRange': 400.0, 'PenetrationAtGroundRange': 400.0})
    for u in (x, e):
        heat, frag = [r for r in rows('WeaponAmmunitionsJson', UnitId=u) if r['AmmunitionId'] == 2], [r for r in rows('WeaponAmmunitionsJson', UnitId=u) if r['AmmunitionId'] == 540]
        ok(len(heat) == len(frag) == 1 and heat[0]['WeaponId'] == frag[0]['WeaponId'] and (heat[0]['Quantity'], frag[0]['Quantity']) == (16, 8), (U[u]['Name'], '16 HEAT and 8 HE before', ammo(u)))
        g.put('WeaponAmmunitionsJson', heat[0]['Id'], {'AmmunitionId': amp, 'Quantity': 24}); g.remove('WeaponAmmunitionsJson', frag[0]['Id'])
        ok([r for r in ammo(u) if r[0] == 'M256 120mm'] == [('M256 120mm', 'M829A4 APFSDS', 16), ('M256 120mm', 'M1147 AMP', 24)], (U[u]['Name'], 'main gun rounds', ammo(u)))
    out = {'round': {'id': amp, 'damage': 12.0, 'penetration': 400.0, 'blast_m': he['HealthAOERadius']}}

    # 3. the M1E3 as a swap unit
    for m in rows('ModificationsJson', UnitId=e):
        for o in rows('OptionsJson', ModificationId=m['Id']): g.remove('OptionsJson', o['Id'])
        g.remove('ModificationsJson', m['Id'])
    for r in rows('SpecializationAvailabilitiesJson', UnitId=e): g.remove('SpecializationAvailabilitiesJson', r['Id'])
    keep = lambda tab, key, want: [g.remove(tab, r['Id']) for r in rows(tab, UnitId=e) if r[key] != want]
    keep('UnitArmorsJson', 'ArmorId', 2000402); keep('UnitAbilitiesJson', 'AbilityId', 2000202)
    speed = g.add('MobilityJson', MB[13], {'Name': 'Tracks M1E3 65kph', 'IsDefault': True})
    first, *rest = rows('UnitPropulsionsJson', UnitId=e); g.put('UnitPropulsionsJson', first['Id'], {'MobilityId': speed})
    for r in rest: g.remove('UnitPropulsionsJson', r['Id'])
    (s,) = rows('SensorUnitsJson', UnitId=e); g.put('SensorUnitsJson', s['Id'], {'SensorId': 1})
    main, cupola, loader = rows('TurretUnitsJson', UnitId=e)
    ok(T[main['TurretId']]['IsDefault'] and T[cupola['TurretId']]['ParentTurretId'] == T[loader['TurretId']]['ParentTurretId'] == main['TurretId'] and T[cupola['TurretId']]['Name'] == 'CupolaTurret M1A2C M2'
       and T[loader['TurretId']]['Name'] == 'CupolaTurret M1A2C M240', ('M1E3 turrets before', [T[r['TurretId']]['Name'] for r in (main, cupola, loader)]))
    # The Abrams body has one weapon point on the commander's station; ' [shared mount]' (SharedMount.cs) gives the Javelin the machine gun's point.
    rws = g.add('TurretsJson', T[cupola['TurretId']], {'Name': 'CupolaTurret M1E3 M2 Javelin [shared mount]'})
    (gun,) = rows('TurretWeaponsJson', TurretId=cupola['TurretId'])
    g.add('TurretWeaponsJson', gun, {'TurretId': rws, 'WeaponId': 18, 'Order': 0, 'WeaponPriority': 0}); g.add('TurretWeaponsJson', gun, {'TurretId': rws, 'WeaponId': 76, 'Order': 1, 'WeaponPriority': 1})
    g.put('TurretUnitsJson', cupola['Id'], {'TurretId': rws}); g.remove('TurretUnitsJson', loader['Id'])
    for r in rows('WeaponAmmunitionsJson', UnitId=e, WeaponId=23): g.remove('WeaponAmmunitionsJson', r['Id'])
    (jav,) = rows('WeaponAmmunitionsJson', UnitId=22, WeaponId=76); g.add('WeaponAmmunitionsJson', jav, {'UnitId': e})
    ok(e == 7051, ('the card photo is named after unit 7051', e)); g.put('Units', e, {'IsUnitModification': True, 'Cost': U[x]['Cost'], 'ThumbnailFileName': ICON, 'PortraitFileName': PHOTO})
    arm, mob, sen = t['ArmorsJson'][2000402], MB[speed], t['SensorsJson'][1]
    ok([r['ArmorId'] for r in rows('UnitArmorsJson', UnitId=e)] == [2000402] and arm['IsDefault'] and [arm[k] for k in ('KinArmorFront', 'HeatArmorFront', 'KinArmorSides', 'HeatArmorSides', 'MaxHealthPoints')] == [850, 1075, 120, 200, 14]
       and 2000402 in {r['ArmorId'] for r in rows('UnitArmorsJson', UnitId=191)}, ('M1E3 armour = SEP v3', arm))
    ok([r['MobilityId'] for r in rows('UnitPropulsionsJson', UnitId=e)] == [speed] and (mob['MaxSpeedRoad'], mob['MaxSpeedReverse'], mob['IsDefault']) == (65.0, 35.0, True) and [r['SensorId'] for r in rows('SensorUnitsJson', UnitId=e)] == [1]
       and sen['Name'] == 'Good Optics' and sen['IsDefault'] and [r['AbilityId'] for r in rows('UnitAbilitiesJson', UnitId=e)] == [2000202] and t['AbilitiesJson'][2000202]['IsDefault'], ('M1E3 speed, optics, APS', mob['Name'], sen['Name']))
    guns = [[(hud(w['WeaponId']), w['Order']) for w in rows('TurretWeaponsJson', TurretId=r['TurretId'])] for r in rows('TurretUnitsJson', UnitId=e)]
    big = W[rows('TurretWeaponsJson', TurretId=main['TurretId'])[0]['WeaponId']]
    ok(guns == [[('M256 120mm', 0), ('M240', 1)], [('M2 Browning', 0), ('Javelin', 1)]] and (big['MagazineReloadTimeMin'], big['MagazineReloadTimeMax'], big['AutoLoaded']) == (5.0, 6.0, True)
       and sorted(ammo(e)) == sorted([('M256 120mm', 'M829A4 APFSDS', 16), ('M256 120mm', 'M1147 AMP', 24), ('M240', '7.62x51mm', 1140), ('M2 Browning', '12.7x99mm', 200), ('Javelin', A[jav['AmmunitionId']]['HUDName'].strip(), 4)]), ('M1E3 guns and rounds', guns, ammo(e)))
    ok(not rows('ModificationsJson', UnitId=e) and not rows('SpecializationAvailabilitiesJson', UnitId=e), 'M1E3: no slot and no card of its own')
    out[E3] = {'unit': e, 'guns': guns, 'rounds': ammo(e), 'armour': 2000402, 'mobility': speed, 'cost': U[e]['Cost']}

    # 2. the slot on the Abrams X card
    ok(not any(o.get('ReplaceUnitId') for m in rows('ModificationsJson', UnitId=x) for o in rows('OptionsJson', ModificationId=m['Id'])), 'Abrams X has no unit swap yet')
    like = O[3113]; ok(like['ReplaceUnitId'] == 636 and M[like['ModificationId']]['UIName'] == SLOT['UIName'] and M[like['ModificationId']]['Type'] == 7, 'the 2S43 Malva unit variant slot is the pattern')
    slot = g.add('ModificationsJson', M[like['ModificationId']], {'UnitId': x, **SLOT})
    for n, (u, icon) in enumerate(((x, U[x]['ThumbnailFileName']), (e, U[e]['ThumbnailFileName']))):
        g.add('OptionsJson', like, {'ModificationId': slot, 'Name': f"UnitVariant Abrams X {U[u]['HUDName']}", 'UIName': U[u]['HUDName'], 'ReplaceUnitName': U[u]['HUDName'], 'ReplaceUnitId': u, 'Cost': 0, 'Order': n,
                                    'IsDefault': n == 0, 'OptionPicture': BUTTON[U[u]['Name']], 'ThumbnailOverride': icon})
    opts = rows('OptionsJson', ModificationId=slot)
    ok([(o['ReplaceUnitId'], o['Cost'], bool(o['IsDefault'])) for o in opts] == [(x, 0, True), (e, 0, False)] and not any(o[k] for o in opts for k in ('Turret0Id', 'ArmorId', 'MobilityId', 'MainSensorId', 'Ability1Id'))
       and len(rows('SpecializationAvailabilitiesJson', UnitId=x)) == 1, ('Abrams X or M1E3', opts))
    out['slot'] = {'id': slot, 'options': [(o['Id'], o['UIName']) for o in opts]}
    rec['osama_m1e3_1228'] = out
    return out
