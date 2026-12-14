"""Z-21 / Z-10 air-to-air missiles timed as helicopter weapons (Lateralus 13 Dec 2026 21:3x PST, thread 1568104480459722894: "the air escort loadout
of the Z-21 has too much ammo (6, it should have 4)... and the shot reload it 3 seconds when most helicopters like that have 1-1.5 seconds shot
reload. I'm guessing they are implemented wrong on the z-21").
Cause: the Z-21 and Z-10 family carry the PLA *plane* missile weapons (PL-10 x2 2016378, PL-10 x1 2016402, PL-9 x1 2016973: 12-13 s between
shots, 3 s magazine reload, shared with the J-8D, J-10, J-11, J-16, J-20, J-50 and Su-30MKK). Vanilla helicopter AAMs (AIM-9 x1 Helicopter 85,
Stinger x2 Helicopter 354, R-73 x1 Heli 929) use 3-4 s and no magazine reload; the game divides the time by the number of pylons.
Fix:
- Two helicopter copies (the plane rows stay for the planes): PL-10 x2 heli and PL-9 x1 heli, 2-3 s between shots, no magazine reload, which
  gives 1-1.5 s a shot on two pylons. The helicopter-only pylon turrets (Z-21 2017198/2017200/2017202, Z-10 family 2017072) and the
  helicopters' ammunition rows point at them.
- Z-21 Air escort: 4 PL-10 (2 pylons x 2), not 6: the two extra PL-10 x1 pylons (slots 3-4) become empty, as on the Long range loadout; the
  now unused PL-10 x1 pylon row and its ammunition leave the Z-21. Price unchanged (90)."""
PL10X2, PL10X1, PL9 = 2016378, 2016402, 2016973
Z21, ESCORT = 1104, 'Air escort'
HELIS = (913, 978, 1104, 1239, 1270)                     # Z-10K, Z-10, Z-21, Air Force Z-10, Z-10U
HELI_TURRETS = {2017198: PL9, 2017200: PL10X2, 2017202: PL10X1, 2017072: PL9}
EMPTY = 160
HELI_TIME = {'TimeBetweenBurstsMin': 2.0, 'TimeBetweenBurstsMax': 3.0, 'MagazineReloadTimeMin': 0.0, 'MagazineReloadTimeMax': 0.0}


def apply(t, g, ok, rec):
    W, TU, TW, WA, M, O = (t[k] for k in ('WeaponsJson', 'TurretUnitsJson', 'TurretWeaponsJson', 'WeaponAmmunitionsJson', 'ModificationsJson', 'OptionsJson'))
    rows = lambda tab, **kw: [r for r in sorted(t[tab].values(), key=lambda r: r['Id']) if r and all(r.get(k) == v for k, v in kw.items())]
    for w in (PL10X2, PL9):
        ok(W[w]['TimeBetweenBurstsMin'] == 12.0 and W[w]['MagazineReloadTimeMin'] == 3.0, (w, 'plane timing', W[w]['TimeBetweenBurstsMin']))
    heli = {PL10X2: g.add('WeaponsJson', W[PL10X2], dict(HELI_TIME, Name='PLA air PL-10 x2 heli')),
            PL9: g.add('WeaponsJson', W[PL9], dict(HELI_TIME, Name='PLA air PL-9 x1 heli'))}
    # turrets used only by these helicopters
    for tid, w in HELI_TURRETS.items():
        users = {r['UnitId'] for r in rows('TurretUnitsJson', TurretId=tid)}
        users |= {M[o['ModificationId']]['UnitId'] for o in t['OptionsJson'].values() if o and any(o.get(f'Turret{i}Id') == tid for i in range(21))}
        ok(users and users <= set(HELIS), (tid, 'helicopter-only turret', sorted(users)))
        tw = rows('TurretWeaponsJson', TurretId=tid)
        ok([r['WeaponId'] for r in tw] == [w], (tid, 'turret weapon', [r['WeaponId'] for r in tw]))
        if w in heli: g.put('TurretWeaponsJson', tw[0]['Id'], {'WeaponId': heli[w]})
    # Z-21 Air escort: 4 missiles
    mods = rows('ModificationsJson', UnitId=Z21)
    esc = [o for m in mods for o in rows('OptionsJson', ModificationId=m['Id']) if o['UIName'] == ESCORT]
    ok(len(esc) == 1 and [esc[0][f'Turret{i}Id'] for i in range(1, 5)] == [2017200, 2017200, 2017202, 2017202], ('Z-21 escort turrets', esc))
    g.put('OptionsJson', esc[0]['Id'], {'Turret3Id': EMPTY, 'Turret4Id': EMPTY})
    # the PL-10 x1 pylon is no longer on any Z-21 loadout: its turret row goes with its ammunition (a weapon without ammo refuses all FA data)
    ok(not any(o.get(f'Turret{i}Id') == 2017202 for o in t['OptionsJson'].values() if o for i in range(21)), 'PL-10 x1 pylon unused')
    for r in rows('TurretUnitsJson', UnitId=Z21, TurretId=2017202): g.remove('TurretUnitsJson', r['Id'])
    moved = []
    for u in HELIS:
        for r in rows('WeaponAmmunitionsJson', UnitId=u):
            w, rid = r['WeaponId'], r['Id']
            if w == PL10X1 and u == Z21: g.remove('WeaponAmmunitionsJson', rid); moved.append((u, rid, 'removed'))
            elif w in heli: g.put('WeaponAmmunitionsJson', rid, {'WeaponId': heli[w]}); moved.append((u, rid, heli[w]))
    ok(len(moved) == 7, ('ammo rows', moved))
    rec['lateralus_heli_aam_1213'] = {'heli_weapons': heli, 'escort_option': esc[0]['Id'], 'ammo_rows': moved}
    print('heli AAM 1213', rec['lateralus_heli_aam_1213'])
