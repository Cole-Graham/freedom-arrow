"""Cheetah 105 (Tim Gery 9 Dec 2026, #roc: "Add a Cheetah 105 wheeled combat vehicle to the ROC specialization, based on the Stryker MGS").
A card in the ROC spec that copies the Stryker MGS (unit 24) the same way roc.py CARDS copies its parents: own armour and mobility rows, the
MGS's abilities, sensors, turrets, rounds and options (none swap to a US unit), the MGS price and card count, and the MGS model and paint
(skin donor 24) until a Cheetah model exists. Not in roc.py CARDS: a new card there takes an ID that later ROC rows pin (Frogmen Fire Support
5073). Runs last inside g.scope('roc'), so no earlier ROC ID moves.
Armour (Tim Gery 9 Dec 03:3x #roc): "Change the frontal armor of the Cheetah 105 to KE150/CE400, and the side armor to KE80/CE80" (CE = HEAT).
The copied armour options point at the Cheetah's own armour rows (not the MGS's 70/71/301), and the default row takes these values. The SRAT2
ERA option (FA's MGS has no APS option) is removed (Tim Gery 9 Dec 03:3x #roc: "Remove the Stryker modification kit from the Cheetah 105"),
as roc.py ARMOR_OFF: the standard armour stays the only (default) choice.
Weapon station (Tim Gery 9 Dec 03:4x #roc: "Remove the Weapon station options from the Cheetah 105"): the MGS weapon-package slot (M2 +0 /
Mk19 +5) goes, with the Mk19 turrets (903 main, 904 swivel) and the Mk19 rounds. The Cheetah keeps the default M2 fit as fixed equipment: main
turret 30 (M68A2 105 mm + M240 coax) and swivel 108 (M2 Browning), the setup of a vanilla unit without a weapon slot."""
MK19_TURRETS = {903, 904}
# Tim Gery 9 Dec 03:5x (#roc): "The M68A2 on the Cheetah 105 has been renamed the XT112 and converted to manual loading, with a reload time of
# 4-5 seconds". The Cheetah gets its own copy of the M68A2 (weapon 24 is shared with the Stryker MGS): HUDName 'XT112', AutoLoaded False,
# MagazineReloadTime 4-5 s (MGS 6-7 s). Its turret 30 and M2 swivel 108 are copied too (as roc.py M41D_FCS), so the MGS keeps the M68A2.
GUN = {'old': 'M68A2 105mm', 'Name': 'ROC MainGun 105 Cheetah XT112', 'HUDName': 'XT112 105mm', 'AutoLoaded': False,
       'MagazineReloadTimeMin': 4.0, 'MagazineReloadTimeMax': 5.0}
# Tim Gery 9 Dec 04:0x (#roc): "The M900A1 round for the Cheetah 105 has been renamed the XT112 105mm APFSDS; its armor-piercing capability is
# now 400mm at close range and 350mm at long range". Own copy of the MGS M900A1 round (shared with the Stryker MGS).
# Tim Gery 9 Dec 04:1x (#roc): "The M900A1 round for the Cheetah 105 has been renamed the TC113 105mm APFSDS" (was 'XT112 105mm APFSDS').
APFSDS = {'old': 'M900A1 APFSDS', 'Name': 'ROC Round 105 Cheetah TC113 APFSDS', 'HUDName': 'TC113 APFSDS',
          # Tim Gery 10 Dec 02:2x (#roc): "Adjust the penetration values for the TC113 105mm APFSDS to 450mm at close range and 400mm at long range" (was 400 / 350).
          # Tim Gery 11 Dec 03:5x (#roc): "The penetration of the TC113 APFSDS ammunition for the Cheetah 105 has been changed to 375mm (long
          # range) and 425mm (short range)" (was 450 / 400).
          'PenetrationAtMinRange': 425.0, 'PenetrationAtGroundRange': 375.0}
