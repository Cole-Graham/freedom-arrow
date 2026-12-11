"""CM-12: an additional T74 machine gun (Tim Gery 11 Dec 2026 08:4x #roc: "Add an additional T74 machine gun to the CM12.").
The CM-12 main turret (its own row, copied from the M60A1) has the M68A1 105mm and the M240 coax; the cupola has the M85.
The ROC T74 (the CM-34's copy of the M240) is added as a third gun on the main turret, with the CM-34's T74 row settings (Order 0,
channel 0, priority 1, as the coax). The M60A1 turret model has 2 weapon points, so the turret gets the ' [shared mount]' tag: runtime
SharedMount.cs (vetted, in dev since 2 Dec) gives it a third point, a copy of the main gun's. Ammo: 800 7.62x51mm, as the CM-12's M240
(Tim gave no count). Price unchanged. Runs after every other ROC row, so no ROC ID moves."""
CARD, DONOR, GUN, TAG, ROUNDS = 'ROC CM-12', 'ROC CM-34', 'T74', ' [shared mount]', 800


def apply(t, g, ok, rec):
    rows = lambda tab, **kw: sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])
    W, T = t['WeaponsJson'], t['TurretsJson']
    hud = lambda tw: W[tw['WeaponId']]['HUDName'].strip()
    uid, du = rec['roc']['cards'][CARD]['unit'], rec['roc']['cards'][DONOR]['unit']
    cost = t['Units'][uid]['Cost']
    (t74,) = {r['WeaponId'] for tu in rows('TurretUnitsJson', UnitId=du) for r in rows('TurretWeaponsJson', TurretId=tu['TurretId']) if hud(r) == GUN}
    (dam,) = rows('WeaponAmmunitionsJson', UnitId=du, WeaponId=t74)
    main = [tu['TurretId'] for tu in rows('TurretUnitsJson', UnitId=uid) if any(hud(r) == 'M240' for r in rows('TurretWeaponsJson', TurretId=tu['TurretId']))]
    ok(len(main) == 1, (CARD, 'one turret with the M240 coax', main)); mt = main[0]
    tw = rows('TurretWeaponsJson', TurretId=mt); coax = [r for r in tw if hud(r) == 'M240']
    ok([hud(r) for r in tw] == ['M68A1 105mm', 'M240'] and {x['UnitId'] for x in t['TurretUnitsJson'].values() if x and x['TurretId'] == mt} == {uid}
       and not rows('WeaponAmmunitionsJson', UnitId=uid, WeaponId=t74), (CARD, 'own main turret: M68A1 + M240, no T74 yet'))
    g.put('TurretsJson', mt, {'Name': T[mt]['Name'] + TAG})
    g.add('TurretWeaponsJson', coax[0], {'WeaponId': t74})
    g.add('WeaponAmmunitionsJson', dam, {'UnitId': uid, 'Quantity': ROUNDS})
    ws = [hud(r) for r in rows('TurretWeaponsJson', TurretId=mt)]
    ok(ws == ['M68A1 105mm', 'M240', GUN] and T[mt]['Name'].endswith(TAG) and t['Units'][uid]['Cost'] == cost
       and [r['Quantity'] for r in rows('WeaponAmmunitionsJson', UnitId=uid, WeaponId=t74)] == [ROUNDS],
       (CARD, 'readback: M68A1 + M240 + T74 on a shared-mount turret, T74 800 rounds, price unchanged', ws))
    out = {'unit': uid, 'turret': mt, 'name': T[mt]['Name'], 'guns': ws, 't74_weapon': t74, 'rounds': ROUNDS, 'cost': cost}
    rec['roc']['cards'][CARD]['extra_t74'] = out
    return out
