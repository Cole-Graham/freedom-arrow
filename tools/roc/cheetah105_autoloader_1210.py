"""Cheetah 105 "Experimental Autoloader" option (Tim Gery 10 Dec 2026 #roc: "Give the Cheetah 105 an upgrade option: replace the main gun with an
autoloader featuring a 3-second reload time (cost: 20 points). It is called the "Experimental Autoloader."").
A weapon slot like the Stryker MGS's own (vanilla modification 544: Type 3, Custom_Slot_Weapon_package, Order 0, options pick the main turret by
Turret0Id; the swivel follows its ParentTurretId). Default option = the Cheetah's turret with the manual XT112 (4-5 s); the +20 option = a copy of
that turret with a copy of the XT112: AutoLoaded True, MagazineReloadTime 3-3 s. Its M2 swivel is copied onto the new turret. The new gun gets the
same rounds and counts as the manual XT112. Turret model, coax M240, HUDName and every other gun value stay. Runs after every other ROC row."""
NAME = 'ROC Cheetah 105'
GUN = {'Name': 'ROC MainGun 105 Cheetah XT112 Experimental Autoloader', 'AutoLoaded': True, 'MagazineReloadTimeMin': 3.0, 'MagazineReloadTimeMax': 3.0}
SLOT = {'Name': 'Weapons ROC Cheetah 105', 'Type': 3, 'UIName': 'Custom_Slot_Weapon_package', 'ThumbnailFileName': None, 'Order': 0}
MANUAL = {'Name': 'MainTurret ROC Cheetah 105 XT112 manual', 'UIName': 'Manual Loading', 'Order': 0, 'Cost': 0, 'IsDefault': True}
# Tim Gery 11 Dec 04:0x (#roc): "Change the cost of the experimental autoloader for the Cheetah 105 to 40 points" (was 20).
AUTO = {'Name': 'MainTurret ROC Cheetah 105 XT112 autoloader', 'UIName': 'Experimental Autoloader', 'Order': 1, 'Cost': 40, 'IsDefault': False}
PICTURE = 'M68A1_M60'   # vanilla option picture of a 105 mm tank gun


