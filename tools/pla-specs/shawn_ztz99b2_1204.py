"""ZTZ-99B2 Full Upgrade Package (Shawn1989 4 Dec 2026 22:4x PST, thread 1572407822849810463 "China cosmetic work": "Add a new top-tier upgrade
package for the ZTZ-99A. First, revise the side armor protection of all five existing upgrade packages to 150/200", new package "满配改装套件 /
Full Upgrade Package", 190 points, side armor 150/500, "Replace the QJC-88 with a 30mm autocannon, using the main autocannon stats from the
QN-506", "all the features of the LSDW + GL-6 APS upgrade package", "Upgraded unit name: ZTZ-99B2").
- ZTZ-99A (904) armour row 2009063: sides KE 150 / HEAT 500 -> 150 / 200. The 5 existing protection options keep the unit's armour row.
- New option in slot 2019383 (Order 5, +190): a copy of 'LSDW + GL-6 APS (ZTZ-99B)' 31173 (APS ability 82, LSDW turret 2019389), card name
  ZTZ-99B2, its own armour row (copy of 2009063 with sides 150 / 500), and mount 1 = a copy of the QJC-88 mount 2009086 carrying the QN-506
  30 mm autocannon weapon 2009633 (same row, Order 1 like the QJC-88) with the QN-506's AP 50 / HE 75 rounds for unit 904.
Runs late (after ztz99b_095 and the other 99A sections), rows in the plb scope."""
# Osama 5 Dec 01:1x "can we make sure it's like the zbd-04 autocannon? standard dps?": the ZBD-04 (1075) ZPT-99 30 mm weapon 2011175 and its AP 50 /
# HE 117 rounds 2011177 / 2011179 (was the QN-506 gun 2009633, AP 50 / HE 75, Shawn's first pick).
U99, ARM, SLOT, BOTH, MOUNT1, TW_QJC, QN_GUN, QN_AP, QN_HE = 904, 2009063, 2019383, 31173, 2009086, 2009088, 2011175, 2011177, 2011179
NAME = 'ZTZ-99B2 Package 满配改装套件'   # Osama 5 Dec 00:2x "Let's call this ZTZ-99B2 package" (was 'Full Upgrade Package'; internal Name unchanged: models.json variant key)


def apply(t, g, ok, rec):
    U, A, O, T, TU, TW, W, WA = (t[k] for k in ('Units', 'ArmorsJson', 'OptionsJson', 'TurretsJson', 'TurretUnitsJson', 'TurretWeaponsJson', 'WeaponsJson', 'WeaponAmmunitionsJson'))
    ok(U[U99]['HUDName'] == 'ZTZ-99A' and A[ARM]['KinArmorSides'] == 150 and A[ARM]['HeatArmorSides'] == 500, ('99A sides', A[ARM]['KinArmorSides'], A[ARM]['HeatArmorSides']))
    opts = sorted([o for o in O.values() if o and o['ModificationId'] == SLOT], key=lambda o: o['Order'])
    ok(len(opts) == 5 and all(not o.get('ArmorId') for o in opts) and O[BOTH]['UIName'] == 'LSDW + GL-6 APS', ('99A protection options', [o['UIName'] for o in opts]))
    ok(TW[TW_QJC]['TurretId'] == MOUNT1 and 'QJC-88' in W[TW[TW_QJC]['WeaponId']]['Name'] and 'ZBD-04 ZPT-99 30 mm' in W[QN_GUN]['Name'], 'QJC-88 mount / ZBD-04 gun')
    g.put('ArmorsJson', ARM, {'HeatArmorSides': 200})
    with g.scope('plb'):
        arm = g.add('ArmorsJson', A[ARM], {'Name': 'PLA ZTZ-99B2 ArmorsJson', 'IsDefault': False, 'HeatArmorSides': 500})
        tur = g.add('TurretsJson', T[MOUNT1], {'Name': 'PLA ZTZ-99B2 mount 1 30 mm'})
        g.add('TurretWeaponsJson', TW[TW_QJC], {'TurretId': tur, 'WeaponId': QN_GUN})
        tu = next(r for r in TU.values() if r and r['UnitId'] == U99 and r['TurretId'] == MOUNT1)
        g.add('TurretUnitsJson', tu, {'TurretId': tur})
        for ammo in (QN_AP, QN_HE):
            src = next(r for r in WA.values() if r and r['WeaponId'] == QN_GUN and r['AmmunitionId'] == ammo)
            g.add('WeaponAmmunitionsJson', src, {'UnitId': U99})
        opt = g.add('OptionsJson', O[BOTH], {'Name': 'PLA ZTZ-99A Full Upgrade Package (ZTZ-99B2)', 'UIName': NAME, 'Order': 5, 'Cost': 190,
                                             'IsDefault': False, 'ReplaceUnitName': 'ZTZ-99B2', 'ArmorId': arm, 'Turret1Id': tur})
    ok(A[ARM]['HeatArmorSides'] == 200 and A[arm]['HeatArmorSides'] == 500 and A[arm]['KinArmorSides'] == 150, 'sides 150/200 and 150/500')
    ok(O[opt]['Turret0Id'] == O[BOTH]['Turret0Id'] and O[opt]['Ability2Id'] == O[BOTH]['Ability2Id'] == 82, 'B2 = LSDW + APS')
    rec['shawn_ztz99b2_1204'] = {'armour': f'{ARM} sides 150/500 -> 150/200', 'option': opt, 'armour_b2': arm, 'mount1': tur, 'cost': 190}
    print('ZTZ-99B2', rec['shawn_ztz99b2_1204'])
