"""F-111F Aardvark loadouts from CMO (Osama 1 Dec 2026 20:1x PST, thread 1572407822849810463 "China cosmetic work": "lets make the Deep Throat a
KAB-1500 clone. GBU-15 I don't think we need. We don't need long range loadouts. No nuclear. the rest look good, we don't need ecm changes").
Source: CMO DB3K_519 F-111F (1991) loadouts; prices from the existing FA per-bomb rates (F-15E / A-10C / Su-34 options), proposal in the thread.
- The F-15E placeholder slots (wing pylons x2, fuselage, centerline; AIM-120 and AGM-65 options the F-111 never carried) are replaced by:
  'Weapon package' (hardpoints 5-19 of the US_F15E body; FA rounds, unused points empty turret 160):
    24x Mk.82 500lb +170 (default) · 24x Mk.82 Snakeye +220 (Osama 20:2x 'Mk82 let's try 170 since that's what a strike eagle would be, snakeyes we'll make 220') · 4x Mk.84 2000lb +160 (Osama 20:1x: '4x MK 84 on the F-16C is +160 together. It's a strong bomber') · 16x CBU-87 +220 ·
    4x GBU-54 LJDAM 500lb +100 (CMO GBU-12; Osama 20:3x 'GBU-54 to +100') · 4x GBU-56 LJDAM 2000lb +240 (CMO GBU-24 / GBU-10; Osama 20:3x 'quad 2000 ljdams +240 for now') · 2x GBU-28 Deep Throat +160 (KAB-1500 clone)
  One selection, no air-to-air, no gun, laser designator on the guided packages (Osama 23:0x-23:1x; see apply()).
- GBU-28 Deep Throat = new weapon / round / turret, copies of the KAB-1500 (weapon 457, round 326, turret 627), names only; price = 2x KAB-1500.
- Designation pod slot (Pave Tack +20) unchanged. No ECM, long-range, GBU-15 or nuclear options. Unit price 160 unchanged.
Runs inside the plb block after osama_f111_1201. Not yet tested in a game."""
F111, SU34 = 6027, None
EMPTY, AIM9 = 160, 300
MK82, MK82x4, MK82x6, MK82SE, MK82SEx4, MK82SEx6 = 236, 555, 558, 545, 964, 808
MK84, CBU1, CBUx4, CBUx6, GBU54, GBU56 = 529, 557, 556, 559, 531, 533
KAB_W, KAB_A, KAB_T = 457, 326, 627
GUN_T, GUN_W = 547, 88   # F-15E M61 mount / 'PlaneGun 20 M61 Vulcan'