# Tim Gery 9 Dec 04:2x (#roc): "Added TC113 105mm Canister / Range: 800 meters / Capable of engaging infantry and vehicles / Armor penetration:
# 30mm / Damage: 16 / Resupply time: Same as M393A1 HESH / Resupply weight: Same as M393A1 HESH. Replace the M393A1 HESH on the Cheetah 105".
# Own copy of the HESH round (shared with the Stryker MGS): GroundRange 400 raw = 800 m on the card (card metres = raw x 2), penetration 30
# close and long, Damage 16, ArmorTargeted 1 = kinetic armour (a canister is not a shaped or squash-head charge; HESH is 2 = HEAT). TargetType
# 39 (ground, infantry, vehicle, ship), ResupplyTime, SupplyCost, quantity, blast radius, stress and trajectory stay the HESH's.
CANISTER = {'old': 'M393A1 HESH', 'Name': 'ROC Round 105 Cheetah TC113 Canister', 'HUDName': 'TC113 Canister',
            # Tim Gery 11 Dec 03:1x (#roc): "Increase the penetration of TC113 canister ammunition to 50mm" (was 30 close and long).
            # Tim Gery 11 Dec 03:5x: "damage of the TC113 Canister ... changed to 14" (was 16); 20 Dec 04:04 (#roc): "Reduce the ammunition damage of
            # the TC113 Canister to 12". Osama 30 Dec 2026 03:2x (Virgil V445): "ROC TC113 should be 10 damage", then "actually 11 damage is fine";
            # 21:13 "canister shot back to 12 damage" (Virgil V575). 21:14: the gun carries the calibre ("XT112 105mm"), its rounds do not, so that "TC113 Canister" shows whole on the card
            'PenetrationAtMinRange': 50.0, 'PenetrationAtGroundRange': 50.0, 'Damage': 12.0, 'ArmorTargeted': 1,
            # Tim Gery 9 Dec 04:2x (#roc): "Changed TC113 105mm Canister to Kinetic Armor-Piercing; removed 'Blast and Spread.'": no blast area
            # (HESH 10/10 raw = 20 m on the card). Dispersion stays 1.8 / 1.5, the gun's normal aim spread, the same as the APFSDS.
            # Tim Gery 10 Dec 02:2x (#roc): "Equip the TC113 105mm Canister 3m with a proximity fuze. Change the blast radius to 25m. Update the
            # ammunition visual effects to resemble those of the A222 Bereg 130mm AA round. Change the ammunition icon to that of the M830A1. Set the
            # effective range to 1000m." Card metres = raw x 2 for all three distances: fuse RadioFuseDistance 1.5 raw (3 m), blast HealthAOERadius and
            # StressAOERadius 12.5 raw (25 m; the HESH it replaced had both at 10), range GroundRange 500 raw (1,000 m, replaces the 800 m above).
            # A fuse hit does damage x clamp01(1 - distance / HealthAOERadius) (ShellHitSystem, docs in spaag_fuse_test_1209.py). FXPreset of the
            # Bereg 130mm AA round 65; HUDIcon of the M830A1 HEAT (ammo 2). Projectile model and sound stay.
            'HealthAOERadius': 12.5, 'StressAOERadius': 12.5, 'RadioFuseDistance': 1.5, 'GroundRange': 500.0,
            'FXPreset': 'AMMUNITION_VFX_PRESET_SHELL_130mm_AA', 'HUDIcon': 'AMMO_US_TANK_120_HEAT'}
NAME, HUD, PARENT, PHUD = 'ROC Cheetah 105', 'Cheetah 105', 24, 'Stryker MGS'
ARMOR = {'KinArmorFront': 150, 'HeatArmorFront': 400, 'KinArmorSides': 80, 'HeatArmorSides': 80}
COPIES = ('UnitAbilitiesJson', 'SensorUnitsJson', 'TurretUnitsJson', 'WeaponAmmunitionsJson')

# Tim Gery 9 Dec 04:3x (#roc): "The ammunition loadout for the Cheetah 105 has been changed to: 16 rounds of TC113 105mm APFSDS / 17 rounds of
# TC113 105mm Canister" (was 6 / 12). Card rounds = Quantity x HUDMultiplier; the quantity is set from the card number.
CARD_ROUNDS = {'TC113 APFSDS': 16, 'TC113 Canister': 17}

