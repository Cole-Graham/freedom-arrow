"""ROC changes (Tim Gery 21 Dec 2026 18:1x PST, #roc 1576878890939453490):
"1.For the M41D tank in the ROC specialization, if the "ROCLT" upgrade is selected and then the upgrade option is changed, the model and
statistics fail to display correctly. 2.Mobile AT Task Force loadout 4xT91 1xTOW-2A 2xMk19 3.The two M240 machine guns on the CM12 have been
replaced with two T74 machine guns; the specifications remain identical to the original M240s."

1. M41D weapon-package slot: the only slot in the game that mixes a unit-swap option (ROCLT, ReplaceUnitId 5077) with options that do not swap
   (default, Fire Control and Optics Upgrade: ReplaceUnitId 0). In vanilla, every option of a slot with a swap names a unit: the base option
   names the base unit itself (Buk M2 231 -> 231 / Buk M3 192; ROC Marines, ASSC and SF Section do the same). So the Arsenal kept the ROCLT
   model and stats after a switch back. Fix: the default and the Fire Control and Optics Upgrade options swap to the M41D itself. Their turret
   and optics fields stay. audit_swap_prices skips swaps to the own unit, so no price changes.
2. Mobile AT Task Force (ROC TOW-2A Team): 4 T91 + 1 T74 + 1 TOW-2A + 1 Mk19 -> 4 T91 + 1 TOW-2A + 2 Mk19. The T74 gunner becomes a second
   Mk19 crewman (a copy of the Mk19 crewman's fields). The T74 weapon and its 400 rounds go. The Mk19 keeps one ammo row of 192, as the vanilla
   Mk19 AGL team (2 Mk19, one row of 192). Still 7 men, so the transports do not change. Price unchanged (Tim gave none).
3. CM-12: the M240 coax becomes a T74 (2900044, the ROC copy of the M240: only Name and HUDName differ). The main turret now has M68A1 + 2 T74.
   One ammo row of 800 7.62x51mm for the T74, as vanilla units with two of one gun (Humvee TOW-2: 2 M240, one row of 200). The M2 on the cupola
   stays. Price unchanged.
Runs last in the ROC scope: it adds no row."""
M41D, ROCLT, MAT, CM12 = 'ROC M41D', 'ROC ROCLT', 'ROC TOW-2A Team', 'ROC CM-12'
M240, T74, MK19 = 27, 2900044, 75


