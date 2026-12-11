"""Mortar rework (Lateralus 10 Dec 2026, thread Lateralus4 1580640410185764885: "go" on the proposal sheet
https://docs.google.com/spreadsheets/d/1Mng1IQzFJb8cIPHf7WdgCXBdCe6CXk0bJlDkP1dcnrI/edit). Every build (live gameplay, RC and dev).
Range proposal: 2,200 x (practical real km / 5)^0.4 on the card (= raw x 2), 81/82 mm 2,200, cap 3,300, rounded to 50 m; both dispersion radii
up by the same % (rounded to 5 m on the card), a range cut keeps its dispersion. 37 existing rows + 3 new ones; ROC rows only where they exist.
Damage proposal (Nona and PLL-05 only, explosive fill on the tube-artillery curve, Lateralus "use explosive fill"): bomb 2.6 kg = damage 7.5,
blast 60, overpressure 45; 3OF49 shell 4.9 kg = 10.5 / 80 / 55, supply 35; 3OF50 RAP 3.0 kg = 8 / 65 / 45, supply 25 (card metres).
Loadouts: 2S9 Nona-S 90 -> 60: bombs (new, default) +0 21 HE + 9 smoke, howitzer rounds (new) +40 21 shells + 9 smoke, RAP (Nona-SM) +20,
cluster (Nona-S) +30. 2S23 Nona-SVK: howitzer rounds (new) +40 21 shells + 9 smoke; Short +0 and Long range +15 unchanged; no cluster.
PLL-05 (no options before): base 80 -> 60 (Lateralus 10 Dec 15:5x) -> 70 (20:1x); ammunition slot, bombs +0 24 HE + 12 smoke (was 21 + 9), howitzer rounds +45 -> +40 (20:1x) 24 shells + 12 smoke, RAP +20
24 RAP + 12 smoke (no Kitolov-2M). build() runs before the reserved-ID hook (it creates rows); finish() is the last data section, so its
values are final. The new loadouts' smoke rows are listed in rec (smoke_rows) so osama_arty_smoke_1127's every-row check skips them,
and all new loadout rows (wa_rows) so mortars_vanilla_1127 does not treat them as FA leftovers;
the PLL-05 default smoke row follows Lateralus's 24 + 12 (Osama 27 Nov had set 8). The 3OF49 shell flies the artillery arc (TrajectoryType 20: BallisticsCalculationsHelper's artillery curve, lower than the
mortar curve) with the 152 mm howitzer explosion sound and impact effect (Lateralus 13:2x; presets of row 236 Shell 152 2A33 HE). Not tested in a game."""
NONA_S, NONA_SVK, PLL = 207, 218, 926
# id: (name, raw range now, raw H now, raw V now, raw range new, raw H new, raw V new)
RANGE = {
    133: ('Obus 81 M252 HE', 900.0, 40.0, 40.0, 1100.0, 50.0, 50.0),
    132: ('Obus 81 M252 SMK', 900.0, 40.0, 40.0, 1100.0, 50.0, 50.0),
    134: ('Obus 82 HE', 900.0, 40.0, 40.0, 1100.0, 50.0, 50.0),
    136: ('Obus 82 SMK', 900.0, 40.0, 40.0, 1100.0, 50.0, 50.0),
    410: ('Obus 82 Vasilyok HE', 750.0, 40.0, 40.0, 1100.0, 57.5, 57.5),
    2021525: ('PLA Lynx 81mm Mortar 82mm HE', 900.0, 75.0, 100.0, 1100.0, 92.5, 122.5),
    2021526: ('PLA Lynx 81mm Mortar 82mm smoke', 900.0, 75.0, 100.0, 1100.0, 92.5, 122.5),
    2900017: ('ROC 107mm HE', 1000.0, 60.0, 60.0, 1250.0, 75.0, 75.0),
    2900016: ('ROC 107mm smoke', 1000.0, 60.0, 60.0, 1250.0, 75.0, 75.0),
    150: ('Obus 120 2A51 Cluster', 1050.0, 60.0, 60.0, 1275.0, 72.5, 72.5),
    190: ('Obus 120 2A51 HE', 1050.0, 60.0, 60.0, 1275.0, 72.5, 72.5),
    192: ('Obus 120 2A51 SMK', 1050.0, 60.0, 60.0, 1275.0, 72.5, 72.5),
    193: ('Obus 120 2A51M SMK', 1050.0, 60.0, 60.0, 1275.0, 72.5, 72.5),
    183: ('Obus 120 Dilemma HE', 1000.0, 60.0, 60.0, 1275.0, 77.5, 77.5),
    6: ('Obus 120 M121 HE', 1000.0, 60.0, 60.0, 1275.0, 77.5, 77.5),
    422: ('Obus 120 M121 HE Guided', 1000.0, 40.0, 40.0, 1275.0, 50.0, 50.0),
    87: ('Obus 120 M121 SMK', 1000.0, 60.0, 60.0, 1275.0, 77.5, 77.5),
    2009463: ('PLA PLL-05 120 mm gun-mortar ammunition', 1050.0, 60.0, 60.0, 1275.0, 72.5, 72.5),   # = Nona HE bomb 190 (Lateralus 10 Dec 20:1x: 'same range and dispersion as the Nona's standard high explosive rounds')
    2018957: ('PLA PLL-05 120 mm smoke', 1050.0, 60.0, 60.0, 1275.0, 72.5, 72.5),   # = Nona smoke 192 (Lateralus 10 Dec 20:1x 'yes the smokes should match')
    409: ('Obus 240 HE Guided', 1100.0, 40.0, 40.0, 1400.0, 50.0, 50.0),
    71: ('Obus 240 HE', 1100.0, 60.0, 60.0, 1425.0, 77.5, 77.5),
    2021523: ('PLA Lynx Howitzer 120 mm gun-mortar ammunition', 1800.0, 75.0, 100.0, 1425.0, 75.0, 100.0),
    2021524: ('PLA Lynx Howitzer 120 mm smoke', 1800.0, 75.0, 100.0, 1425.0, 75.0, 100.0),
    2020596: ('PLA PLZ-25 120 mm HE', 1050.0, 60.0, 60.0, 1425.0, 82.5, 82.5),
    2020598: ('PLA PLZ-25 120 mm laser-guided', 1200.0, 40.0, 40.0, 1425.0, 47.5, 47.5),
    2020599: ('PLA PLZ-25 120 mm smoke', 1050.0, 60.0, 60.0, 1425.0, 82.5, 82.5),
    417: ('Obus 120 2A80 Vena HE', 1050.0, 60.0, 60.0, 1450.0, 82.5, 82.5),
    416: ('Obus 120 2A80 Vena HE-RAP', 1200.0, 60.0, 60.0, 1450.0, 72.5, 72.5),
    414: ('Obus 120 2A80 Vena SMK', 1050.0, 60.0, 60.0, 1450.0, 82.5, 82.5),
    450: ('Obus 120 Magnolia Cluster', 1200.0, 60.0, 60.0, 1450.0, 72.5, 72.5),
    623: ('Obus 120 M121 HE-RAP', 1200.0, 60.0, 60.0, 1475.0, 75.0, 75.0),
    405: ('Obus 120 2A51 HE Guided', 1200.0, 40.0, 40.0, 1550.0, 52.5, 52.5),
    418: ('Obus 120 2A51M HE Guided', 1200.0, 40.0, 40.0, 1550.0, 52.5, 52.5),
    404: ('Obus 120 2A51 HE-RAP', 1200.0, 60.0, 60.0, 1600.0, 80.0, 80.0),
    191: ('Obus 120 2A51M HE-RAP', 1200.0, 60.0, 60.0, 1600.0, 80.0, 80.0),
    415: ('Obus 120 2A80 Vena HE Guided', 1200.0, 40.0, 40.0, 1600.0, 52.5, 52.5),
    624: ('Obus 120 M121 HE Guided PERM', 1200.0, 40.0, 40.0, 1650.0, 55.0, 55.0)
}
BOMB = {'Damage': 7.5, 'HealthAOERadius': 30.0, 'OverpressureRadius': 22.5, 'SupplyCost': 20.0}
SHELL = {'Damage': 10.5, 'HealthAOERadius': 40.0, 'OverpressureRadius': 27.5, 'SupplyCost': 35.0, 'GroundRange': 1375.0,
         'DispersionHorizontalRadius': 82.5, 'DispersionVerticalRadius': 82.5, 'IgnoreCover': 0.0,
         'TrajectoryType': 20, 'MinimalRange': 200.0, 'MuzzleVelocity': 405.0, 'AudioPreset': 'AmmunitionSoundsPreset_SFX_SHELL_140-155', 'FXPreset': 'AMMUNITION_VFX_PRESET_SHELL_152-155mm_HE'}   # Artillery arc, lower than the mortar's (Lateralus 10 Dec 13:2x: 'The howitzer rounds should use a different lower altitude firing arc')