def apply(t, g, ok, rec):
    U, M, O, T, TW, W, A = t['Units'], t['ModificationsJson'], t['OptionsJson'], t['TurretsJson'], t['TurretWeaponsJson'], t['WeaponsJson'], t['AmmunitionsJson']
    rows = lambda tab, **kw: [r for r in sorted(t[tab].values(), key=lambda r: r['Id']) if r and all(r.get(k) == v for k, v in kw.items())]
    ok(U[F111]['Name'] == 'F-111F Aardvark', 'F-111F row')
    mods = rows('ModificationsJson', UnitId=F111)
    ok([m['UIName'] for m in mods] == ['Custom_Slot_Wing_pylons', 'Custom_Slot_Wing_pylons', 'Custom_Slot_Fuselage', 'Custom_Slot_Centerline',
                                       'Custom_Slot_Designation_pod'], ('F-111 placeholder slots', [m['UIName'] for m in mods]))
    tw = lambda tid: [r['WeaponId'] for r in rows('TurretWeaponsJson', TurretId=tid)]
    ok(tw(KAB_T) == [KAB_W] and W[KAB_W]['Name'].strip() == 'Bomb KAB1500 x1' and A[KAB_A]['Name'] == 'Bomb 1500kg KAB1500', 'KAB-1500 weapon / turret / round')
    ok(tw(MK82) == [384] and tw(MK82x4) == [396] and tw(MK82x6) == [397] and tw(MK84) == [373] and tw(CBUx4) == [398] and tw(CBUx6) == [399]
       and tw(CBU1) == [400] and tw(GBU54) == [375] and tw(GBU56) == [377] and tw(MK82SE) == [388] and tw(AIM9) == [113], 'F-15E pylon turrets')
    # GBU-28 Deep Throat = KAB-1500 clone
    nw = g.add('WeaponsJson', W[KAB_W], {'Name': 'Bomb GBU-28 x1', 'HUDName': 'GBU-28 Deep Throat'})
    na = g.add('AmmunitionsJson', A[KAB_A], {'Name': 'Bomb 2130kg GBU-28 Deep Throat', 'HUDName': 'GBU-28 Deep Throat'})
    nt = g.add('TurretsJson', T[KAB_T], {'Name': 'F-111F GBU-28 Deep Throat pylon'})
    for r in rows('TurretWeaponsJson', TurretId=KAB_T): g.add('TurretWeaponsJson', r, {'TurretId': nt, 'WeaponId': nw})
    tu = rows('TurretUnitsJson', UnitId=F111)
    have = {r['TurretId'] for r in tu}
    for tid in (AIM9, MK82, MK82x4, MK82x6, MK82SE, MK82SEx4, MK82SEx6, MK84, CBU1, CBUx4, CBUx6, GBU54, GBU56):
        ok(tid in have, ('F-111 has turret', tid))
    g.add('TurretUnitsJson', [r for r in tu if r['TurretId'] == MK84][0], {'TurretId': nt})
    wa = rows('WeaponAmmunitionsJson', UnitId=F111)
    g.add('WeaponAmmunitionsJson', [r for r in wa if r['WeaponId'] == 373][0], {'WeaponId': nw, 'AmmunitionId': na, 'Quantity': 1})
    # One selection (Osama 1 Dec 23:0x "The F-111 should be using the new Chinese loadout system, it just one selection option with the various
    # loadouts"): the F-15E placeholder slots AND the Pave Tack pod slot are replaced by one 'Weapon package' slot over hardpoints 1-19. Every
    # package keeps the pod slot's ECM 31 (Ability1); the laser-guided packages (GBU-54, GBU-56, GBU-28) carry its laser designator (Ability2 of
    # the 'Designation pod' option), the others its empty ability. No air-to-air (CMO lists none for the F-111F).
    pod = mods[4]
    pod_empty, pod_laser = rows('OptionsJson', ModificationId=pod['Id'])[:2]
    ok(pod_laser['UIName'] == 'Custom_Option_Designation_pod' and pod_empty['UIName'] == 'Custom_Option_Empty', 'pod options: Empty, Designation pod')
    for m in mods:
        for o in rows('OptionsJson', ModificationId=m['Id']): g.remove('OptionsJson', o['Id'])
        g.remove('ModificationsJson', m['Id'])
    # No gun (Osama 23:1x "F-111 doesn't have a gun"): the F-15E copy's M61 mount and its 20 mm rounds go.
    gun = [r for r in rows('TurretUnitsJson', UnitId=F111) if r['TurretId'] == GUN_T]
    ok(len(gun) == 1 and tw(GUN_T) == [GUN_W], ('F-111 M61 mount', gun))
    for r_ in gun: g.remove('TurretUnitsJson', r_['Id'])
    for r_ in rows('WeaponAmmunitionsJson', UnitId=F111, WeaponId=GUN_W): g.remove('WeaponAmmunitionsJson', r_['Id'])
    tmpl = pod_empty
    blank = {f'Turret{i}Id': 0 for i in range(21)}
    def slot(name, ui, order, points, opts):
        mid = g.add('ModificationsJson', mods[0], {'Name': name, 'UIName': ui, 'Order': order})
        for n, (oname, oui, cost, pic, pts, laser) in enumerate(opts):
            g.add('OptionsJson', tmpl, {**blank, **{f'Turret{i}Id': pts.get(i, EMPTY) for i in points}, 'ModificationId': mid, 'Name': oname,
                                        'UIName': oui, 'Cost': cost, 'OptionPicture': pic, 'IsDefault': n == 0, 'Order': n,
                                        'Ability1Id': pod_empty['Ability1Id'], 'Ability2Id': (pod_laser if laser else pod_empty)['Ability2Id'],
                                        'Ability3Id': pod_empty['Ability3Id']})
        return mid
    r = lambda a, b: range(a, b + 1)
    pk = slot('Weapons F111', 'Custom_Slot_Weapon_package', 0, r(1, 19), [
        ('F111 24xMk82', '24x Mk.82 500lb', 170, 'MK82_BOMB', {5: MK82x4, 6: MK82x4, 19: MK82x6, **{i: MK82 for i in r(7, 16)}}, False),
        ('F111 24xMk82SE', '24x Mk.82 Snakeye', 220, 'MK82_SNAKEYE', {5: MK82SEx4, 6: MK82SEx4, 19: MK82SEx6, **{i: MK82SE for i in r(7, 16)}}, False),
        ('F111 4xMk84', '4x Mk.84 2000lb', 160, 'MK84_BOMB', {13: MK84, 14: MK84, 17: MK84, 18: MK84}, False),
        ('F111 16xCBU87', '16x CBU-87 cluster', 220, 'CBU_87', {5: CBUx4, 6: CBUx4, 19: CBUx6, 13: CBU1, 14: CBU1}, False),
        ('F111 4xGBU54', '4x GBU-54 LJDAM 500lb', 100, 'GBU54', {13: GBU54, 14: GBU54, 17: GBU54, 18: GBU54}, True),
        ('F111 4xGBU56', '4x GBU-56 LJDAM 2000lb', 240, 'GBU56', {13: GBU56, 14: GBU56, 17: GBU56, 18: GBU56}, True),
        ('F111 2xGBU28', '2x GBU-28 Deep Throat', 160, 'GBU56', {5: nt, 6: nt}, True),
    ])
    sd = None
    ok(len(rows('ModificationsJson', UnitId=F111)) == 1, 'F-111: one loadout selection')
    # every point 1-19 is filled by exactly one slot option set
    cnt = {}
    for o in rows('OptionsJson', ModificationId=pk):
        c = {}
        for i in range(21):
            tid = o[f'Turret{i}Id']
            for w in tw(tid): c[w] = c.get(w, 0) + sum(x['Quantity'] for x in rows('WeaponAmmunitionsJson', UnitId=F111, WeaponId=w))
        cnt[o['UIName']] = (o['Cost'], c)
    want = {'24x Mk.82 500lb': 24, '24x Mk.82 Snakeye': 24, '4x Mk.84 2000lb': 4, '16x CBU-87 cluster': 16, '4x GBU-54 LJDAM 500lb': 4,
            '4x GBU-56 LJDAM 2000lb': 4, '2x GBU-28 Deep Throat': 2}
    ok({k: sum(v[1].values()) for k, v in cnt.items()} == want, ('F-111 package bomb counts', {k: v[1] for k, v in cnt.items()}))
    rec['osama_f111_loadouts_1201'] = {'package_slot': pk, 'self_defence_slot': sd, 'gbu28': {'weapon': nw, 'round': na, 'turret': nt},
                                       'loadouts': {k: v[0] for k, v in cnt.items()}, 'counts': {k: sum(v[1].values()) for k, v in cnt.items()}}
    print('F-111 loadouts 1201', rec['osama_f111_loadouts_1201'])
