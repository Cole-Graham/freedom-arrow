"""Ognemetchiki and RPO-M rework, Mech. Engineers SMAW-D (Lateralus 30 Nov 2026 15:3x PST, thread 1572962048705429598, "queue it up").
- RPO-M (weapon 539, round 396; carried only by Ognemetchiki RPO-M 358, the SSO row 3330 has no carrier) becomes reloadable: Type 63 -> 62,
  magazine 4 -> 1 and 3-5 s between bursts -> 0 (as the reusable RPG-7), so SquadReload.cs fires it at the reusable squad rate (2 carriers: 15/min).
  5 rounds per launcher (row 1779: 2 -> 5, pool 4 x 2 -> 2 x 5 = 10). Round 396: range 200 -> 250 (card 400 -> 500 m), damage 4.5 -> 5.
- Ognemetchiki RPO-M loadout (358): 4 men, 2 AK-74M + RPO-M (604, 605, priority 1: the launchers die last) and 2 AK-74M + GP-34 (606, 607,
  priority 2, grenadier model as vanilla Motostrelki), GP-34 31 with the vanilla AK-74M grenade row values (round 21, 48 per carrier). Armour 6 -> 8:
  vanilla 'Armor Infantry Shock 4Men' (276, 20 HP, armour 8) instead of 4Men (80). Price 40 -> 30. It becomes the default loadout.
- Ognemetchiki MRO-Z loadout (122): 6 -> 7 men; the new man carries a KS-23 (909, round 914, 96: the Rosgvardia row values) and an MRO-Z, so MRO-Z
  7 rounds (one per carrier). Priority: KS-23 man 1, the six AK-74 men 2. Armour row 6Men (82, 30 HP) -> 7Men (83, 35 HP), armour 6 unchanged.
  The option becomes +10: card base 122 Cost 40 -> 30, option 1518 0 -> +10 (the vanilla self-swap pattern, e.g. VDV Snaipery Base +10).
- Default: option 1519 (RPO-M) Order 0 and IsDefault, 1518 (MRO-Z) Order 1. Swap row 358 Cost = base 30 + 0.
- Weapon list order (docs/engine/infantry-casualty-and-weapon-order.md 2.2: rifle, under-barrel GL, shotgun, ..., reloadable RPG, disposable RPG):
  122 AK-74 1, KS-23 2, MRO-Z 3; 358 AK-74M 1, GP-34 2, RPO-M 3, RPO-A 4 (vanilla row 1021, no carrier).
- Mech. Engineers Multi-purpose (146): SMAW-D 5 -> 6 = the officer (397, M4A1) also carries one, 1 round per carrier.
Adds rows (SquadMembers, SquadWeapons, WeaponAmmunitions), so it runs in the plb scope, after osama_ognemetchiki_1128."""
OG_MROZ, OG_RPOM, MECH_ENG = 122, 358, 146
RPOM, ROUND, MROZ, KS23, GP34, AK74, AK74M, RPOA, SMAWD = 539, 396, 668, 909, 31, 156, 29, 163, 200
OPT_MROZ, OPT_RPOM = 1518, 1519