def apply(t, g, ok, rec):
    U, W, O = t['Units'], t['WeaponsJson'], t['OptionsJson']
    rows = lambda tab, **kw: sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])
    hud = lambda w: W[w]['HUDName'].strip() if w else None
    def unit(n):
        (u,) = [i for i, x in U.items() if x and x.get('Name') == n]
        return u
    out = {}

    # 1. M41D: every weapon-package option names a unit
    u, lt = unit(M41D), unit(ROCLT)
    (slot,) = [m for m in rows('ModificationsJson', UnitId=u) if m['UIName'] == 'Custom_Slot_Weapon_package']
    opts = sorted(rows('OptionsJson', ModificationId=slot['Id']), key=lambda o: o['Order'])
    ok([(o['UIName'], o.get('ReplaceUnitId') or 0) for o in opts][1:] == [('Fire Control and Optics Upgrade', 0), ('ROCLT', lt)]
       and opts[0].get('IsDefault') and not (opts[0].get('ReplaceUnitId') or 0), (M41D, 'before: default and FCO do not swap, ROCLT swaps', [(o['Id'], o.get('ReplaceUnitId')) for o in opts]))
    keep = {o['Id']: {k: v for k, v in o.items() if k != 'ReplaceUnitId'} for o in opts}
    for o in opts[:2]: g.put('OptionsJson', o['Id'], {'ReplaceUnitId': u})
    opts = sorted(rows('OptionsJson', ModificationId=slot['Id']), key=lambda o: o['Order'])
    ok([o['ReplaceUnitId'] for o in opts] == [u, u, lt] and all({k: v for k, v in o.items() if k != 'ReplaceUnitId'} == keep[o['Id']] for o in opts)
       and not any(o.get('ReplaceUnitName') for o in opts[:2]), (M41D, 'readback: options swap to M41D, M41D, ROCLT; nothing else changed'))
    out[M41D] = {'unit': u, 'options': [(o['Id'], o['UIName'], o['ReplaceUnitId']) for o in opts]}

    # 2. Mobile AT Task Force: 4 T91 + 1 TOW-2A + 2 Mk19
    u = unit(MAT); cost = U[u]['Cost']
    kit = lambda: sorted(hud(m['PrimaryWeaponId']) for m in rows('SquadMembersJson', UnitId=u))
    ok(kit() == sorted(['T91'] * 4 + ['T74', 'TOW-2A', 'Mk19 AGL']) and U[u]['HUDName'] == 'Mobile AT Task Force'
       and not any(m['SpecialWeaponId'] for m in rows('SquadMembersJson', UnitId=u)), (MAT, 'before: 4 T91, T74, TOW-2A, Mk19', kit()))
    (gun,) = [m for m in rows('SquadMembersJson', UnitId=u) if hud(m['PrimaryWeaponId']) == 'T74']
    (agl,) = [m for m in rows('SquadMembersJson', UnitId=u) if m['PrimaryWeaponId'] == MK19]
    t74 = gun['PrimaryWeaponId']
    g.put('SquadMembersJson', gun['Id'], {k: v for k, v in agl.items() if k != 'Id'})
    (sw,) = rows('SquadWeaponsJson', UnitId=u, WeaponId=t74); (wa,) = rows('WeaponAmmunitionsJson', UnitId=u, WeaponId=t74)
    g.remove('SquadWeaponsJson', sw['Id']); g.remove('WeaponAmmunitionsJson', wa['Id'])
    for i, r in enumerate(rows('SquadWeaponsJson', UnitId=u)):
        if r['Order'] != i: g.put('SquadWeaponsJson', r['Id'], {'Order': i})
    ok(kit() == sorted(['T91'] * 4 + ['TOW-2A', 'Mk19 AGL', 'Mk19 AGL']) and U[u]['Cost'] == cost
       and [hud(r['WeaponId']) for r in sorted(rows('SquadWeaponsJson', UnitId=u), key=lambda r: r['Order'])] == ['T91', 'TOW-2A', 'Mk19 AGL']
       and [r['Order'] for r in sorted(rows('SquadWeaponsJson', UnitId=u), key=lambda r: r['Order'])] == [0, 1, 2]
       and [(hud(r['WeaponId']), r['Quantity']) for r in rows('WeaponAmmunitionsJson', UnitId=u)] == [('T91', 267), ('TOW-2A', 6), ('Mk19 AGL', 192)],
       (MAT, 'readback: 4 T91, TOW-2A, 2 Mk19; ammo T91 267, TOW-2A 6, Mk19 192', kit()))
    out[MAT] = {'unit': u, 'card': U[u]['HUDName'], 'men': kit(), 'cost': cost,
                'ammo': [(hud(r['WeaponId']), r['Quantity']) for r in rows('WeaponAmmunitionsJson', UnitId=u)]}

    # 3. CM-12: two T74
    u = unit(CM12); cost = U[u]['Cost']
    ok({k: v for k, v in W[M240].items() if k not in ('Id', 'Name', 'HUDName')} == {k: v for k, v in W[T74].items() if k not in ('Id', 'Name', 'HUDName')}
       and hud(T74) == 'T74', (CM12, 'T74 = M240 but for the name'))
    (mt,) = [tu['TurretId'] for tu in rows('TurretUnitsJson', UnitId=u) if any(r['WeaponId'] == M240 for r in rows('TurretWeaponsJson', TurretId=tu['TurretId']))]
    ok([hud(r['WeaponId']) for r in rows('TurretWeaponsJson', TurretId=mt)] == ['M68A1 105mm', 'M240', 'T74']
       and [r['Quantity'] for r in rows('WeaponAmmunitionsJson', UnitId=u, WeaponId=M240)] == [800]
       and [r['Quantity'] for r in rows('WeaponAmmunitionsJson', UnitId=u, WeaponId=T74)] == [800], (CM12, 'before: M68A1 + M240 + T74, 800 rounds each'))
    (coax,) = rows('TurretWeaponsJson', TurretId=mt, WeaponId=M240)
    g.put('TurretWeaponsJson', coax['Id'], {'WeaponId': T74})
    g.remove('WeaponAmmunitionsJson', rows('WeaponAmmunitionsJson', UnitId=u, WeaponId=M240)[0]['Id'])
    guns = [hud(r['WeaponId']) for tu in rows('TurretUnitsJson', UnitId=u) for r in rows('TurretWeaponsJson', TurretId=tu['TurretId'])]
    ok(guns == ['M68A1 105mm', 'T74', 'T74', 'M2 Browning'] and U[u]['Cost'] == cost and not rows('WeaponAmmunitionsJson', UnitId=u, WeaponId=M240)
       and [r['Quantity'] for r in rows('WeaponAmmunitionsJson', UnitId=u, WeaponId=T74)] == [800], (CM12, 'readback: M68A1, 2 T74, M2; T74 800 rounds', guns))
    out[CM12] = {'unit': u, 'guns': guns, 't74_rounds': 800, 'cost': cost}
    rec['roc_tim_1221'] = out
    return out
