"""Leopard 2A8 armour package and M1E3 reload (Osama 29 Dec 2026 02:18-02:20 PST, Virgil's channel).
1. "leopard 2A8 armor package should have IRon fist mentinoed in the loadout name and it should be +70 like the Abrams": the uparmoured option of the German Leopard 2A8 (DE Leopard 2A8) gives an active
   protection system (two charges) that its name did not say. It costs 70 instead of 5, the price of the SEP v3's Trophy option, and has the picture of the Abrams' armour-with-APS option. The name says
   Trophy: that is the system of the real 2A8 (KNDS Deutschland ordered 123 for the German army, December 2024) and the ability the option uses (93, APS US Heavy Model Trophy).
   The base game's own Leopard 2A8 (503, the Baltic spec, in the public version) is not changed.
2. "Abrams M1E3 should be 6-7 second reload not 5-6": the M1E3 shared gun and main turret with the Abrams X, so it gets copies of both. The Abrams X keeps 5-6 s; the autoloader stays on both.
3. "M1E3 javelins to 3 ammo" (02:2x): 4 -> 3."""
LEO, E3 = 'DE Leopard 2A8', 'M1E3 Abrams'


def apply(t, g, ok, rec):
    U, W, T, AB, O = (t[k] for k in ('Units', 'WeaponsJson', 'TurretsJson', 'AbilitiesJson', 'OptionsJson'))
    rows = lambda tab, **kw: sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])
    leo, e3 = ([i for i, u in U.items() if u and u['Name'] == n] for n in (LEO, E3))
    ok(len(leo) == len(e3) == 1, ('one Leopard 2A8 for Germany, one M1E3', leo, e3)); leo, e3 = leo[0], e3[0]

    (pso,) = [o for m in rows('ModificationsJson', UnitId=leo) for o in rows('OptionsJson', ModificationId=m['Id']) if o['Name'] == 'Armor Leopard2A8 PSO']
    sep = O[413]
    ok((pso['Cost'], pso['UIName'], pso['Ability2Id']) == (5, 'Custom_Option_Uparmored', 93) and AB[93]['IsAPS'] and AB[93]['APSQuantity'] == 2, ('Leopard 2A8 package before', pso['Cost'], pso['UIName']))
    ok((sep['UIName'], sep['Cost']) == ('Custom_Option_Trophy_APS', 70) and AB[sep['Ability1Id']]['APSQuantity'] == AB[93]['APSQuantity'], ('SEP v3 Trophy option', sep['Cost']))
    g.put('OptionsJson', pso['Id'], {'UIName': 'Uparmored + Trophy APS', 'Cost': sep['Cost'], 'OptionPicture': O[414]['OptionPicture']})

    main, *_ = [r for r in rows('TurretUnitsJson', UnitId=e3) if not T[r['TurretId']]['ParentTurretId']]
    old = main['TurretId']; (gun,) = [r['WeaponId'] for r in rows('TurretWeaponsJson', TurretId=old) if W[r['WeaponId']]['Type'] == 110]
    ok((W[gun]['MagazineReloadTimeMin'], W[gun]['MagazineReloadTimeMax'], W[gun]['AutoLoaded']) == (5.0, 6.0, True), 'Abrams X gun before')
    new = g.add('WeaponsJson', W[gun], {'Name': 'MainGun 120 M1E3 M256 autoloader', 'MagazineReloadTimeMin': 6.0, 'MagazineReloadTimeMax': 7.0})
    turret = g.add('TurretsJson', T[old], {})
    for r in rows('TurretWeaponsJson', TurretId=old): g.add('TurretWeaponsJson', r, {'TurretId': turret, 'WeaponId': new if r['WeaponId'] == gun else r['WeaponId']})
    g.put('TurretUnitsJson', main['Id'], {'TurretId': turret})
    for r in rows('TurretUnitsJson', UnitId=e3):
        if T[r['TurretId']]['ParentTurretId'] == old:
            ok({x['UnitId'] for x in rows('TurretUnitsJson', TurretId=r['TurretId'])} == {e3}, ('M1E3 station of its own', T[r['TurretId']]['Name']))
            g.put('TurretsJson', r['TurretId'], {'ParentTurretId': turret})
    for r in rows('WeaponAmmunitionsJson', UnitId=e3, WeaponId=gun): g.put('WeaponAmmunitionsJson', r['Id'], {'WeaponId': new})
    (jav,) = [r for r in rows('WeaponAmmunitionsJson', UnitId=e3) if W[r['WeaponId']]['HUDName'].strip() == 'Javelin']
    ok(jav['Quantity'] == 4, ('M1E3 Javelins before', jav['Quantity'])); g.put('WeaponAmmunitionsJson', jav['Id'], {'Quantity': 3})
    mine = [r['TurretId'] for r in rows('TurretUnitsJson', UnitId=e3)]
    ok(all(T[i]['ParentTurretId'] in (None, 0, *mine) for i in mine) and not any(r['WeaponId'] == gun for i in mine for r in rows('TurretWeaponsJson', TurretId=i)) and len(rows('WeaponAmmunitionsJson', UnitId=e3, WeaponId=new)) == 2
       and (W[gun]['MagazineReloadTimeMin'], W[gun]['MagazineReloadTimeMax']) == (5.0, 6.0), 'M1E3: own gun and turret; the Abrams X keeps its own')
    out = {'leopard_2a8_option': {'id': pso['Id'], 'name': O[pso['Id']]['UIName'], 'cost': O[pso['Id']]['Cost']}, 'm1e3_gun': new, 'm1e3_turret': turret, 'reload_s': [6.0, 7.0], 'javelins': 3}
    rec['osama_armour_1229'] = out
    return out
