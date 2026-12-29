"""KF41 Lynx on the numbers of the Type 100 CSV (Osama 29 Dec 2026 02:23-02:24 PST, Virgil's channel): "KF41 Lynx is basically like the Chinese Type 100 CSV", "except it has 7 seats", "armor and gun
stats just change the name obviuosly because its a german unit". Until then it was a copy of the M2A3 Bradley: 25 mm, 7 TOW-2B, 100 mm front, 65 points.
- The CSV's own rows: armour (500 / 700 front, 14 health), speed (80 / 63 / 40), Very Good Optics, laser + smoke + supply; a later change of those rows moves both vehicles. Price 160 as the CSV.
- Gun: copy of the 40 mm CT and its two rounds under German names: Wotan 35 (Rheinmetall's 35 x 228 mm automatic cannon offered for the Lynx). The coaxial machine gun of the other German IFVs stays.
- One option category: the CSV's APS (two charges, +60) as StrikeShield, Rheinmetall's own system. No missiles, as the plain CSV; its CH-901 loadouts have no launcher on this model.
- Seven seats, its tab (vehicles, the CSV is a recon card) and its four cards stay."""
KF, CSV = 'DE KF41 Lynx', 'PLA ZBD-100 transport'


def apply(t, g, ok, rec):
    U, W, A, T, AB = (t[k] for k in ('Units', 'WeaponsJson', 'AmmunitionsJson', 'TurretsJson', 'AbilitiesJson'))
    rows = lambda tab, **kw: sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])
    (kf,), (csv,) = ([i for i, u in U.items() if u and u['Name'] == n] for n in (KF, CSV))
    ok(U[kf]['Cost'] == 65 and U[kf]['InfantrySlots'] == 7 and U[csv]['InfantrySlots'] == 6, ('KF41 and CSV before', U[kf]['Cost'], U[kf]['InfantrySlots']))

    # armour, speed, optics: one row each, the CSV's
    for tab, key in (('UnitArmorsJson', 'ArmorId'), ('UnitPropulsionsJson', 'MobilityId'), ('SensorUnitsJson', 'SensorId')):
        (src,) = rows(tab, UnitId=csv); first, *rest = rows(tab, UnitId=kf)
        g.put(tab, first['Id'], {key: src[key]})
        for r in rest: g.remove(tab, r['Id'])

    # gun and rounds
    (gun0,) = {r['WeaponId'] for r in rows('WeaponAmmunitionsJson', UnitId=csv)}
    gun = g.add('WeaponsJson', W[gun0], {'Name': 'Autocannon 35 KF41 Wotan', 'HUDName': 'Wotan 35 mm', 'HUDIcon': 'M242'})
    like = {}
    for r in rows('WeaponAmmunitionsJson', UnitId=csv):
        kind = 'APFSDS' if A[r['AmmunitionId']]['HUDName'].endswith('APFSDS') else 'HE airburst'
        like[g.add('AmmunitionsJson', A[r['AmmunitionId']], {'Name': f'Round 35 Wotan {kind}', 'HUDName': f'35x228mm {kind}'})] = r
    ok(len(like) == 2 and {A[a]['Airburst'] for a in like} == {True, False}, 'CSV: one APFSDS, one airburst HE')
    for r in rows('WeaponAmmunitionsJson', UnitId=kf):
        if W[r['WeaponId']]['HUDName'].strip() != 'M240': g.remove('WeaponAmmunitionsJson', r['Id'])
    for a, r in like.items(): g.add('WeaponAmmunitionsJson', r, {'UnitId': kf, 'WeaponId': gun, 'AmmunitionId': a})

    # turret of its own: gun and coaxial machine gun
    links = rows('TurretUnitsJson', UnitId=kf); base = next(r for r in links if T[r['TurretId']]['IsDefault'])
    turret = g.add('TurretsJson', T[base['TurretId']], {})
    for w in rows('TurretWeaponsJson', TurretId=base['TurretId']):
        if w['Order'] == 0: g.add('TurretWeaponsJson', w, {'TurretId': turret, 'WeaponId': gun})
        elif W[w['WeaponId']]['HUDName'].strip() == 'M240': g.add('TurretWeaponsJson', w, {'TurretId': turret})
    for r in links: g.put('TurretUnitsJson', r['Id'], {'TurretId': turret}) if r is base else g.remove('TurretUnitsJson', r['Id'])

    # abilities and the one option category
    plain, = (r['AbilityId'] for r in rows('UnitAbilitiesJson', UnitId=csv))
    aps0, = (r['AbilityId'] for i in U if U[i] and U[i]['Name'] == 'PLA ZBD-100 transport APS' for r in rows('UnitAbilitiesJson', UnitId=i))
    aps = g.add('AbilitiesJson', AB[aps0], {'Name': 'DE KF41 smoke supply laser StrikeShield', 'IsDefault': False})   # one default ability a unit
    a, b, *rest = rows('UnitAbilitiesJson', UnitId=kf)
    g.put('UnitAbilitiesJson', a['Id'], {'AbilityId': plain}); g.put('UnitAbilitiesJson', b['Id'], {'AbilityId': aps})
    for r in rest: g.remove('UnitAbilitiesJson', r['Id'])
    for m in rows('ModificationsJson', UnitId=kf):
        opts = rows('OptionsJson', ModificationId=m['Id'])
        if m['UIName'] != 'Custom_Slot_Protection_system':
            for o in opts: g.remove('OptionsJson', o['Id'])
            g.remove('ModificationsJson', m['Id']); continue
        for o in opts:
            none = o['UIName'] == 'Custom_Option_None'
            g.put('OptionsJson', o['Id'], {'Name': 'Ability KF41 ' + ('Base' if none else 'StrikeShield'), 'UIName': 'Custom_Option_None' if none else 'StrikeShield APS', 'Cost': 0 if none else 60,
                                          'Ability1Id': plain if none else aps, 'Ability2Id': 0, 'Ability3Id': 0, 'Turret0Id': turret})
    g.put('Units', kf, {'Cost': U[csv]['Cost']})

    # checks: the numbers of the CSV
    same = lambda x, y: {k for k in x if x[k] != y[k]} - {'Id', 'Name', 'HUDName', 'HUDIcon'}
    ok(not same(W[gun], W[gun0]) and all(not same(A[a], A[r['AmmunitionId']]) for a, r in like.items()), 'KF41 gun and rounds = the CSV in every number')
    ok([(r['WeaponId'], r['Quantity']) for r in rows('WeaponAmmunitionsJson', UnitId=kf) if r['WeaponId'] == gun] == [(gun, 100), (gun, 234)], 'KF41: 100 and 234 rounds')
    for tab, key in (('UnitArmorsJson', 'ArmorId'), ('UnitPropulsionsJson', 'MobilityId'), ('SensorUnitsJson', 'SensorId')):
        ok([r[key] for r in rows(tab, UnitId=kf)] == [r[key] for r in rows(tab, UnitId=csv)], ('KF41 = CSV', tab))
    slots = rows('ModificationsJson', UnitId=kf); opts = [(o['UIName'], o['Cost']) for m in slots for o in rows('OptionsJson', ModificationId=m['Id'])]
    ok(len(slots) == 1 and sorted(opts) == [('Custom_Option_None', 0), ('StrikeShield APS', 60)] and AB[aps]['APSQuantity'] == 2 and U[kf]['InfantrySlots'] == 7, ('KF41 options', opts))
    ok({r['UnitId'] for r in rows('TurretUnitsJson', TurretId=turret)} == {kf} and len(rows('TurretUnitsJson', UnitId=kf)) == 1, 'KF41: a turret of its own')
    out = {'unit': kf, 'like': csv, 'gun': gun, 'rounds': list(like), 'turret': turret, 'cost': U[kf]['Cost'], 'seats': 7, 'options': opts}
    rec['osama_kf41_1229'] = out
    return out