def apply(t, g, ok, rec):
    c = rec['roc']['cards'][NAME]
    uid, nw, nt, nk = c['unit'], c['gun']['weapon'], c['gun']['turret'], c['gun']['swivel']
    W, T, O = t['WeaponsJson'], t['TurretsJson'], t['OptionsJson']

    def rows(tab, **kw):
        return sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])

    ok(t['Units'][uid]['Name'] == NAME and not rows('ModificationsJson', UnitId=uid, UIName=SLOT['UIName'])
       and W[nw]['AutoLoaded'] is False and (W[nw]['MagazineReloadTimeMin'], W[nw]['MagazineReloadTimeMax']) == (4.0, 5.0) and W[nw]['MagazineSize'] == 1
       and T[nt]['IsDefault'] and T[nk]['ParentTurretId'] == nt and sorted(r['TurretId'] for r in rows('TurretUnitsJson', UnitId=uid)) == sorted([nt, nk]),
       (NAME, 'manual XT112 4-5 s on its own turret, no weapon slot yet'))
    template = O[rows('OptionsJson', ModificationId=rows('ModificationsJson', UnitId=uid)[0]['Id'])[0]['Id']]
    # Number fields get 0 and text fields None (check_field_types: options.json int fields may not be None; dev.2 build 501 failed on 28110-28113).
    blank = {k: (None if k in ('ConcatenateWithUnitName', 'ReplaceUnitName', 'ThumbnailOverride', 'PortraitOverride', 'AudioPresetOverride') else 0)
             for k in template if k.startswith('Turret') or k.startswith('Ability') or k in ('ArmorId', 'MobilityId', 'MainSensorId',
             'ExtraSensorId', 'ConcatenateWithUnitName', 'ReplaceUnitName', 'ReplaceUnitId', 'ThumbnailOverride', 'PortraitOverride', 'AudioPresetOverride')}
    blank.update({'StealthOverride': template.get('StealthOverride'), 'IsDynamicTurretOption': False, 'OptionPicture': PICTURE})
    aw = g.add('WeaponsJson', W[nw], GUN)
    at = g.add('TurretsJson', T[nt], {'Name': T[nt]['Name'] + ' Autoloader', 'IsDefault': False})
    for x in rows('TurretWeaponsJson', TurretId=nt): g.add('TurretWeaponsJson', x, {'TurretId': at, 'WeaponId': aw if x['WeaponId'] == nw else x['WeaponId']})
    ak = g.add('TurretsJson', T[nk], {'Name': T[nk]['Name'] + ' Autoloader', 'ParentTurretId': at})
    for x in rows('TurretWeaponsJson', TurretId=nk): g.add('TurretWeaponsJson', x, {'TurretId': ak})
    for r in rows('TurretUnitsJson', UnitId=uid): g.add('TurretUnitsJson', r, {'TurretId': {nt: at, nk: ak}[r['TurretId']]})
    for r in rows('WeaponAmmunitionsJson', UnitId=uid, WeaponId=nw): g.add('WeaponAmmunitionsJson', r, {'WeaponId': aw})
    mod = g.add('ModificationsJson', rows('ModificationsJson', UnitId=uid)[0], {'UnitId': uid, **SLOT})
    om = g.add('OptionsJson', template, {**blank, **MANUAL, 'ModificationId': mod, 'Turret0Id': nt})
    oa = g.add('OptionsJson', template, {**blank, **AUTO, 'ModificationId': mod, 'Turret0Id': at})
    # readback
    TW = lambda tid: sorted((x['WeaponId'], x['Order']) for x in rows('TurretWeaponsJson', TurretId=tid))
    WA = lambda w: sorted((r['AmmunitionId'], r['Quantity']) for r in rows('WeaponAmmunitionsJson', UnitId=uid, WeaponId=w))
    ok(all(W[aw][k] == v for k, v in GUN.items()) and all(W[aw][k] == W[nw][k] for k in W[nw] if k not in GUN and k != 'Id')
       and W[nw]['AutoLoaded'] is False and (W[nw]['MagazineReloadTimeMin'], W[nw]['MagazineReloadTimeMax']) == (4.0, 5.0),
       (NAME, 'autoloader XT112 = manual XT112 except AutoLoaded and 3 s reload'))
    ok(TW(at) == [(aw if w == nw else w, o) for w, o in TW(nt)] and TW(ak) == TW(nk) and T[ak]['ParentTurretId'] == at and not T[at]['IsDefault']
       and T[at]['ModelFileName'] == T[nt]['ModelFileName'] and WA(aw) == WA(nw) and len(WA(aw)) == 2
       and sorted(r['TurretId'] for r in rows('TurretUnitsJson', UnitId=uid)) == sorted([nt, nk, at, ak]), (NAME, 'autoloader turret, swivel and rounds'))
    opts = rows('OptionsJson', ModificationId=mod)
    ok([(o['UIName'], o['Cost'], bool(o['IsDefault']), o['Turret0Id']) for o in opts] == [('Manual Loading', 0, True, nt), ('Experimental Autoloader', AUTO['Cost'], False, at)]
       and all(not o.get('ReplaceUnitId') and not o.get('ArmorId') and not o.get('Ability1Id') for o in opts), (NAME, 'weapon slot options'))
    out = {'weapon': aw, 'turret': at, 'swivel': ak, 'slot': mod, 'options': {'manual': om, 'autoloader': oa}, 'cost': AUTO['Cost'],
           'reload_s': (GUN['MagazineReloadTimeMin'], GUN['MagazineReloadTimeMax']), 'rounds': WA(aw)}
    c['autoloader'] = out
    return out
