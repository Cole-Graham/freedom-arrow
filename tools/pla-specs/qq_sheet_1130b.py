"""QQ / Discord player reports, 30 Nov 2026 evening (12the12, forwarded by Osama 18:5x PST in thread 1573561286803980289).
- Helicopters with a fixed extra pylon: Z-9WA (always HJ-8), Z-9WA Recon (57 mm), Z-19 / Z-19G / Z-19 Recon (FS-70A / AKD-10) showed one weapon in
  every loadout. Their loadout options fill slots 1+ only and the unit has no default (slot-0) turret, so slot 0 kept a pylon from the unit's turret
  list. Vanilla gunless helicopters (Mi-8, AH-6, MQ-9) fill slot 0 from the loadout. Every option of these PLA air units now also sets slot 0 to the
  vanilla empty turret 160 (Turret Empty, no weapon), so only the chosen loadout's weapons are fitted.
- HQ-22 showed "HQ-9A missile": it shares the HQ-9A's launcher turrets and weapon rows. It gets its own copies (turret, weapon 'HQ-22 missile',
  launcher rows) and its round 3000001 is renamed 'HQ-22 missile'; its stats (range 1100 raw) are unchanged and the HQ-9A is untouched."""
EMPTY = 160


def apply(t, g, ok, rec):
    U, W, A, O, M, TT, TU, TW, WA = (t[k] for k in ('Units', 'WeaponsJson', 'AmmunitionsJson', 'OptionsJson', 'ModificationsJson', 'TurretsJson',
                                                    'TurretUnitsJson', 'TurretWeaponsJson', 'WeaponAmmunitionsJson'))
    rows = lambda tab, **kw: sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])
    # 1. slot 0 empty on PLA loadout air units without a default turret. OFF for 0.9.9-dev.3 (build 422): check_mount_weapons refuses slot 0 on the
    #    US_AH-1W body (vanilla loadouts there use slots 1-4 only; slot 0 is its chin-gun default mount), and an unproven slot can fail the spawn
    #    and freeze the match. Re-enable only with an in-game Skirmish test, or replace with an empty default (slot-0) turret.
    SLOT0 = False
    fixed = []
    for u in ([] if not SLOT0 else sorted(U.values(), key=lambda u: u['Id'])):
        if not u or u.get('CountryId') != 4 or u['Id'] < 900: continue
        opts = [o for m in rows('ModificationsJson', UnitId=u['Id']) if m.get('Type') == 3 for o in rows('OptionsJson', ModificationId=m['Id'])]
        if not opts or any(o.get('Turret0Id') for o in opts): continue
        tus = rows('TurretUnitsJson', UnitId=u['Id'])
        if any(TT[r['TurretId']].get('IsDefault') for r in tus) or not any('air pylon' in str(TT[r['TurretId']].get('Name')) for r in tus): continue
        if not any(r['TurretId'] == EMPTY for r in tus): g.add('TurretUnitsJson', tus[0], {'UnitId': u['Id'], 'TurretId': EMPTY, 'Order': 0})
        for o in opts: g.put('OptionsJson', o['Id'], {'Turret0Id': EMPTY})
        fixed.append(u['HUDName'])
    if SLOT0:
        for n in ('Z-9WA', 'Z-9WA Recon', 'Z-19', 'Z-19 Recon'): ok(n in fixed, ('slot 0 emptied', n, fixed))
    # 2. HQ-22 own launcher
    hq = U[6000]; ok(hq.get('HUDName') == 'HQ-22', 'HQ-22 unit 6000')
    ok(A[3000001]['HUDName'] == 'HQ-9A missile', 'HQ-22 round 3000001')
    g.put('AmmunitionsJson', 3000001, {'HUDName': 'HQ-22 missile'})
    hq_opts = [o for m in rows('ModificationsJson', UnitId=hq['Id']) for o in rows('OptionsJson', ModificationId=m['Id'])]
    split = []
    for tu in rows('TurretUnitsJson', UnitId=hq['Id']):
        tws = rows('TurretWeaponsJson', TurretId=tu['TurretId'])
        if not tws or not any(W[r['WeaponId']]['HUDName'] == 'HQ-9A missile' for r in tws): continue
        old_t = tu['TurretId']; new_t = g.add('TurretsJson', TT[old_t], {})
        for r in tws:
            w = r['WeaponId']; nw = g.add('WeaponsJson', W[w], {'HUDName': 'HQ-22 missile'})
            g.add('TurretWeaponsJson', r, {'TurretId': new_t, 'WeaponId': nw})
            for wa in rows('WeaponAmmunitionsJson', UnitId=hq['Id'], WeaponId=w): g.put('WeaponAmmunitionsJson', wa['Id'], {'WeaponId': nw})
            split.append((old_t, new_t, w, nw))
        g.put('TurretUnitsJson', tu['Id'], {'TurretId': new_t})
        for o in hq_opts:
            for i in range(21):
                if o.get(f'Turret{i}Id') == old_t: g.put('OptionsJson', o['Id'], {f'Turret{i}Id': new_t})
    ok(len(split) == 2, ('HQ-22 launchers split', split))
    ok(all(W[r['WeaponId']]['HUDName'] != 'HQ-9A missile' for r in rows('WeaponAmmunitionsJson', UnitId=hq['Id'])), 'HQ-22 has no HQ-9A missile left')
    for h9 in [u for u in U.values() if u and u.get('HUDName') == 'HQ-9A']:
        ok(all(W[r['WeaponId']]['HUDName'] == 'HQ-9A missile' for r in rows('WeaponAmmunitionsJson', UnitId=h9['Id'])), ('HQ-9A unchanged', h9['Id']))
    rec['qq_sheet_1130b'] = {'slot0_empty': fixed, 'hq22_split': split}
    print('QQ SHEET 1130b slot-0 empty on', fixed, '; HQ-22 split', split)
