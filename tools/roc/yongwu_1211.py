"""Yongwu Project: M60A3 TTS upgrade with the Cheetah 105 turret (Tim Gery 11 Dec 2026 04:29 #roc: "Introduce a new upgrade package for the
Republic of China's existing M60A3 tanks, designated as the "Yongwu Project" ... Retain the existing M60A3 hull, but replace the turret and main
gun with those from the Cheetah 105 (including its main gun and machine gun)"; Tim Gery 11 Dec 07:2x #roc: "Option price +30 / Ammo counts:total 63
21xTC113 APFSDS 42xTC113 canister / Front armor:500KE 500CE / Autoloader:no / Optics and speed keep the M60A3's : yes").
A second option in the M60A3 TTS turret slot (Custom_Slot_Unit_variant, beside the default "M60A1" +10), like the CM-11 "ERA" option: no unit
swap. The M60 stand-in (US_M60) already has the main gun, coax and cupola points, so the option picks a copy of the M60A3 main turret that carries
the Cheetah 105's manual XT112 105 mm (4-5 s, no autoloader) and the M240 coax, and a copy of the cupola with the Cheetah's M2 in place of the M85.
Option Cost = default + 30, so the card costs 30 more than the M60A3 TTS. Armour = a copy of the default option's armour with front 500 KE /
700 HEAT (07:4x; first 500 / 500). Optics, mobility, engine and smoke slots stay the M60A3's. Card name "Yongwu" (ReplaceUnitName). The visible model is the Yongwu
variant in tools/roc/models/roc-models.json (option name below). Runs after every other ROC row."""
CARD, CHEETAH = 'ROC M60A3 TTS', 'ROC Cheetah 105'
NAME, HUD, PLUS = 'ROC M60A3 Yongwu', 'Yongwu', 30
ROUNDS = {'TC113 105mm APFSDS': 21, 'TC113 105mm Canister': 42}
# Tim Gery 11 Dec 07:4x #roc: "Change the front armor to 500 KE / 700 HEAT" (was 500 / 500).
ARMOR = {'KinArmorFront': 500, 'HeatArmorFront': 700}
M85, M2 = 83, 18


