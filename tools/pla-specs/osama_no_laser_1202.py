"""No laser designator on ZBD-251, ZSD-251, PLZ-10 and PLZ-25 (Osama 2 Dec 2026 22:4x PST, thread 1567745029781454889:
"Zbd-251 and zsd-251 should not have it. Plz mortars shouldn't have it either."). Each unit's UnitAbilities row is re-linked to the
existing row with the same values minus the laser (ability-row reuse rule; no new ability row):
- ZBD-251 1056 / ZSD-251 6011: 2010731 'PLA ZBD-251 AbilitiesJson' (laser 1500 + smoke x1 2000194 + supply 250) -> 2000212
  'Smoke x1 Supply Light  Default' (same smoke, same resupply). APS rows unchanged.
- PLZ-10 1409 / PLZ-25 1408: 27 'Laser Smoke x1 Default' (laser 1500 + smoke x1 268) -> 5 'Smoke x1 NoModel Default'."""
ROWS = {2010732: (1056, 'ZBD-251', 2010731, 2000212), 3000009: (6011, 'ZSD-251', 2010731, 2000212),
        2020632: (1409, 'PLZ-10', 27, 5), 2020591: (1408, 'PLZ-25', 27, 5)}
SAME = ('IsSmoke', 'SmokeAmmunitionId', 'SmokeAmmunitionQuantity', 'SmokeCooldown', 'IsResupplyAbility', 'ResupplyRadius', 'CanHeal',
        'CanResupply', 'ResupplyPoints', 'CanWorkOnMove', 'SupplyTargetsMask', 'SneakCoverBonus', 'SneakVehicleSpeedMultiplier')


def apply(t, g, ok, rec):
    U, UA, AB = t['Units'], t['UnitAbilitiesJson'], t['AbilitiesJson']
    out = {}
    mods = {m['Id']: m['UnitId'] for m in t['ModificationsJson'].values()}; opts = []
    for rid, (uid, name, old, new) in ROWS.items():
        r = UA.get(rid)
        ok(r and r['UnitId'] == uid and r['AbilityId'] == old and U[uid]['HUDName'].strip() == name, (name, rid, r))
        ok(AB[old]['IsLaserDesignator'] and not AB[new]['IsLaserDesignator'] and AB[new]['IsDefault']
           and all(AB[old].get(k) == AB[new].get(k) for k in SAME), (name, 'replacement row keeps everything but the laser', old, new))
        g.put('UnitAbilitiesJson', rid, {'AbilityId': new})
        # 0.9.11-dev.1 (build 454 audit_mp_equipment): the unit's loadout options name the ability row too (ZBD-251 options 31043/31044,
        # Ability1Id 2010731); an option ability without a unit link is an MP equipment fault, so they follow the unit to the new row.
        for o in t['OptionsJson'].values():
            if mods.get(o['ModificationId']) != uid: continue
            for k in ('Ability1Id', 'Ability2Id', 'Ability3Id'):
                if o.get(k) == old: g.put('OptionsJson', o['Id'], {k: new}); opts.append(f"{name} option {o['Id']} {k}")
        ok(not any(x and x['UnitId'] == uid and AB[x['AbilityId']].get('IsLaserDesignator') for x in UA.values()), (name, 'no laser left'))
        out[name] = f'{old} -> {new}'
    out['options'] = opts
    rec['osama_no_laser_1202'] = out
    print('NO LASER 1202', out)
