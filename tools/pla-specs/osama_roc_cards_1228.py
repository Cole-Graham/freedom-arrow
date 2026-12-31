"""ROC cards (Osama 27 Dec 2026 23:51 to 28 Dec 00:0x PST, Virgil's channel). Dev builds only, like the rest of ROC.
1. "CM-23 [32] and CM-33 should be the same unit card, it's just a weapon station change that differintiates them, HMG vs GMG, make sure changing the weapon station changes the name too":
   the CM-32 card gets a weapon slot, M2 station (default, "CM-32 Clouded Leopard") or T91 40 mm station ("CM-33 Clouded Leopard", its own label and photo). The two vehicles had one hull,
   armour, speed, price (30) and coax. It is the vanilla way for a transport (K-16 / K-17 Bumerang): Turret0Id on one unit, no unit swap, so the add-on armour slot stays with both stations.
   The CM-33 unit leaves every transport list and the Armory; its row stays, so no unit ID moves.
   The 3D model is still the CM-32's with both stations: the native models have no swap per option.
2. "CM-34 should get the full load for 40 pts", "and get rid of the CM-34 weapon package": the Full Load turret (70 API + 140 HEI-T) is the CM-34's own turret, price 40 as before; the slot with
   its two options and the standard turret's rows go. The slot's options carried the resupply ability (109), so the two armour options carry it now, as on the CM-32.
3. "M41D should have 8 availability, maybe 40 pts": 6 -> 8 cards, 35 -> 40; its ROCLT unit follows (M41D + 40 = 80).
4. "I think its cannon range should be shorter right since its a 76mm?": 1,200 m was the range of the 105 mm guns of the CM-11, CM-12 and M60A3. Now 1,100 m, all three rounds. HEAT and HE were
   the PT-76's rows, so the M41D gets its own copies.
5. "ASSC stnadoff should get 6 kestrel atgms": 4 -> 6 carriers, one missile each. A man holds one extra weapon: the second REPR-20 man and one of the two M320 men take one; 1 M320 stays.
6. "SF section should only be 3 availability": 4 -> 3.
7. "Cheetah 105 experimental autoloader to +20": 40 -> 20.
The new slot and options have fixed numbers, away from the free ones that earlier ROC sections take (a saved deck stores them); the rows that go are removed last."""
DEFAULT_M2, T91, T74 = 'M2 Browning', 'T91 40mm AGL', 'T74'
SLOT, HMG, GMG = 2990001, 28901, 28902
RANGE = 550.0   # card: 1,100 m