def apply(t, g, ok, rec):
    U, W, T, A, O = t['Units'], t['WeaponsJson'], t['TurretsJson'], t['AmmunitionsJson'], t['OptionsJson']

    def rows(tab, **kw):
        return sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])

    (uid,) = [i for i, u in U.items() if u and u.get('Name') == CARD]
    (cid,) = [i for i, u in U.items() if u and u.get('Name') == CHEETAH]
    xt = rec['roc']['cards'][CHEETAH]['gun']['weapon']
    (slot,) = rows('ModificationsJson', UnitId=uid, UIName='Custom_Slot_Unit_variant')
    (dflt,) = rows('OptionsJson', ModificationId=slot['Id'])
    mt = dflt['Turret0Id']
    (cup,) = [T[r['TurretId']] for r in rows('TurretUnitsJson', UnitId=uid) if T[r['TurretId']].get('ParentTurretId') == mt]
    ok(U[uid]['ModelFileName'] == 'US_M60' and dflt['UIName'] == 'M60A1' and dflt['IsDefault'] and not any(o.get('Name') == NAME for o in O.values() if o)
       and W[xt]['HUDName'].strip() == 'XT112' and not W[xt]['AutoLoaded'] and W[M2]['HUDName'].strip() == 'M2 Browning'
       and sorted(x['WeaponId'] for x in rows('TurretWeaponsJson', TurretId=cup['Id'])) == [M85], (NAME, 'M60A3 TTS turret slot, M85 cupola, manual XT112'))
    # turrets: copies of the M60A3 main turret (stand-in model kept) and cupola; XT112 in place of the 105 mm, M2 in place of the M85
    gun = [x['WeaponId'] for x in rows('TurretWeaponsJson', TurretId=mt) if W[x['WeaponId']]['HUDName'].strip() != 'M240']
    ok(len(gun) == 1, (NAME, 'one main gun on the M60A3 turret', gun))
    nt = g.add('TurretsJson', T[mt], {'Name': 'MainTurret M60A3 Yongwu', 'IsDefault': False})
    for x in rows('TurretWeaponsJson', TurretId=mt): g.add('TurretWeaponsJson', x, {'TurretId': nt, 'WeaponId': xt if x['WeaponId'] == gun[0] else x['WeaponId']})
    nk = g.add('TurretsJson', cup, {'Name': 'CupolaTurret M60A3 Yongwu', 'ParentTurretId': nt})
    for x in rows('TurretWeaponsJson', TurretId=cup['Id']): g.add('TurretWeaponsJson', x, {'TurretId': nk, 'WeaponId': M2})
    for r in rows('TurretUnitsJson', UnitId=uid): g.add('TurretUnitsJson', r, {'TurretId': {mt: nt, cup['Id']: nk}[r['TurretId']]})
    # rounds: XT112 21 APFSDS + 42 canister (card rounds = Quantity x HUDMultiplier); the Cheetah's M2 belt; the M60A3's M240 row already exists
    byname = {A[r['AmmunitionId']]['HUDName'].strip(): r['AmmunitionId'] for r in rows('WeaponAmmunitionsJson', UnitId=cid, WeaponId=xt)}
    for order, (hud, n) in enumerate(ROUNDS.items()):
        a = byname[hud]; m = A[a].get('HUDMultiplier') or 1
        ok(n % m == 0, (NAME, hud, 'HUDMultiplier', m))
        g.add('WeaponAmmunitionsJson', {'UnitId': uid, 'WeaponId': xt, 'AmmunitionId': a, 'Quantity': n // m, 'Order': order})
    ok(not rows('WeaponAmmunitionsJson', UnitId=uid, WeaponId=M2), (NAME, 'no M2 belt on the M60A3 yet'))
    for r in rows('WeaponAmmunitionsJson', UnitId=cid, WeaponId=M2): g.add('WeaponAmmunitionsJson', r, {'UnitId': uid})
    # armour: the default option's armour with the Yongwu front, linked to the card like the CM-11 ERA armour
    arm = g.add('ArmorsJson', t['ArmorsJson'][dflt['ArmorId']], {'Name': 'Armor ROC M60A3 Yongwu', 'IsDefault': False, **ARMOR})
    g.add('UnitArmorsJson', rows('UnitArmorsJson', UnitId=uid)[0], {'UnitId': uid, 'ArmorId': arm})
    oid = g.add('OptionsJson', dflt, {'Name': NAME, 'UIName': HUD, 'Order': dflt['Order'] + 1, 'Cost': dflt['Cost'] + PLUS, 'IsDefault': False,
                                      'ArmorId': arm, 'Turret0Id': nt, 'ReplaceUnitName': HUD})
    # readback
    TW = lambda tid: sorted(W[x['WeaponId']]['HUDName'].strip() for x in rows('TurretWeaponsJson', TurretId=tid))
    main = {A[r['AmmunitionId']]['HUDName'].strip(): r['Quantity'] * (A[r['AmmunitionId']].get('HUDMultiplier') or 1) for r in rows('WeaponAmmunitionsJson', UnitId=uid, WeaponId=xt)}
    a = t['ArmorsJson'][arm]; o = O[oid]
    opts = [(x['UIName'], x['Cost'], bool(x['IsDefault'])) for x in sorted(rows('OptionsJson', ModificationId=slot['Id']), key=lambda x: x['Order'])]
    ok(TW(nt) == ['M240', 'XT112'] and TW(nk) == ['M2 Browning'] and TW(mt) != TW(nt) and T[nk]['ParentTurretId'] == nt and not T[nt]['IsDefault']
       and T[nt]['ModelFileName'] == T[mt]['ModelFileName'] and main == ROUNDS and sum(main.values()) == 63
       and all(a[k] == v for k, v in ARMOR.items()) and all(a[k] == t['ArmorsJson'][dflt['ArmorId']][k] for k in a if k not in (*ARMOR, 'Id', 'Name', 'IsDefault'))
       and opts == [('M60A1', dflt['Cost'], True), (HUD, dflt['Cost'] + PLUS, False)] and o['ReplaceUnitId'] == 0 and not o.get('MobilityId')
       and not o.get('MainSensorId') and sorted(r['TurretId'] for r in rows('TurretUnitsJson', UnitId=uid)) == sorted([mt, cup['Id'], nt, nk])
       and [(r['AmmunitionId'], r['Quantity']) for r in rows('WeaponAmmunitionsJson', UnitId=uid, WeaponId=M2)]
       == [(r['AmmunitionId'], r['Quantity']) for r in rows('WeaponAmmunitionsJson', UnitId=cid, WeaponId=M2)],
       (NAME, 'readback', TW(nt), TW(nk), main, opts))
    out = {'option': oid, 'cost': o['Cost'], 'card': U[uid]['Cost'] + o['Cost'], 'turret': nt, 'cupola': nk, 'armor': arm,
           'guns': TW(nt) + TW(nk), 'rounds': main, 'front': {k: a[k] for k in ARMOR}}
    rec['roc']['yongwu_1211'] = out
    return out