RAP = {'Damage': 8.0, 'HealthAOERadius': 32.5, 'OverpressureRadius': 22.5, 'SupplyCost': 25.0, 'TrajectoryType': 20, 'MinimalRange': 200.0, 'MuzzleVelocity': 405.0}   # 3OF50 is a shell: artillery arc (Lateralus 13:2x 'Yes'); minimum range 400 card and muzzle velocity 405 (Lateralus 'go 405') like every howitzer round (InterpolateArtilleryTrajectory blends min/max curves)
PLL_RAP = {**RAP, 'GroundRange': 1600.0, 'DispersionHorizontalRadius': 80.0, 'DispersionVerticalRadius': 80.0, 'IgnoreCover': 0.0}
NONA_BOMB_HE, NONA_SMK, NONAM_SMK, NONA_RAP, NONAM_RAP, PLL_HE, PLL_SMK = 190, 192, 193, 404, 191, 2009463, 2018957


def rows(t, tab, **kw):
    return sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])


def _loadout(t, g, uid, turret, weapon, name, ammo, opt_from, opt):
    """Weapon/turret copies are named "... Shells", not "Howitzer": osama_howitzer_cover_1202 treats any "...owitzer" launcher as a howitzer.
    Copy a main turret (and its child turrets) with a copy of its gun; the copy carries `ammo` [(ammo id, count)]."""
    W, T = t['WeaponsJson'], t['TurretsJson']
    nw = g.add('WeaponsJson', W[weapon], {'Name': W[weapon]['Name'] + ' ' + name})
    nt = g.add('TurretsJson', T[turret], {'Name': T[turret]['Name'] + ' ' + name, 'IsDefault': False})
    for x in rows(t, 'TurretWeaponsJson', TurretId=turret): g.add('TurretWeaponsJson', x, {'TurretId': nt, 'WeaponId': nw if x['WeaponId'] == weapon else x['WeaponId']})
    kids = {}
    for c in [r for r in T.values() if r and r.get('ParentTurretId') == turret]:
        kids[c['Id']] = k = g.add('TurretsJson', c, {'Name': c['Name'] + ' ' + name, 'ParentTurretId': nt})
        for x in rows(t, 'TurretWeaponsJson', TurretId=c['Id']): g.add('TurretWeaponsJson', x, {'TurretId': k})
    for r in rows(t, 'TurretUnitsJson', UnitId=uid):
        if r['TurretId'] == turret: g.add('TurretUnitsJson', r, {'TurretId': nt})
        elif r['TurretId'] in kids: g.add('TurretUnitsJson', r, {'TurretId': kids[r['TurretId']]})
    tmpl = rows(t, 'WeaponAmmunitionsJson', UnitId=uid, WeaponId=weapon)[0]
    was = [g.add('WeaponAmmunitionsJson', tmpl, {'WeaponId': nw, 'AmmunitionId': a, 'Quantity': n, 'Order': i}) for i, (a, n) in enumerate(ammo)]
    o = g.add('OptionsJson', opt_from, {**opt, 'Turret0Id': nt, 'ReplaceUnitName': None, 'ReplaceUnitId': 0, 'IsDefault': False})
    return {'weapon': nw, 'turret': nt, 'children': list(kids.values()), 'ammo_rows': was, 'option': o}


