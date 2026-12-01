"""Osama's answers on the QQ open-items Doc, 30 Nov 2026 (18:2x PST, thread 1567745029781454889: "look through the qq list and see my responses
and take action ... actually fix the things I mentioned").
- FA-137: Z-9 (1107) gets a gun option for +25: "add M230 weapons from the DAP onto the Z-9 as an option for +25, renamed Type 23-2".
  The Z-9 uses the vanilla AS-365 Dauphin model, whose loadout puts gun pods on its two rear pylons (option 2203, turret 1047 = NC621 pod on the
  Dauphin's pylon). The Z-9 gets the same layout: an empty default and "2x Type 23-2" = two pods (the Dauphin pylon pod model) firing a copy of
  the DAP's M230 pylon weapon (359) renamed Type 23-2, 60 rounds each (120 in total, the DAP's M230 load).
- FA-144: Flying Tigers card name: "Flying Tigers SDU" (HUDName only; internal Name unchanged)."""
Z9, DAUPHIN_POD, EMPTY, M230 = 1107, 1047, 160, 359


def apply(t, g, ok, rec):
    U, T, W, TU, TW, WA, M, O = (t[k] for k in ('Units', 'TurretsJson', 'WeaponsJson', 'TurretUnitsJson', 'TurretWeaponsJson',
                                                'WeaponAmmunitionsJson', 'ModificationsJson', 'OptionsJson'))
    ok(U[Z9]['HUDName'] == 'Z-9' and U[Z9]['ModelFileName'] == 'DLC2_AS365_Dauphin', ('Z-9', U[Z9]['HUDName'], U[Z9].get('ModelFileName')))
    ok(not [r for r in TU.values() if r and r['UnitId'] == Z9] and not [m for m in M.values() if m and m.get('UnitId') == Z9], 'Z-9 had no weapons')
    ammo = [r['AmmunitionId'] for r in WA.values() if r and r['UnitId'] == 272 and r['WeaponId'] == M230]
    ok(len(set(ammo)) == 1, ('DAP M230 ammo', ammo))
    w = g.add('WeaponsJson', W[M230], {'Name': 'Autocannon 30 Type 23-2 Pylon Z-9', 'HUDName': 'Type 23-2', 'MagazineSize': 60})
    tur = g.add('TurretsJson', T[DAUPHIN_POD], {'Name': 'PylonTurret Type 23-2 Z-9'})
    g.add('TurretWeaponsJson', {'WeaponId': w, 'TurretId': tur, 'Order': 0, 'WeaponChannel': 0, 'WeaponPriority': 0})
    for tid in (tur, EMPTY): g.add('TurretUnitsJson', {'UnitId': Z9, 'TurretId': tid, 'Order': 0})
    g.add('WeaponAmmunitionsJson', {'UnitId': Z9, 'WeaponId': w, 'AmmunitionId': ammo[0], 'Order': 0, 'Quantity': 60})
    mod = g.add('ModificationsJson', M[625], {'UnitId': Z9, 'Name': 'Weapons Z-9 Loadout'})
    empty = {k: v for k, v in O[2204].items() if k != 'ArmorId'}; empty.update(ModificationId=mod, Name='Loadout Z-9 Empty')
    gun = {k: v for k, v in O[2203].items() if k != 'ArmorId'}
    gun.update(ModificationId=mod, Name='Loadout Z-9 2x Type 23-2', UIName='2x Type 23-2', Cost=25, Turret0Id=tur, Turret1Id=tur)
    e = g.add('OptionsJson', empty, {'ArmorId': 0}); o = g.add('OptionsJson', gun, {'ArmorId': 0})
    rec['qq_answers_1130'] = {'z9': {'weapon': w, 'turret': tur, 'modification': mod, 'options': [e, o]}}
    print('QQ ANSWERS 1130: Z-9 Type 23-2 option', o, 'weapon', w)


def rename(t, g, ok, rec):
    U = t['Units']
    fly = [u for u in U.values() if u and u.get('HUDName') == 'Flying Tigers 飞虎队']
    ok(len(fly) == 1, ('Flying Tigers', [u['Id'] for u in fly]))
    g.put('Units', fly[0]['Id'], {'HUDName': 'Flying Tigers SDU 飞虎队'})
    rec['qq_answers_1130']['flying_tigers'] = fly[0]['Id']
    print('QQ ANSWERS 1130: Flying Tigers SDU', fly[0]['Id'])
