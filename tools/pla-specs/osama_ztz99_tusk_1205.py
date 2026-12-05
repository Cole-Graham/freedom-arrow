"""ZTZ-99 family on the Abrams SEP v2 TUSK stand-in (Osama 5 Dec 2026 03:5x-04:5x, thread 1567745029781454889: "I feel like we should rebuild
all of the ztz 99s with the stand in with the Abrams Tusk right" ... "Just move it to the Abrams well test in dev to see if it works").
Why: on the T-90M body (RU_T90M) the QJC-88 sits on TurretUnits Order 1, which that body never fires from (player fire logs 21-23 Nov: 0 shots),
and the turret has one cupola point, already used by the LSDW laser, so the ZTZ-99B2 30 mm had no free point (dev.15 shawn_ztz99b2_1204).
The vanilla M1A2 SEP v2 (unit 243, body US_M1A2SEP2) has a model-less main turret with 3 weapon points (TUSK 437: gun 0, coax 1, M2 2) and two
model-less cupolas (child Order 0 M2, child Order 1 M240).
Layout here, for ZTZ-99A 904, ZTZ-99A2 939, ZTZ-99G 948, ZTZ-99-II 1083 and TEST 1L ZTZ-99A 6012 (they share turret rows):
- body US_M1A2SEP2; every main turret ModelFileName None (as the Abrams);
- QJC-88 12.7 mm moves from hull mount 1 to cupola child Order 0 (the TUSK M2 cupola point) under every main turret variant; the mount 1 rows go;
- LSDW laser = cupola child Order 1 (the M240 cupola point) under the LSDW turrets;
- ZTZ-99B2: the ZBD-04 30 mm moves from its own cupola to main turret Order 2 (the TUSK loader M2 point); that cupola goes.
FAModels draws the Freedom Arrow 99 models over the body by unit Name (static, not aligned), so the look should not change; hit box, engine and
weapon origins come from the Abrams. Dev test only (Osama): check the Armory, the 99B/99B2 swaps and that QJC-88, LSDW and 30 mm fire."""
UNITS = (904, 939, 948, 1083, 1309, 6012)   # 1309 ZTZ-98 is a ZTZ-99 copy and shares turret 2011382
BODY_OLD, BODY = 'RU_T90M', 'US_M1A2SEP2'
CUPOLA_M2 = 438    # vanilla 'CupolaTurret M1A2SEP2 TUSK M2' (model-less, child Order 0)
B2_MAIN, B2_CUPOLA, B2_GUN = 3000012, 3000014, 2011175