def build(t, g, ok, rec):
    U, A, W, T, O, M = t['Units'], t['AmmunitionsJson'], t['WeaponsJson'], t['TurretsJson'], t['OptionsJson'], t['ModificationsJson']
    ok(U[NONA_S]['Name'].strip() == '2S9 Nona-S' and U[NONA_SVK]['Name'].strip() == '2S23 Nona-SVK' and U[PLL]['Name'] == 'PLA PLL-05', 'mortar rework units')
    ok([(o['Id'], o['Turret0Id'], o['Order']) for o in rows(t, 'OptionsJson', ModificationId=175)] == [(467, 338, 0), (468, 339, 1)]
       and [(o['Id'], o['Turret0Id'], o['Cost']) for o in rows(t, 'OptionsJson', ModificationId=433)] == [(1559, 365, 0), (1560, 750, 15)]
       and not rows(t, 'ModificationsJson', UnitId=PLL), 'Nona options as in 0.9.13-dev.1, PLL-05 without options')
    ok([r['TurretId'] for r in rows(t, 'TurretUnitsJson', UnitId=PLL)] == [2009460] and [x['WeaponId'] for x in rows(t, 'TurretWeaponsJson', TurretId=2009460)] == [2009459]
       and sorted(r['AmmunitionId'] for r in rows(t, 'WeaponAmmunitionsJson', UnitId=PLL)) == [PLL_HE, PLL_SMK], 'PLL-05 mount and rounds')
    shell = g.add('AmmunitionsJson', A[NONA_BOMB_HE], {'Name': 'Shell 120 3OF49 HE', 'HUDName': '120mm HE shell', 'HUDIcon': A[174]['HUDIcon'],
                                                       'ModelFileName': A[174]['ModelFileName'],
                                                       'AudioPreset': A[174]['AudioPreset'], 'FXPreset': 'AMMUNITION_VFX_PRESET_SHELL_120mm_HE'})
    bomb9 = g.add('AmmunitionsJson', A[NONA_BOMB_HE], {'Name': 'Obus 120 2A51M HE'})
    pll_rap = g.add('AmmunitionsJson', A[PLL_HE], {'Name': 'PLA PLL-05 120 mm RAP', 'HUDName': '120 mm HE-RAP'})
    he_pic = O[1559]['OptionPicture']
    # 2S9 Nona-S: bombs (default) and howitzer rounds on copies of the Nona-SM turret; RAP (Nona-SM) and cluster (Nona-S) keep theirs.
    s_bomb = _loadout(t, g, NONA_S, 339, 293, 'Bombs', [(bomb9, 21), (NONAM_SMK, 9)], O[1559],
                      {'ModificationId': 175, 'Name': 'MainTurret NonaSM Bombs', 'UIName': 'Custom_Option_HE_rounds', 'OptionPicture': he_pic, 'Order': 0, 'Cost': 0})
    g.put('TurretsJson', s_bomb['turret'], {'IsDefault': True})
    s_how = _loadout(t, g, NONA_S, 339, 293, 'Shells', [(shell, 21), (NONAM_SMK, 9)], O[1559],
                     {'ModificationId': 175, 'Name': 'MainTurret NonaSM Howitzer', 'UIName': 'Howitzer rounds', 'OptionPicture': he_pic, 'Order': 1, 'Cost': 40})
    g.put('OptionsJson', 468, {'Order': 2, 'Cost': 20})
    g.put('OptionsJson', 467, {'Order': 3, 'Cost': 30})
    g.put('Units', NONA_S, {'Cost': 60})
    # 2S23 Nona-SVK: howitzer rounds on a copy of the Short turret (and its cupola).
    v_how = _loadout(t, g, NONA_SVK, 365, 292, 'Shells', [(shell, 21), (NONA_SMK, 9)], O[1559],
                     {'ModificationId': 433, 'Name': 'Loadout NonaSVK Howitzer', 'UIName': 'Howitzer rounds', 'OptionPicture': he_pic, 'Order': 2, 'Cost': 40})
    # PLL-05 base price 80 -> 60 (Lateralus 10 Dec 15:5x, thread Lateralus: "lower base price of PLL-05 to 60") -> 70 (20:1x, thread Lateralus4); OriginalCost stays 0.
    ok(U[PLL]['Cost'] == 80 and not U[PLL].get('OriginalCost'), 'PLL-05 base price 80 before')
    g.put('Units', PLL, {'Cost': 70})
    # PLL-05: ammunition slot like the Nona-SVK's; bombs on today's mount. The Arsenal lists the highest Order at the top, so Order follows
    # price: howitzer +40 (2) on top, RAP +20 (1), bombs +0 (0) at the bottom (Lateralus 10 Dec 16:0x "most expensive option at the top").
    mod = g.add('ModificationsJson', M[433], {'UnitId': PLL, 'Name': 'Weapons PLL-05'})
    p_bomb = g.add('OptionsJson', O[1559], {'ModificationId': mod, 'Name': 'Loadout PLL-05 Bombs', 'Turret0Id': 2009460, 'Order': 0, 'Cost': 0, 'IsDefault': False})
    p_how = _loadout(t, g, PLL, 2009460, 2009459, 'Shells', [(shell, 24), (PLL_SMK, 12)], O[1559],
                     {'ModificationId': mod, 'Name': 'Loadout PLL-05 Howitzer', 'UIName': 'Howitzer rounds', 'OptionPicture': he_pic, 'Order': 2, 'Cost': 40})
    p_rap = _loadout(t, g, PLL, 2009460, 2009459, 'RAP', [(pll_rap, 24), (PLL_SMK, 12)], O[1560],
                     {'ModificationId': mod, 'Name': 'Loadout PLL-05 RAP', 'UIName': 'Custom_Option_Extended_range', 'Order': 1, 'Cost': 20})
    ok([(o['UIName'], o['Cost']) for o in sorted(rows(t, 'OptionsJson', ModificationId=175), key=lambda o: o['Order'])]
       == [('Custom_Option_HE_rounds', 0), ('Howitzer rounds', 40), ('Nona-SM', 20), ('Nona-S', 30)] and U[NONA_S]['Cost'] == 60, '2S9 loadouts')
    ok([(o['UIName'], o['Cost']) for o in sorted(rows(t, 'OptionsJson', ModificationId=433), key=lambda o: o['Order'])]
       == [('Custom_Option_HE_rounds', 0), ('Custom_Option_Extended_range', 15), ('Howitzer rounds', 40)], '2S23 loadouts')
    ok([(o['Name'], o['Cost']) for o in sorted(rows(t, 'OptionsJson', ModificationId=mod), key=lambda o: o['Order'])]
       == [('Loadout PLL-05 Bombs', 0), ('Loadout PLL-05 RAP', 20), ('Loadout PLL-05 Howitzer', 40)] and U[PLL]['Cost'] == 70, 'PLL-05 loadouts and base price 70')
    ok(not any(o.get('ReplaceUnitId') for m in (175, 433, mod) for o in rows(t, 'OptionsJson', ModificationId=m)), 'no swap rows')
    rec['mortar_rework_1210'] = {'new_ammo': {'shell': shell, 'nona_s_bomb': bomb9, 'pll_rap': pll_rap}, 'pll_slot': mod, 'pll_bomb_option': p_bomb,
                                 'wa_rows': [x for l in (s_bomb, s_how, v_how, p_how, p_rap) for x in l['ammo_rows']],
                                 'smoke_rows': [l['ammo_rows'][1] for l in (s_bomb, s_how, v_how, p_how, p_rap)],
                                 'loadouts': {'2S9 bombs': s_bomb, '2S9 howitzer': s_how, '2S23 howitzer': v_how, 'PLL-05 howitzer': p_how, 'PLL-05 RAP': p_rap}}
    return rec['mortar_rework_1210']


