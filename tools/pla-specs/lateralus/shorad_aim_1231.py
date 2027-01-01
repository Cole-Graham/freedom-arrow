"""SHORAD aims in 0.8 to 1.2 s instead of 1 to 2 s (Lateralus 31 Dec 2026 22:28 PST, thread 1572962048705429598: "I want to increase SHORAD aim times that are 1-2s to 0.8-1.2s").
A rule, not a list: every weapon of a SHORAD vehicle (support category, Role 16) that can hit aircraft and aims in exactly 1 to 2 s, missiles and guns. Other times stay (HQ-11 0.5, LY-1 0.5, 1.0 s for HQ-6A,
AMRAAM-ER, CAMM-ER and the 76 mm guns). SAM (Role 15), ships, planes, helicopters and MANPADS squads have weapon rows of their own and stay.
IFV_GUNS: weapon rows that a SHORAD shares with fighting vehicles; they would aim faster at the ground too, so they stay until he says otherwise. The shared launchers of the Uran-9 (Igla-S) and the
MT-LB (Igla-N) follow. Runs on the final tables."""
OLD, NEW = (1.0, 2.0), (0.8, 1.2)
IFV_GUNS = {277: 'GSh-30K', 302: '2А91 57mm', 367: 'Bushmaster', 648: 'S-60 57mm'}
SHARED = {278, 310}


def carriers(t):
    """weapon -> units that carry it on a turret, loadout options and turrets on turrets included"""
    O, M, R = t['OptionsJson'], t['ModificationsJson'], t['TurretsJson']; on = {}
    for r in t['TurretUnitsJson'].values():
        if r: on.setdefault(r['TurretId'], set()).add(r['UnitId'])
    for o in O.values():
        m = M.get(o['ModificationId']) if o else None
        for k, v in (o or {}).items():
            if m and v and k.startswith('Turret') and k.endswith('Id'): on.setdefault(v, set()).add(m['UnitId'])
    more = True
    while more:
        more = False
        for i, r in R.items():
            up = on.get(r['ParentTurretId'], set()) if r and r.get('ParentTurretId') else set()
            if up - on.get(i, set()): on.setdefault(i, set()).update(up); more = True
    out = {}
    for r in t['TurretWeaponsJson'].values():
        if r: out.setdefault(r['WeaponId'], set()).update(on.get(r['TurretId'], ()))
    return out


def apply(t, g, ok, rec):
    U, W, A = t['Units'], t['WeaponsJson'], t['AmmunitionsJson']; shorad = {i for i, u in U.items() if u and u['Role'] == 16 and u['CategoryType'] == 3}
    air = {r['WeaponId'] for r in t['WeaponAmmunitionsJson'].values() if r and A.get(r['AmmunitionId']) and max(A[r['AmmunitionId']]['LowAltRange'], A[r['AmmunitionId']]['HighAltRange']) > 0}
    squads = {r['WeaponId'] for r in t['SquadWeaponsJson'].values() if r}; done, shared = {}, set()
    for i, units in sorted(carriers(t).items()):
        w = W.get(i); mine = {u for u in units if u in shorad}; others = {u for u in units if U.get(u)} - mine
        if not w or not mine or i not in air or (w['AimTimeMin'], w['AimTimeMax']) != OLD: continue
        if others or i in squads: shared.add(i)
        if i in IFV_GUNS: ok(w['HUDName'].strip() == IFV_GUNS[i], (i, 'a gun of the fighting vehicles', w['HUDName'])); continue
        g.put('WeaponsJson', i, {'AimTimeMin': NEW[0], 'AimTimeMax': NEW[1]}); done[i] = (w['HUDName'].strip(), sorted({U[u]['HUDName'].strip() for u in mine}))
    ok(shared == set(IFV_GUNS) | SHARED, ('only these rows are shared with other units', sorted(shared)))
    ok(len(done) >= 50 and all((W[i]['AimTimeMin'], W[i]['AimTimeMax']) == NEW for i in done), ('SHORAD weapons at 0.8 to 1.2 s', len(done)))
    rec['shorad_aim_1231'] = {str(k): v for k, v in done.items()}
    return {'weapons': len(done), 'vehicles': len({n for _, v in done.values() for n in v})}