def apply(t, g, ok, rec):
    U, W, A, SM, SW, WA, UA, AR, O = (t[k] for k in ('Units', 'WeaponsJson', 'AmmunitionsJson', 'SquadMembersJson', 'SquadWeaponsJson',
                                                       'WeaponAmmunitionsJson', 'UnitArmorsJson', 'ArmorsJson', 'OptionsJson'))
    rows = lambda tab, **kw: sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])
    kit = lambda uid: sorted(W[m['PrimaryWeaponId']]['HUDName'] + (' + ' + W[m['SpecialWeaponId']]['HUDName'] if m.get('SpecialWeaponId') else '')
                             + f" p{m['DeathPriority']}" for m in rows('SquadMembersJson', UnitId=uid))
    ammo = lambda uid: {W[r['WeaponId']]['HUDName']: r['Quantity'] for r in rows('WeaponAmmunitionsJson', UnitId=uid)}
    order = lambda uid: {W[r['WeaponId']]['HUDName']: r['Order'] for r in rows('SquadWeaponsJson', UnitId=uid)}
    armour = lambda uid: [(r['ArmorId'], AR[r['ArmorId']]['MaxHealthPoints'], AR[r['ArmorId']]['ArmorValue']) for r in rows('UnitArmorsJson', UnitId=uid)]
    # ---- before
    ok(U[OG_MROZ]['HUDName'] == 'Ognemetchiki' and U[OG_RPOM]['HUDName'].strip() == 'Ognemetchiki' and U[MECH_ENG]['HUDName'] == 'Mech. Engineers', 'unit rows')
    ok(W[RPOM]['HUDName'] == 'RPO-M' and W[RPOM]['Type'] == 63 and W[RPOM]['MagazineSize'] == 4 and W[KS23]['HUDName'] == 'KS-23'
       and W[GP34]['Name'] == 'UGL 40 GP34 (AK-74M)' and W[RPOA]['HUDName'] == 'RPO-A' and W[SMAWD]['HUDName'] == 'SMAW-D' and W[SMAWD]['Type'] == 63, 'weapon rows')
    ok(A[ROUND]['Damage'] == 4.5 and A[ROUND]['GroundRange'] == 200.0, ('RPO-M round before', A[ROUND]['Damage'], A[ROUND]['GroundRange']))
    ok({m['UnitId'] for m in SM.values() if m and RPOM in (m.get('PrimaryWeaponId'), m.get('SpecialWeaponId'))} == {OG_RPOM}
       and {r['WeaponId'] for r in WA.values() if r and r.get('AmmunitionId') == ROUND} == {RPOM}, 'RPO-M weapon and round only on Ognemetchiki')
    before = {u: {'kit': kit(u), 'ammo': ammo(u), 'order': order(u), 'armour': armour(u), 'cost': U[u]['Cost']} for u in (OG_MROZ, OG_RPOM, MECH_ENG)}
    ok(before[OG_MROZ]['kit'] == ['AK-74 + MRO-Z p1'] * 2 + ['AK-74 + MRO-Z p2'] * 4 and before[OG_MROZ]['ammo'] == {'AK-74': 120, 'MRO-Z': 1}
       and before[OG_MROZ]['armour'] == [(82, 30, 6)] and before[OG_MROZ]['cost'] == 40, ('Ognemetchiki MRO-Z before', before[OG_MROZ]))
    ok(before[OG_RPOM]['kit'] == ['AK-74M + RPO-M p1'] * 2 + ['AK-74M + RPO-M p2'] * 2 and before[OG_RPOM]['ammo'] == {'AK-74M': 120, 'RPO-M': 2, 'RPO-A': 4}
       and before[OG_RPOM]['armour'] == [(80, 20, 6)] and before[OG_RPOM]['cost'] == 40, ('Ognemetchiki RPO-M before', before[OG_RPOM]))
    ok(sum(1 for k in before[MECH_ENG]['kit'] if 'SMAW-D' in k) == 5 and before[MECH_ENG]['ammo']['SMAW-D'] == 1, ('Mech. Engineers before', before[MECH_ENG]))
    om, orp = O[OPT_MROZ], O[OPT_RPOM]
    ok((om['ReplaceUnitId'], om['Order'], om['Cost'], bool(om.get('IsDefault'))) == (OG_MROZ, 0, 0, False)
       and (orp['ReplaceUnitId'], orp['Order'], orp['Cost'], bool(orp.get('IsDefault'))) == (OG_RPOM, 1, 0, False) and om['ModificationId'] == orp['ModificationId'], ('options before', om, orp))
    ok(AR[276]['Name'] == 'Armor Infantry Shock 4Men' and (AR[276]['MaxHealthPoints'], AR[276]['ArmorValue']) == (20, 8)
       and AR[83]['Name'] == 'Armor Infantry 7Men' and (AR[83]['MaxHealthPoints'], AR[83]['ArmorValue']) == (35, 6), 'armour rows 276, 83')
    (gp34_row,) = [r for r in WA.values() if r and r['WeaponId'] == GP34 and r['UnitId'] == 398]   # Motostrelki
    (ks23_row,) = [r for r in WA.values() if r and r['WeaponId'] == KS23]                            # Rosgvardia
    ok((gp34_row['AmmunitionId'], gp34_row['Quantity'], ks23_row['AmmunitionId'], ks23_row['Quantity']) == (21, 48, 914, 96), ('donor ammo rows', gp34_row, ks23_row))
    # ---- RPO-M weapon and round
    g.put('WeaponsJson', RPOM, {'Type': 62, 'MagazineSize': 1, 'TimeBetweenBurstsMin': 0.0, 'TimeBetweenBurstsMax': 0.0})
    g.put('AmmunitionsJson', ROUND, {'Damage': 5.0, 'GroundRange': 250.0})
    # ---- Ognemetchiki RPO-M loadout (358)
    men = rows('SquadMembersJson', UnitId=OG_RPOM)
    for m in men:
        if m['DeathPriority'] == 2:g.put('SquadMembersJson', m['Id'], {'SpecialWeaponId': GP34, 'ModelFileName': 'RU_Motostrelki_grenade'})
    (wa_rpom,) = rows('WeaponAmmunitionsJson', UnitId=OG_RPOM, WeaponId=RPOM)
    g.put('WeaponAmmunitionsJson', wa_rpom['Id'], {'Quantity': 5})
    g.add('WeaponAmmunitionsJson', gp34_row, {'UnitId': OG_RPOM, 'Order': 0})
    sw = {r['WeaponId']: r for r in rows('SquadWeaponsJson', UnitId=OG_RPOM)}
    g.add('SquadWeaponsJson', sw[AK74M], {'WeaponId': GP34})
    sw = {r['WeaponId']: r for r in rows('SquadWeaponsJson', UnitId=OG_RPOM)}
    for w, n in ((AK74M, 1), (GP34, 2), (RPOM, 3), (RPOA, 4)):g.put('SquadWeaponsJson', sw[w]['Id'], {'Order': n})
    (ua,) = rows('UnitArmorsJson', UnitId=OG_RPOM)
    g.put('UnitArmorsJson', ua['Id'], {'ArmorId': 276})
    g.put('Units', OG_RPOM, {'Cost': 30})
    # ---- Ognemetchiki MRO-Z loadout (122)
    rifle = rows('SquadMembersJson', UnitId=OG_MROZ)[-1]
    g.add('SquadMembersJson', rifle, {'PrimaryWeaponId': KS23, 'SpecialWeaponId': MROZ, 'DeathPriority': 1})
    for m in rows('SquadMembersJson', UnitId=OG_MROZ):
        if m['PrimaryWeaponId'] == AK74 and m['DeathPriority'] != 2:g.put('SquadMembersJson', m['Id'], {'DeathPriority': 2})
    g.add('WeaponAmmunitionsJson', ks23_row, {'UnitId': OG_MROZ, 'Order': 0})
    sw = {r['WeaponId']: r for r in rows('SquadWeaponsJson', UnitId=OG_MROZ)}
    g.add('SquadWeaponsJson', sw[AK74], {'WeaponId': KS23})
    sw = {r['WeaponId']: r for r in rows('SquadWeaponsJson', UnitId=OG_MROZ)}
    for w, n in ((AK74, 1), (KS23, 2), (MROZ, 3)):g.put('SquadWeaponsJson', sw[w]['Id'], {'Order': n})
    (ua,) = rows('UnitArmorsJson', UnitId=OG_MROZ)
    g.put('UnitArmorsJson', ua['Id'], {'ArmorId': 83})
    g.put('Units', OG_MROZ, {'Cost': 30})
    # ---- default loadout and prices
    g.put('OptionsJson', OPT_RPOM, {'Order': 0, 'IsDefault': True, 'Cost': 0})
    g.put('OptionsJson', OPT_MROZ, {'Order': 1, 'IsDefault': False, 'Cost': 10})
    # ---- Mech. Engineers Multi-purpose (146)
    (officer,) = [m for m in rows('SquadMembersJson', UnitId=MECH_ENG) if not m.get('SpecialWeaponId')]
    ok(officer['Id'] == 397 and officer['PrimaryWeaponId'] == 50, ('Mech. Engineers officer', officer))
    g.put('SquadMembersJson', officer['Id'], {'SpecialWeaponId': SMAWD})
    # ---- after
    after = {u: {'kit': kit(u), 'ammo': ammo(u), 'order': order(u), 'armour': armour(u), 'cost': U[u]['Cost']} for u in (OG_MROZ, OG_RPOM, MECH_ENG)}
    ok(after[OG_MROZ] == {'kit': ['AK-74 + MRO-Z p2'] * 6 + ['KS-23 + MRO-Z p1'], 'ammo': {'AK-74': 120, 'MRO-Z': 1, 'KS-23': 96},
                          'order': {'AK-74': 1, 'MRO-Z': 3, 'KS-23': 2}, 'armour': [(83, 35, 6)], 'cost': 30}, ('Ognemetchiki MRO-Z after', after[OG_MROZ]))
    ok(after[OG_RPOM] == {'kit': ['AK-74M + GP-34 p2'] * 2 + ['AK-74M + RPO-M p1'] * 2, 'ammo': {'AK-74M': 120, 'RPO-M': 5, 'RPO-A': 4, 'GP-34': 48},
                          'order': {'AK-74M': 1, 'RPO-M': 3, 'RPO-A': 4, 'GP-34': 2}, 'armour': [(276, 20, 8)], 'cost': 30}, ('Ognemetchiki RPO-M after', after[OG_RPOM]))
    ok(sum(1 for k in after[MECH_ENG]['kit'] if 'SMAW-D' in k) == 6 and len(after[MECH_ENG]['kit']) == 6, ('Mech. Engineers after', after[MECH_ENG]))
    ok(U[OG_RPOM]['Cost'] == U[OG_MROZ]['Cost'] + O[OPT_RPOM]['Cost'] and U[OG_MROZ]['Cost'] + O[OPT_MROZ]['Cost'] == 40, 'card 30 with RPO-M, 40 with MRO-Z')
    rec['ognemetchiki_rpom_1130'] = {'before': before, 'after': after, 'rpom': {'type': [63, 62], 'rounds_per_launcher': [2, 5], 'range_raw': [200, 250], 'damage': [4.5, 5]},
                                     'default': 'RPO-M (option 1519)', 'mroz_option': [0, 10]}
    print('OGNEMETCHIKI RPO-M 1130', {u: after[u]['kit'] for u in after})