def finish(t, g, ok, rec):
    A, WA = t['AmmunitionsJson'], t['WeaponAmmunitionsJson']
    r = rec['mortar_rework_1210']; new = r['new_ammo']
    ok(t['Units'][PLL]['Cost'] == 70 and t['Units'][NONA_S]['Cost'] == 60, 'PLL-05 70 and 2S9 60 base price still final')
    done, skipped = [], []
    for i, (name, R, H, V, nR, nH, nV) in RANGE.items():
        i = int(i)
        if i not in A or not A[i]:
            ok(i in (2900016, 2900017), ('mortar row missing', i, name)); skipped.append(i); continue   # ROC rows exist in dev builds only
        a = A[i]
        ok(a['Name'].strip() == name and (a['GroundRange'], a['DispersionHorizontalRadius'], a['DispersionVerticalRadius']) == (R, H, V),
           ('mortar range/dispersion before', i, name, a['GroundRange'], a['DispersionHorizontalRadius'], a['DispersionVerticalRadius']))
        g.put('AmmunitionsJson', i, {'GroundRange': nR, 'DispersionHorizontalRadius': nH, 'DispersionVerticalRadius': nV}); done.append(i)
    b = RANGE[str(NONA_BOMB_HE)] if str(NONA_BOMB_HE) in RANGE else RANGE[NONA_BOMB_HE]
    g.put('AmmunitionsJson', new['nona_s_bomb'], {**BOMB, 'GroundRange': b[4], 'DispersionHorizontalRadius': b[5], 'DispersionVerticalRadius': b[6], 'IgnoreCover': 0.0})
    for i in (NONA_BOMB_HE, PLL_HE): g.put('AmmunitionsJson', i, BOMB)
    for i in (NONA_RAP, NONAM_RAP): g.put('AmmunitionsJson', i, RAP)
    g.put('AmmunitionsJson', new['shell'], SHELL)
    g.put('AmmunitionsJson', new['pll_rap'], PLL_RAP)
    for w in WA.values():
        if w and w['UnitId'] == PLL and w['WeaponId'] == 2009459: g.put('WeaponAmmunitionsJson', w['Id'], {'Quantity': {PLL_HE: 24, PLL_SMK: 12}[w['AmmunitionId']]})
    for k, l in r['loadouts'].items():
        want = {'2S9 bombs': [21, 9], '2S9 howitzer': [21, 9], '2S23 howitzer': [21, 9], 'PLL-05 howitzer': [24, 12], 'PLL-05 RAP': [24, 12]}[k]
        ok([WA[x]['Quantity'] for x in l['ammo_rows']] == want, ('loadout counts', k))
    ok(all(A[i]['Damage'] == 7.5 for i in (NONA_BOMB_HE, PLL_HE, new['nona_s_bomb'])) and A[new['shell']]['Damage'] == 10.5 and A[new['shell']]['GroundRange'] == 1375 and A[new['shell']]['TrajectoryType'] == 20 and A[new['shell']]['FXPreset'] == A[236]['FXPreset'] and A[new['shell']]['AudioPreset'] == A[236]['AudioPreset']
       and A[NONA_RAP]['GroundRange'] == 1600 and A[NONA_RAP]['TrajectoryType'] == A[NONAM_RAP]['TrajectoryType'] == A[new['pll_rap']]['TrajectoryType'] == 20
       and all(A[i]['MinimalRange'] == 200.0 for i in (NONA_RAP, NONAM_RAP, new['pll_rap'], new['shell']))
       and all(A[i]['MuzzleVelocity'] == 405.0 for i in (NONA_RAP, NONAM_RAP, new['pll_rap'], new['shell'])) and A[new['pll_rap']]['GroundRange'] == 1600 and A[2021523]['GroundRange'] == 1425
       and [A[PLL_HE][k] for k in ('GroundRange', 'DispersionHorizontalRadius', 'DispersionVerticalRadius')] == [A[NONA_BOMB_HE][k] for k in ('GroundRange', 'DispersionHorizontalRadius', 'DispersionVerticalRadius')]
       and [A[PLL_SMK][k] for k in ('GroundRange', 'DispersionHorizontalRadius', 'DispersionVerticalRadius')] == [A[NONA_SMK][k] for k in ('GroundRange', 'DispersionHorizontalRadius', 'DispersionVerticalRadius')], 'mortar rework values')
    r['ranges_set'] = len(done); r['roc_rows_absent'] = skipped
    return {'ranges_set': len(done), 'roc_rows_absent': skipped, 'new_ammo': new}
