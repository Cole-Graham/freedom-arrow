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
NAME, HUD, PARENT, PHUD = 'ROC Cheetah 105', 'Cheetah 105', 24, 'Stryker MGS'
ARMOR = {'KinArmorFront': 150, 'HeatArmorFront': 400, 'KinArmorSides': 80, 'HeatArmorSides': 80}
COPIES = ('UnitAbilitiesJson', 'SensorUnitsJson', 'TurretUnitsJson', 'WeaponAmmunitionsJson')


def apply(t, g, ok, rec):
    U = t['Units']

    def rows(tab, **kw):
        return sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])

    p, spec = U[PARENT], rec['roc']['spec']
    ok(p['HUDName'].strip() == PHUD and p.get('ContentMembership', -1) == -1 and p['DisplayInArmory'] and p['Type'] != 2
       and not any(u and NAME in (u.get('Name'), u.get('HUDName')) for u in U.values()), (NAME, 'parent', PARENT, p['HUDName'], 'name free'))
    d = dict(p)
    d.update({'Name': NAME, 'HUDName': HUD, 'OriginalCost': 0, 'Description': None, 'OriginalName': None, 'DisplayInArmory': True, 'CountryId': 2})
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
    rec['roc']['cards'][NAME] = {'armor': {'row': base, 'was': was, 'now': ARMOR, 'kit_removed': gone[0]['UIName'], 'options_left': [left['UIName']]}, 'weapons': guns, 'station_removed': [o['UIName'] for o in wo],
                                 'unit': uid, 'hud': HUD, 'parent': f'{PHUD} ({PARENT})', 'cost': U[uid]['Cost'], 'cards': n, 'options': nopt, 'men': 0}
    return rec['roc']['cards'][NAME]
