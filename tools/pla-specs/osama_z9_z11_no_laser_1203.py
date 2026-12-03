"""No laser designator on the Z-9WA Recon and Z-11WB (Osama 3 Dec 2026 05:5x PST, thread 1567745029781454889: "Z-9 z-11 remove laser").
Both use ability 84 'ECM Heli 05 +Laser Mi24K' (ECM 0.95, 15 flares, laser 1500). Their UnitAbilities rows are re-linked to 23
'ECM Heli 05 Default', the same ECM and flares without the laser, which the Z-9WA 941 and Z-9 1107 already use (ability-row reuse rule)."""
ROWS = {2017415: (1133, 'Z-9WA Recon'), 2018806: (942, 'Z-11WB')}
OLD, NEW = 84, 23
SAME = ('ECMAccuracyMultiplier', 'DecoyQuantity', 'DecoyAccuracyMultiplier', 'DecoyDuration', 'DecoyCooldown', 'DecoySupplyCost', 'DecoyResupplyTime', 'SneakCoverBonus')


def apply(t, g, ok, rec):
    U, UA, AB = t['Units'], t['UnitAbilitiesJson'], t['AbilitiesJson']
    ok(AB[OLD]['IsLaserDesignator'] and not AB[NEW]['IsLaserDesignator'] and AB[NEW]['IsDefault'] and all(AB[OLD].get(k) == AB[NEW].get(k) for k in SAME), 'ability 23 = 84 without the laser')
    out = {}
    for rid, (uid, name) in ROWS.items():
        r = UA.get(rid)
        ok(r and r['UnitId'] == uid and r['AbilityId'] == OLD and U[uid]['HUDName'].strip() == name, (name, rid, r))
        g.put('UnitAbilitiesJson', rid, {'AbilityId': NEW})
        ok(not any(x and x['UnitId'] == uid and AB[x['AbilityId']].get('IsLaserDesignator') for x in UA.values()), (name, 'no laser left'))
        out[name] = f'{OLD} -> {NEW}'
    rec['osama_z9_z11_no_laser_1203'] = out
    print('Z-9/Z-11 NO LASER 1203', out)