def apply(t, g, ok, rec):
    U = t['Units']

    def rows(tab, **kw):
        return sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])

    p, spec = U[PARENT], rec['roc']['spec']
    ok(p['HUDName'].strip() == PHUD and p.get('ContentMembership', -1) == -1 and p['DisplayInArmory'] and p['Type'] != 2
       and not any(u and NAME in (u.get('Name'), u.get('HUDName')) for u in U.values()), (NAME, 'parent', PARENT, p['HUDName'], 'name free'))
    d = dict(p)
    d.update({'Name': NAME, 'HUDName': HUD, 'OriginalCost': 0, 'Description': None, 'OriginalName': None, 'DisplayInArmory': True, 'CountryId': 2,
              # Shawn1989 10 Dec 02:5x (#roc): "create units icon and unit cards for it": white silhouette from its own battle model
              # (work/roc-20261125/icons/roc_icons.py cheetah105) and card art on the ROC hangar plate (tools/roc/models/pipeline/cards, FIXED camera).
              'ThumbnailFileName': 'FA_PLA_VEH_ROC_CHEETAH105', 'PortraitFileName': 'FA_ROC_VEH_CHEETAH105-Portrait'})
    uid = g.add('Units', d)
    own = {}   # parent armour row -> the Cheetah's copy
    for tab, field, target in (('UnitArmorsJson', 'ArmorId', 'ArmorsJson'), ('UnitPropulsionsJson', 'MobilityId', 'MobilityJson')):
        for r in rows(tab, UnitId=PARENT):
            new = g.add(target, t[target][r[field]], {'Name': f'{t[target][r[field]]["Name"]} {NAME}'})
            if field == 'ArmorId': own[r[field]] = new
            g.add(tab, r, {'UnitId': uid, field: new})
    for tab in COPIES:
        for r in rows(tab, UnitId=PARENT): g.add(tab, r, {'UnitId': uid})
    nopt = 0
    for m in rows('ModificationsJson', UnitId=PARENT):
        keep = [o for o in rows('OptionsJson', ModificationId=m['Id'])]
        ok(not any(o.get('ReplaceUnitId') for o in keep), (NAME, 'MGS option swaps to a US unit', [o['Id'] for o in keep if o.get('ReplaceUnitId')]))
        nm = g.add('ModificationsJson', m, {'UnitId': uid})
        for o in keep:
            ok(not o.get('ArmorId') or o['ArmorId'] in own, (NAME, 'option armour row not on the MGS', o['Id'], o.get('ArmorId')))
            g.add('OptionsJson', o, {'ModificationId': nm, **({'ArmorId': own[o['ArmorId']]} if o.get('ArmorId') else {})}); nopt += 1
    n = max([r['MaxAvailabilityXp0'] for r in rows('SpecializationAvailabilitiesJson', UnitId=PARENT)] or [4])
    sa = rows('SpecializationAvailabilitiesJson', SpecializationId=spec)[0]
    g.add('SpecializationAvailabilitiesJson', sa, {'UnitId': uid, 'SpecializationId': spec, 'MaxAvailabilityXp0': n,
          'MaxAvailabilityXp1': 0, 'MaxAvailabilityXp2': 0, 'MaxAvailabilityXp3': 0})
    for tab in COPIES + ('UnitArmorsJson', 'UnitPropulsionsJson'):
        ok(len(rows(tab, UnitId=uid)) == len(rows(tab, UnitId=PARENT)), (NAME, tab, 'copied'))
    ok(U[uid]['Cost'] == p['Cost'] and U[uid]['CategoryType'] == p['CategoryType'] and len(rows('SpecializationAvailabilitiesJson', UnitId=uid)) == 1,
       (NAME, 'MGS price and tab, one ROC card row', U[uid]['Cost'], U[uid]['CategoryType']))
    A = t['ArmorsJson']
    arm = {o['UIName']: o['ArmorId'] for m in rows('ModificationsJson', UnitId=uid) for o in rows('OptionsJson', ModificationId=m['Id']) if o.get('ArmorId')}
    ok('Custom_Option_Default' in arm and set(arm) <= {'Custom_Option_Default', 'Custom_Option_SRAT2_ERA', 'Custom_Option_SRAT2_APS'}
       and set(arm.values()) <= set(own.values()), (NAME, 'armour options on own rows', arm, own))
    base = arm['Custom_Option_Default']; was = {k: A[base][k] for k in ARMOR}
    g.put('ArmorsJson', base, ARMOR)
    ok({k: A[base][k] for k in ARMOR} == ARMOR and all(A[o][k] == A[n][k] for o, n in own.items() if n != base for k in ARMOR), (NAME, 'default armour readback, kits = MGS'))
    (slot,) = [m for m in rows('ModificationsJson', UnitId=uid) if m['UIName'] == 'Custom_Slot_Armor']
    os_ = rows('OptionsJson', ModificationId=slot['Id']); gone = [o for o in os_ if o['UIName'] == 'Custom_Option_SRAT2_ERA']
    ok(len(gone) == 1 and len(os_) == 2, (NAME, 'armour options', [o['UIName'] for o in os_]))
    g.remove('OptionsJson', gone[0]['Id'])
    (left,) = rows('OptionsJson', ModificationId=slot['Id']); g.put('OptionsJson', left['Id'], {'IsDefault': True})
    ok(left['ArmorId'] == base and left['IsDefault'], (NAME, 'standard armour is the only armour option'))
    nopt -= 1
    W = t['WeaponsJson']
    (ws,) = [m for m in rows('ModificationsJson', UnitId=uid) if m['UIName'] == 'Custom_Slot_Weapon_package']
    wo = rows('OptionsJson', ModificationId=ws['Id'])
    ok(sorted((o['UIName'], o['Turret0Id']) for o in wo) == [('Custom_Option_M2_HMG', 30), ('Custom_Option_Mk19_AGL', 903)], (NAME, 'weapon station options', [(o['UIName'], o['Turret0Id']) for o in wo]))
    for o in wo: g.remove('OptionsJson', o['Id'])
    g.remove('ModificationsJson', ws['Id']); nopt -= len(wo)
    for r in rows('TurretUnitsJson', UnitId=uid):
        if r['TurretId'] in MK19_TURRETS: g.remove('TurretUnitsJson', r['Id'])
    for r in rows('WeaponAmmunitionsJson', UnitId=uid):
        if W[r['WeaponId']]['HUDName'].strip() == 'Mk19 AGL': g.remove('WeaponAmmunitionsJson', r['Id'])
    guns = sorted(W[r['WeaponId']]['HUDName'].strip() for r in rows('WeaponAmmunitionsJson', UnitId=uid))
    ok(sorted(r['TurretId'] for r in rows('TurretUnitsJson', UnitId=uid)) == [30, 108] and not rows('ModificationsJson', UnitId=uid, UIName='Custom_Slot_Weapon_package')
       and 'Mk19 AGL' not in guns and {'M2 Browning', 'M240', 'M68A2 105mm'} <= set(guns), (NAME, 'fixed M2 fit, no station slot', guns))
    T = t['TurretsJson']
    (gw,) = [x['WeaponId'] for x in rows('TurretWeaponsJson', TurretId=30) if W[x['WeaponId']]['HUDName'].strip() == GUN['old']]
    ok(W[gw]['AutoLoaded'] is True and W[gw]['MagazineSize'] == 1 and T[108]['ParentTurretId'] == 30, (NAME, 'MGS M68A2 autoloaded, 1 round, swivel 108 on turret 30', gw))
    nw = g.add('WeaponsJson', W[gw], {k: v for k, v in GUN.items() if k != 'old'})
    nt = g.add('TurretsJson', T[30], {'Name': T[30]['Name'] + ' Cheetah'})
    for x in rows('TurretWeaponsJson', TurretId=30): g.add('TurretWeaponsJson', x, {'TurretId': nt, 'WeaponId': nw if x['WeaponId'] == gw else x['WeaponId']})
    nk = g.add('TurretsJson', T[108], {'Name': T[108]['Name'] + ' Cheetah', 'ParentTurretId': nt})
    for x in rows('TurretWeaponsJson', TurretId=108): g.add('TurretWeaponsJson', x, {'TurretId': nk})
    for r in rows('TurretUnitsJson', UnitId=uid): g.put('TurretUnitsJson', r['Id'], {'TurretId': {30: nt, 108: nk}[r['TurretId']]})
    for r in rows('WeaponAmmunitionsJson', UnitId=uid, WeaponId=gw): g.put('WeaponAmmunitionsJson', r['Id'], {'WeaponId': nw})
    guns = sorted(W[r['WeaponId']]['HUDName'].strip() for r in rows('WeaponAmmunitionsJson', UnitId=uid))
    ok(sorted(r['TurretId'] for r in rows('TurretUnitsJson', UnitId=uid)) == sorted([nt, nk]) and T[nk]['ParentTurretId'] == nt
       and T[nt]['ModelFileName'] == T[30]['ModelFileName'] and not rows('WeaponAmmunitionsJson', UnitId=uid, WeaponId=gw)
       and all(W[nw][k] == v for k, v in GUN.items() if k != 'old') and W[gw]['HUDName'].strip() == GUN['old'] and W[gw]['AutoLoaded'] is True
       and (W[gw]['MagazineReloadTimeMin'], W[gw]['MagazineReloadTimeMax']) == (6.0, 7.0) and guns.count('XT112 105mm') == 2 and GUN['old'] not in guns,
       (NAME, 'XT112 readback, MGS M68A2 unchanged', guns))
    AM = t['AmmunitionsJson']
    (ap,) = [r for r in rows('WeaponAmmunitionsJson', UnitId=uid, WeaponId=nw) if AM[r['AmmunitionId']]['HUDName'].strip() == APFSDS['old']]
    oa = ap['AmmunitionId']; was_pen = (AM[oa]['PenetrationAtMinRange'], AM[oa]['PenetrationAtGroundRange'])
    na = g.add('AmmunitionsJson', AM[oa], {k: v for k, v in APFSDS.items() if k != 'old'})
    g.put('WeaponAmmunitionsJson', ap['Id'], {'AmmunitionId': na})
    ok(all(AM[na][k] == v for k, v in APFSDS.items() if k != 'old') and AM[oa]['HUDName'].strip() == APFSDS['old']
       and (AM[oa]['PenetrationAtMinRange'], AM[oa]['PenetrationAtGroundRange']) == was_pen
       and not any(r['AmmunitionId'] == oa for r in rows('WeaponAmmunitionsJson', UnitId=uid)), (NAME, 'XT112 APFSDS readback, MGS M900A1 unchanged', was_pen))
    (he,) = [r for r in rows('WeaponAmmunitionsJson', UnitId=uid, WeaponId=nw) if AM[r['AmmunitionId']]['HUDName'].strip() == CANISTER['old']]
    oh = he['AmmunitionId']; keep = ('TargetType', 'ResupplyTime', 'SupplyCost'); was_he = {k: AM[oh][k] for k in keep + tuple(CANISTER) if k in AM[oh]}
    ok(AM[oh]['TargetType'] == 39 and AM[oh]['ArmorTargeted'] == 2, (NAME, 'MGS HESH targets ground/infantry/vehicle/ship, HEAT armour', was_he))
    nh = g.add('AmmunitionsJson', AM[oh], {k: v for k, v in CANISTER.items() if k != 'old'})
    g.put('WeaponAmmunitionsJson', he['Id'], {'AmmunitionId': nh})
    ok(all(AM[nh][k] == v for k, v in CANISTER.items() if k != 'old') and all(AM[nh][k] == AM[oh][k] for k in keep) and AM[oh]['HUDName'].strip() == CANISTER['old']
       and {k: AM[oh][k] for k in was_he} == was_he and not any(r['AmmunitionId'] == oh for r in rows('WeaponAmmunitionsJson', UnitId=uid)),
       (NAME, 'TC113 Canister readback, HESH unchanged'))
    card_rounds = {}
    for r in rows('WeaponAmmunitionsJson', UnitId=uid, WeaponId=nw):
        a = AM[r['AmmunitionId']]; hud = a['HUDName'].strip(); m = a.get('HUDMultiplier') or 1
        if hud in CARD_ROUNDS:
            ok(CARD_ROUNDS[hud] % m == 0, (NAME, hud, 'card rounds not a multiple of HUDMultiplier', m))
            g.put('WeaponAmmunitionsJson', r['Id'], {'Quantity': CARD_ROUNDS[hud] // m})
        card_rounds[hud] = t['WeaponAmmunitionsJson'][r['Id']]['Quantity'] * m
    ok(card_rounds == CARD_ROUNDS, (NAME, 'card rounds', card_rounds))
    rec['roc']['cards'][NAME] = {'card_rounds': card_rounds, 'canister': {'ammo': nh, 'rounds': he['Quantity'], 'was': was_he, **{k: v for k, v in CANISTER.items() if k != 'old'}}, 'apfsds': {'ammo': na, 'was': was_pen, **{k: v for k, v in APFSDS.items() if k != 'old'}}, 'gun': {'weapon': nw, 'turret': nt, 'swivel': nk, **{k: v for k, v in GUN.items() if k != 'old'}},'armor': {'row': base, 'was': was, 'now': ARMOR, 'kit_removed': gone[0]['UIName'], 'options_left': [left['UIName']]}, 'weapons': guns, 'station_removed': [o['UIName'] for o in wo],
                                 'unit': uid, 'hud': HUD, 'parent': f'{PHUD} ({PARENT})', 'cost': U[uid]['Cost'], 'cards': n, 'options': nopt, 'men': 0}
    return rec['roc']['cards'][NAME]