def apply(t, g, ok, rec, dev):
    U, W, T, O, M, A = (t[k] for k in ('Units', 'WeaponsJson', 'TurretsJson', 'OptionsJson', 'ModificationsJson', 'AmmunitionsJson'))
    rows = lambda tab, **kw: sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])
    by = {u['Name']: i for i, u in U.items() if u and (u.get('Name') or '').startswith('ROC ')}
    ok(bool(by) == bool(dev), 'ROC units are in dev builds only')
    if not dev: return 'no ROC in this build'
    hud = lambda w: W[w]['HUDName'].strip() if w else None
    guns = lambda tid: [hud(r['WeaponId']) for r in sorted(rows('TurretWeaponsJson', TurretId=tid), key=lambda r: (r['WeaponPriority'], r['Id']))]
    ammo = lambda u: sorted((hud(r['WeaponId']), r['WeaponId'], r['AmmunitionId'], r['Quantity']) for r in rows('WeaponAmmunitionsJson', UnitId=u))
    turrets = lambda u: [r['TurretId'] for r in rows('TurretUnitsJson', UnitId=u)]
    slots = lambda u: [m['UIName'] for m in rows('ModificationsJson', UnitId=u)]
    out = {}

    # 1. CM-32 / CM-33
    a, b = by['ROC CM-32'], by['ROC CM-33']; own = ('Id', 'Name', 'HUDName', 'PortraitFileName', 'ThumbnailFileName', 'ModelFileName')
    ok({k: v for k, v in U[a].items() if k not in own} == {k: v for k, v in U[b].items() if k not in own} and U[a]['Cost'] == 30, 'CM-32 and CM-33: one vehicle apart from name, pictures and model')
    (ta,), (tb,) = turrets(a), turrets(b)
    links = lambda u: sorted(r['SpecializationAvailabilityId'] for r in rows('TransportAvailabilitiesJson', UnitId=u))
    ok(guns(ta) == [DEFAULT_M2, T74] and guns(tb) == [T91, T74] and T[ta]['IsDefault'] and slots(a) == slots(b) == ['Custom_Slot_Armor'] and links(a) == links(b) and len(links(a)) == 12
       and not rows('SpecializationAvailabilitiesJson', UnitId=a) and not rows('SpecializationAvailabilitiesJson', UnitId=b) and not rows('OptionsJson', ReplaceUnitId=b),
       ('CM-32 and CM-33 before', guns(ta), guns(tb), slots(a), slots(b), len(links(a)), len(links(b))))
    before = ammo(a)
    (shells,) = [r for r in rows('WeaponAmmunitionsJson', UnitId=b) if hud(r['WeaponId']) == T91]
    armour = O[rows('OptionsJson', ModificationId=rows('ModificationsJson', UnitId=a)[0]['Id'])[0]['Id']]
    text = ('ConcatenateWithUnitName', 'ReplaceUnitName', 'ThumbnailOverride', 'PortraitOverride', 'AudioPresetOverride')
    blank = {k: v if k == 'StealthOverride' else None if k in text else type(v)(0) for k, v in armour.items() if k not in ('Id', 'Name', 'UIName', 'OptionPicture')}
    ok(not {SLOT} & set(M) and not {HMG, GMG} & set(O), 'the fixed numbers of the CM-32 slot are free')
    with g.scope('roc'):
        gmg = g.add('TurretsJson', T[tb], {'Name': 'MainTurret ROC CM-32 T91 station', 'IsDefault': False})
        for r in rows('TurretWeaponsJson', TurretId=tb): g.add('TurretWeaponsJson', r, {'TurretId': gmg})
        g.add('TurretUnitsJson', rows('TurretUnitsJson', UnitId=a)[0], {'TurretId': gmg})
        g.add('WeaponAmmunitionsJson', shells, {'UnitId': a})
        g.put('ModificationsJson', SLOT, {'UnitId': a, 'Name': 'Weapons ROC CM-32', 'Type': 3, 'UIName': 'Custom_Slot_Weapon_package', 'ThumbnailFileName': None, 'Order': 0})
        g.put('OptionsJson', HMG, {**blank, 'ModificationId': SLOT, 'Name': 'ROC CM-32 M2 station', 'UIName': 'Custom_Option_M2_HMG', 'OptionPicture': 'M2_BROWNING', 'IsDefault': True, 'Order': 0,
                                   'Turret0Id': ta, 'ReplaceUnitName': U[a]['HUDName']})
        g.put('OptionsJson', GMG, {**blank, 'ModificationId': SLOT, 'Name': 'ROC CM-32 T91 station', 'UIName': 'T91 40mm AGL', 'OptionPicture': 'MK19', 'IsDefault': False, 'Order': 1,
                                   'Turret0Id': gmg, 'ReplaceUnitName': U[b]['HUDName'], 'ThumbnailOverride': U[b]['ThumbnailFileName'], 'PortraitOverride': U[b]['PortraitFileName']})
    for r in rows('TransportAvailabilitiesJson', UnitId=b): g.remove('TransportAvailabilitiesJson', r['Id'])
    g.put('Units', b, {'DisplayInArmory': False})   # not marked as a swap: no option points at it, and the game wrote "Couldn't find replace unit modification with id 0" at every start (Virgil V621, 31 Dec 2026)
    x, y = O[HMG], O[GMG]
    ok(set(x) == set(y) == set(armour) and slots(a) == ['Custom_Slot_Armor', 'Custom_Slot_Weapon_package'] and (x['Cost'], y['Cost'], x['ReplaceUnitId'], y['ReplaceUnitId']) == (0, 0, 0, 0)
       and (x['ReplaceUnitName'], y['ReplaceUnitName']) == ('CM-32 Clouded Leopard', 'CM-33 Clouded Leopard') and guns(x['Turret0Id']) == [DEFAULT_M2, T74] and guns(y['Turret0Id']) == [T91, T74]
       and [T[i]['IsDefault'] for i in turrets(a)] == [True, False] and not any(o[k] for o in (x, y) for k in ('ArmorId', 'MobilityId', 'MainSensorId', 'Ability1Id', 'Ability2Id', 'Ability3Id'))
       and [r for r in ammo(a) if r not in before] == [r for r in ammo(b) if r[0] == T91] and len(ammo(a)) == 3 and len(links(a)) == 12 and not links(b), ('CM-32 with two stations', x, y, ammo(a)))
    out['CM-32'] = {'slot': SLOT, 'options': {HMG: x['ReplaceUnitName'], GMG: y['ReplaceUnitName']}, 'turrets': [ta, gmg], 'rounds': ammo(a), 'transport_for': len(links(a)), 'hidden': b}

    # 2. CM-34
    c = by['ROC CM-34']
    (slot,) = rows('ModificationsJson', UnitId=c, UIName='Custom_Slot_Weapon_package'); std, full = rows('OptionsJson', ModificationId=slot['Id'])
    (gun,) = [r['WeaponId'] for r in rows('TurretWeaponsJson', TurretId=std['Turret0Id']) if hud(r['WeaponId']) == 'Bushmaster II']
    (big,) = [r['WeaponId'] for r in rows('TurretWeaponsJson', TurretId=full['Turret0Id']) if hud(r['WeaponId']) == 'Bushmaster II']
    rounds = lambda w: [r['Quantity'] for r in rows('WeaponAmmunitionsJson', UnitId=c, WeaponId=w)]
    ok((std['UIName'], full['UIName'], std['Cost'], full['Cost'], U[c]['Cost']) == ('Custom_Option_Default', 'Full Load', 0, 5, 40) and rounds(gun) == [35, 70] and rounds(big) == [70, 140]
       and guns(std['Turret0Id']) == guns(full['Turret0Id']) and {r['UnitId'] for r in rows('TurretUnitsJson', TurretId=full['Turret0Id'])} == {c}, ('CM-34 before', std['UIName'], full['UIName'], rounds(gun), rounds(big)))
    (kit,) = rows('ModificationsJson', UnitId=c, UIName='Custom_Slot_Armor')
    for o in rows('OptionsJson', ModificationId=kit['Id']):
        ok(o['Ability3Id'] == 0 and std['Ability3Id'] == full['Ability3Id'] == 109, ('CM-34 armour option without the resupply slot before', o['Id'])); g.put('OptionsJson', o['Id'], {'Ability3Id': 109})
    g.put('TurretsJson', full['Turret0Id'], {'IsDefault': True})
    for r in rows('WeaponAmmunitionsJson', UnitId=c, WeaponId=gun): g.remove('WeaponAmmunitionsJson', r['Id'])
    for r in rows('TurretUnitsJson', UnitId=c, TurretId=std['Turret0Id']): g.remove('TurretUnitsJson', r['Id'])
    for o in (std, full): g.remove('OptionsJson', o['Id'])
    g.remove('ModificationsJson', slot['Id'])
    ok(turrets(c) == [full['Turret0Id']] and T[full['Turret0Id']]['IsDefault'] and slots(c) == ['Custom_Slot_Armor'] and [(r[0], r[3]) for r in ammo(c)] == [('Bushmaster II', 70), ('Bushmaster II', 140), (T74, 400)]
       and U[c]['Cost'] == 40 and all(o['Ability3Id'] == 109 for o in rows('OptionsJson', ModificationId=kit['Id'])) and 109 in {r['AbilityId'] for r in rows('UnitAbilitiesJson', UnitId=c)}, ('CM-34 with the full load only', ammo(c)))
    out['CM-34'] = {'cost': 40, 'turret': full['Turret0Id'], 'rounds': ammo(c), 'slots': slots(c)}

    # 3. and 4. M41D
    d, lt = by['ROC M41D'], by['ROC ROCLT']; (card,) = rows('SpecializationAvailabilitiesJson', UnitId=d)
    (swap,) = rows('OptionsJson', ReplaceUnitId=lt)
    ok((U[d]['Cost'], card['MaxAvailabilityXp0'], U[lt]['Cost'], swap['Cost']) == (35, 6, 75, 40), ('M41D before', U[d]['Cost'], card['MaxAvailabilityXp0'], U[lt]['Cost'], swap['Cost']))
    g.put('Units', d, {'Cost': 40}); g.put('Units', lt, {'Cost': 40 + swap['Cost']}); g.put('SpecializationAvailabilitiesJson', card['Id'], {'MaxAvailabilityXp0': 8})
    main = [r for r in rows('WeaponAmmunitionsJson', UnitId=d) if hud(r['WeaponId']) == 'M32K1 76mm']; kinds = sorted({r['AmmunitionId'] for r in main})
    ok(len(main) == 6 and len(kinds) == 3 and all(A[i]['GroundRange'] == 600.0 and A[i]['HUDName'].startswith('76mm') for i in kinds) and all(not any(A[i][k] for k in ('LowAltRange', 'HighAltRange')) for i in kinds),
       ('M41D: three 76 mm rounds at 1,200 m on both gun options', kinds))
    new = {}
    with g.scope('roc'):
        for i in kinds:
            if {r['UnitId'] for r in rows('WeaponAmmunitionsJson', AmmunitionId=i)} == {d}: new[i] = i; g.put('AmmunitionsJson', i, {'GroundRange': RANGE})
            else: new[i] = g.add('AmmunitionsJson', A[i], {'Name': 'ROC M41D ' + A[i]['Name'], 'GroundRange': RANGE})
    for r in main: g.put('WeaponAmmunitionsJson', r['Id'], {'AmmunitionId': new[r['AmmunitionId']]})
    ok(all(A[n]['GroundRange'] == RANGE and {r['UnitId'] for r in rows('WeaponAmmunitionsJson', AmmunitionId=n)} == {d} for n in new.values()) and all(A[i]['GroundRange'] == 600.0 for i, n in new.items() if n != i)
       and all({k for k in A[i] if A[i][k] != A[n][k]} == {'Id', 'Name', 'GroundRange'} for i, n in new.items() if n != i), ('M41D rounds 1,100 m, the PT-76 rounds unchanged', new))
    out['M41D'] = {'cost': U[d]['Cost'], 'cards': 8, 'ROCLT': U[lt]['Cost'], 'rounds': {A[n]['HUDName']: (n, A[n]['GroundRange'] * 2) for n in new.values()}}

    # 5. ASSC Stand-off
    s = by['ROC ASSC Stand-off']; men = rows('SquadMembersJson', UnitId=s); has = lambda n: [m for m in men if hud(m['SpecialWeaponId']) == n]
    kestrel = has('Kestrel ATGM')[0]['SpecialWeaponId']; (free,) = [m for m in men if not m['SpecialWeaponId']]; first, second = has('M320')
    ok((len(men), len(has('Kestrel ATGM'))) == (7, 4) and [r['Quantity'] for r in rows('WeaponAmmunitionsJson', UnitId=s, WeaponId=kestrel)] == [1], ('ASSC Stand-off before', [hud(m['SpecialWeaponId']) for m in men]))
    for m in (second, free): g.put('SquadMembersJson', m['Id'], {'SpecialWeaponId': kestrel})
    men = rows('SquadMembersJson', UnitId=s)
    ok((len(has('Kestrel ATGM')), len(has('M320')), len(men)) == (6, 1, 7) and U[s]['Cost'] == U[by['ROC ASSC']]['Cost'], ('ASSC Stand-off: 6 Kestrel ATGM, 1 M320', [hud(m['SpecialWeaponId']) for m in men]))
    out['ASSC Stand-off'] = {'men': [(hud(m['PrimaryWeaponId']), hud(m['SpecialWeaponId'])) for m in men], 'cost': U[s]['Cost']}

    # 6. SF Section, 7. Cheetah 105
    (card,) = rows('SpecializationAvailabilitiesJson', UnitId=by['ROC SF Section']); ok(U[card['UnitId']]['HUDName'] == 'SF Section' and card['MaxAvailabilityXp0'] == 4, ('SF Section cards before', card['MaxAvailabilityXp0']))
    g.put('SpecializationAvailabilitiesJson', card['Id'], {'MaxAvailabilityXp0': 3})
    (auto,) = [o for m in rows('ModificationsJson', UnitId=by['ROC Cheetah 105']) for o in rows('OptionsJson', ModificationId=m['Id']) if o['UIName'] == 'Experimental Autoloader']
    ok(auto['Cost'] == 40, ('Cheetah 105 autoloader before', auto['Cost'])); g.put('OptionsJson', auto['Id'], {'Cost': 20})
    out['SF Section'] = {'cards': 3}; out['Cheetah 105 autoloader'] = 20
    rec['osama_roc_cards_1228'] = out
    return out