def apply(t, g, ok, rec):
    U, T, TU, TW, W = (t[k] for k in ('Units', 'TurretsJson', 'TurretUnitsJson', 'TurretWeaponsJson', 'WeaponsJson'))
    ok(all(U[u]['ModelFileName'] == BODY_OLD for u in UNITS) and T[CUPOLA_M2]['ModelFileName'] is None and T[CUPOLA_M2]['ParentTurretId'] == 437,
       ('ZTZ-99 bodies / TUSK cupola', [U[u]['ModelFileName'] for u in UNITS]))
    tu = lambda u: [r for r in TU.values() if r and r['UnitId'] == u]
    tws = lambda k: sorted([r for r in TW.values() if r and r['TurretId'] == k], key=lambda r: r['Order'])
    mains = sorted({r['TurretId'] for u in UNITS for r in tu(u) if not T[r['TurretId']].get('ParentTurretId') and r['Order'] == 0})
    users = {k: {r['UnitId'] for r in TU.values() if r and r['TurretId'] == k} for k in mains}
    ok(all(us <= set(UNITS) for us in users.values()), ('99 main turrets used elsewhere', users))
    out = {'units': {}, 'mains': {}}
    for u in UNITS:
        g.put('Units', u, {'ModelFileName': BODY})
        hull = [r for r in tu(u) if r['Order'] == 1 and not T[r['TurretId']].get('ParentTurretId')]
        ok(len(hull) == 1 and [W[w['WeaponId']]['HUDName'] for w in tws(hull[0]['TurretId'])] == ['QJC-88 12.7 mm'], (u, 'QJC-88 hull mount', hull))
        out['units'][u] = {'qjc_tw': tws(hull[0]['TurretId'])[0]['Id'], 'hull_tu': hull[0]['Id']}
    with g.scope('plb'):
        for k in mains:
            ok(T[k]['ModelFileName'] == 'RU_T90M/RU_T90M_PKT', (k, 'main model', T[k]['ModelFileName']))
            g.put('TurretsJson', k, {'ModelFileName': None})
            kids = [c for c, r in T.items() if r and r.get('ParentTurretId') == k]
            for c in kids:   # existing cupolas (LSDW laser; the B2 30 mm) move to child Order 1 / go
                if c == B2_CUPOLA:
                    for r in [r for r in TU.values() if r and r['TurretId'] == c]: g.remove('TurretUnitsJson', r['Id'])
                    for r in tws(c): g.remove('TurretWeaponsJson', r['Id'])
                    g.remove('TurretsJson', c)
                    continue
                ok([W[w['WeaponId']]['HUDName'] for w in tws(c)] == ['LSDW'], (c, 'cupola is the LSDW laser'))
                for r in [r for r in TU.values() if r and r['TurretId'] == c]: g.put('TurretUnitsJson', r['Id'], {'Order': 1})
            if k == B2_MAIN:   # Osama 5 Dec 15:3x "The ztz-99b2 has its 50 cal still. It needs to be removed": no QJC-88 on the B2 (Shawn: 30 mm only)
                out['mains'][k] = {'cupola_qjc88': None, 'units': sorted(users[k])}
                continue
            cup = g.add('TurretsJson', T[CUPOLA_M2], {'Name': T[k]['Name'] + ' QJC-88 cupola', 'ParentTurretId': k})
            for u in sorted(users[k]):
                qjc = TW[out['units'][u]['qjc_tw']]
                if u == min(users[k]):
                    g.add('TurretWeaponsJson', qjc, {'TurretId': cup, 'Order': 0})
                src = next(r for r in TU.values() if r and r['UnitId'] == u and r['TurretId'] == k)
                g.add('TurretUnitsJson', src, {'TurretId': cup, 'Order': 0})
            out['mains'][k] = {'cupola_qjc88': cup, 'units': sorted(users[k])}
        ok(B2_MAIN in mains and [w['Order'] for w in tws(B2_MAIN)] == [0, 1] and 'ZPT-99 30 mm' in W[B2_GUN]['HUDName'], 'ZTZ-99B2 main turret')
        g.add('TurretWeaponsJson', tws(B2_MAIN)[1], {'TurretId': B2_MAIN, 'WeaponId': B2_GUN, 'Order': 2})
    for u in UNITS:
        g.remove('TurretUnitsJson', out['units'][u]['hull_tu'])
    for k in mains:
        ok(T[k]['ModelFileName'] is None and [w['Order'] for w in tws(k)] == ([0, 1, 2] if k == B2_MAIN else [0, 1]), (k, 'main weapons', [w['Order'] for w in tws(k)]))
        kids = sorted((r['Order'], [W[w['WeaponId']]['HUDName'] for w in tws(r['TurretId'])]) for r in TU.values()
                      if r and r['UnitId'] == min(users[k]) and T.get(r['TurretId'], {}).get('ParentTurretId') == k)
        if k == B2_MAIN:
            ok(all('QJC-88' not in ' '.join(ws) for _, ws in kids) and all(o in (0, 1) for o, _ in kids), (k, 'B2 cupolas: no QJC-88', kids))
            continue
        ok(kids[0] == (0, ['QJC-88 12.7 mm']) and all(o in (0, 1) for o, _ in kids) and len({o for o, _ in kids}) == len(kids), (k, 'cupolas', kids))
    for u in UNITS:
        ok(U[u]['ModelFileName'] == BODY and all(r['Order'] == 0 or T[r['TurretId']].get('ParentTurretId') for r in tu(u)), (u, 'no hull mount left'))
    rec['osama_ztz99_tusk_1205'] = out
    print('ZTZ-99 TUSK', out)
