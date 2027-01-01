"""SHORAD and MANPADS aim in 0.8 to 1.2 s instead of 1 to 2 s (Lateralus 31 Dec 2026, thread 1572962048705429598). His words: 22:28 "I want to increase SHORAD aim times that are 1-2s to 0.8-1.2s"; 22:39 "yeah do it
for the guns and give them their own copy / I also want MANPADs to get the aim time buff as well", "and MANPADs on vehicles/helicopters as well"; 22:45 "Actually
keep all helicopter MANPADs at 1-2s", "make the second launcher 1.8 - 2.2 s".
Rules, not lists, for weapons that aim in exactly 1 to 2 s:
1. every weapon of a SHORAD vehicle (support category, Role 16) that can hit aircraft, missiles and guns;
2. every shoulder-fired missile: in squads (weapon type 85), and the same missiles on other ground vehicles (MANPADS below, by the name of the round).
3. the second launcher of a two-launcher team aims in 1.8 to 2.2 s instead of 2 to 3 s: still one second after the first.
GUNS: four guns that a SHORAD shared with fighting vehicles. The SHORAD gets a copy of its own, the Bradley, LAV-25, T-15, MT-LB and Toros keep 1 to 2 s: they would aim faster at the ground too.
Other times stay: HQ-11 and LY-1 0.5 s, HQ-6A, AMRAAM-ER, CAMM-ER and the 76 mm guns 1.0 s. SAM (Role 15), ships, planes, drones and every helicopter stay too. Runs on the final tables."""
OLD, NEW = (1.0, 2.0), (0.8, 1.2)
OLD2, NEW2 = (2.0, 3.0), (1.8, 2.2)   # second launcher
GUNS = {277: 'GSh-30K', 302: '2А91 57mm', 367: 'Bushmaster', 648: 'S-60 57mm'}
SQUAD = 85   # weapon type of a shoulder-fired missile
MANPADS = ('Stinger', 'Igla', 'Verba', 'Mistral', 'Starstreak', 'RBS 70', 'QW-', 'FN-6', 'HN-6', 'Grom', 'Piorun', 'Type 91', 'KP-SAM')


def carriers(t, mounts=False):
    """weapon (or mount) -> units that carry it on a turret, loadout options and turrets on turrets included"""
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
    if mounts: return on
    out = {}
    for r in t['TurretWeaponsJson'].values():
        if r: out.setdefault(r['WeaponId'], set()).update(on.get(r['TurretId'], ()))
    return out


def own_guns(t, g, ok, heli, shorad):
    """a copy of each shared gun for the SHORAD vehicles; the mounts are not shared"""
    U, W, out = t['Units'], t['WeaponsJson'], {}
    for gun, name in GUNS.items():
        ok(W[gun]['HUDName'].strip() == name and (W[gun]['AimTimeMin'], W[gun]['AimTimeMax']) == OLD, (gun, 'shared gun', W[gun]['HUDName'])); on = carriers(t, True)
        links = [r for r in t['TurretWeaponsJson'].values() if r and r['WeaponId'] == gun]; mine = [r for r in links if {u for u in on.get(r['TurretId'], ()) if U.get(u)} & shorad]
        units = {u for r in mine for u in on[r['TurretId']] if U.get(u)}; ok(mine and len(mine) < len(links) and units <= shorad, (name, 'mounts of the SHORAD only', sorted(U[u]['HUDName'] for u in units)))
        new = g.add('WeaponsJson', W[gun], {'Name': W[gun]['Name'].strip() + ' SHORAD', 'AimTimeMin': NEW[0], 'AimTimeMax': NEW[1]})
        for r in mine: g.put('TurretWeaponsJson', r['Id'], {'WeaponId': new})
        rounds = [r for r in t['WeaponAmmunitionsJson'].values() if r and r['WeaponId'] == gun and r['UnitId'] in units]; ok({r['UnitId'] for r in rounds} == units, (name, 'rounds of each vehicle'))
        for r in rounds: g.put('WeaponAmmunitionsJson', r['Id'], {'WeaponId': new})
        if gun in heli['radarWeapons']: heli['radarWeapons'] = sorted({*heli['radarWeapons'], new})
        ok((W[gun]['AimTimeMin'], W[gun]['AimTimeMax']) == OLD and not units & carriers(t)[gun], (name, 'the fighting vehicles keep theirs')); out[new] = (name, sorted(U[u]['HUDName'].strip() for u in units))
    return out


def apply(t, g, ok, rec, heli):
    U, W, A = t['Units'], t['WeaponsJson'], t['AmmunitionsJson']; shorad = {i for i, u in U.items() if u and u['Role'] == 16 and u['CategoryType'] == 3}
    air, man = set(), set()
    for r in t['WeaponAmmunitionsJson'].values():
        a = A.get(r['AmmunitionId']) if r else None
        if not a or max(a['LowAltRange'], a['HighAltRange']) <= 0: continue
        air.add(r['WeaponId'])
        if a['Seeker'] and any(n in a['HUDName'] for n in MANPADS): man.add(r['WeaponId'])
    squads = {r['WeaponId'] for r in t['SquadWeaponsJson'].values() if r}; done = {'guns': own_guns(t, g, ok, heli, shorad), 'shorad': {}, 'squads': {}, 'second launchers': {}, 'other vehicles': {}}
    on = carriers(t)   # after the copies: the shared guns are no SHORAD weapons any more
    for i, w in sorted(W.items()):
        aim = w and (w['AimTimeMin'], w['AimTimeMax']); second = aim == OLD2 and i in squads and w['Type'] == SQUAD
        if not w or not second and (i not in air or aim != OLD): continue   # the Stinger team's second launcher has no rounds in the base game, it follows all the same
        units = {u for u in on.get(i, ()) if U.get(u)}; names = lambda ids: sorted({U[u]['HUDName'].strip() for u in ids})
        if units & shorad: kind, who = 'shorad', names(units)
        elif i in squads and w['Type'] == SQUAD: kind, who = 'second launchers' if second else 'squads', names({r['UnitId'] for r in t['SquadWeaponsJson'].values() if r and r['WeaponId'] == i and U.get(r['UnitId'])}); ok(second or i in man, (i, w['HUDName'], 'a shoulder-fired missile that MANPADS does not name'))
        elif i in man and units and i not in squads and {U[u]['Type'] for u in units} == {4}: kind, who = 'other vehicles', names(units)
        else: continue
        g.put('WeaponsJson', i, dict(zip(('AimTimeMin', 'AimTimeMax'), NEW2 if second else NEW))); done[kind][i] = (w['HUDName'].strip(), who)
    left = sorted((i, W[i]['HUDName']) for i in on if i in air and W.get(i) and (W[i]['AimTimeMin'], W[i]['AimTimeMax']) == OLD and {u for u in on[i] if u in shorad})
    ok(not left and len(done['shorad']) >= 50 and len(done['squads']) >= 12 and len(done['second launchers']) == 4 and len(done['other vehicles']) == 2, ('0.8 to 1.2 s', left, {k: len(v) for k, v in done.items()}))
    ok(all((W[i]['AimTimeMin'], W[i]['AimTimeMax']) == OLD for i in GUNS), 'the guns of the fighting vehicles still aim in 1 to 2 s')
    rec['shorad_aim_1231'] = {k: {str(i): x for i, x in v.items()} for k, v in done.items()}
    return {k: len(v) for k, v in done.items()}
