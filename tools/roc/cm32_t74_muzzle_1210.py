"""CM-32: the T74 fires from its own muzzle point, not the M2's barrel (Tim Gery 10 Dec 2026 09:0x #roc, option A: "the T74 on the CM32 uses
the wrong firing trajectory"; its round is already the vanilla M240 vehicle round 27, the tracers started at the M2 muzzle).
In battle the gun points come from the vanilla Stryker body prefab (US_STRYKER_ICV) main turret: weapon list index k uses its weapon point k.
The T74 rode at Order 0 (the M2's point, like the Dragoon's coax M240). Order 1 = the point vanilla turrets 27/28 use for the Javelin, so the
prefab has it (no IndexOutOfRange in SetupWeaponComponents). The tracers start at that spot on the side of the station, which may not line up
with the T74 on the CM-32 model. CM-33 and CM-34 unchanged."""
CARD, GUN, MAIN = 'ROC CM-32', 'T74', 'M2 Browning'


def apply(t, g, ok, rec):
    T, W, TW, U = t['TurretsJson'], t['WeaponsJson'], t['TurretWeaponsJson'], t['Units']
    uid = rec['roc']['cards'][CARD]['unit']
    ok(U[uid]['ModelFileName'] == U[22]['ModelFileName'] == 'US_STRYKER_ICV', (CARD, 'Stryker ICV body prefab'))
    ok([r['Order'] for r in TW.values() if r and r['TurretId'] == 27 and W[r['WeaponId']]['HUDName'].strip() == 'Javelin'] == [1],
       'vanilla Stryker M2 Javelin station uses weapon point 1')
    tids = {r['TurretId'] for r in t['TurretUnitsJson'].values() if r and r['UnitId'] == uid}
    mods = {m['Id'] for m in t['ModificationsJson'].values() if m and m['UnitId'] == uid}
    tids |= {o.get(f'Turret{i}Id') for o in t['OptionsJson'].values() if o and o.get('ModificationId') in mods for i in range(21)} - {None, 0}
    name = lambda r: W[r['WeaponId']]['HUDName'].strip()
    out = []
    for tid in sorted(tids):
        rows = sorted([r for r in TW.values() if r and r['TurretId'] == tid], key=lambda r: r['Order'])
        if sorted(name(r) for r in rows) != sorted([MAIN, GUN]): continue
        users = {r['UnitId'] for r in t['TurretUnitsJson'].values() if r and r['TurretId'] == tid}
        ok(users <= {uid}, (CARD, 'station row is the CM-32 own', tid, users))
        gun = [r for r in rows if name(r) == GUN][0]; m = [r for r in rows if name(r) == MAIN][0]
        ok(gun['Order'] == 0 and m['Order'] == 0, (CARD, tid, 'both on point 0 before'))
        g.put('TurretWeaponsJson', gun['Id'], {'Order': 1})
        after = [(name(r), TW[r['Id']]['Order']) for r in rows]
        ok(sorted(after) == [(MAIN, 0), (GUN, 1)], (CARD, tid, 'readback M2 0 / T74 1', after))
        out.append({'turret': tid, 'name': T[tid]['Name'], 'orders': after})
    ok(len(out) >= 1, (CARD, 'a station with M2 + T74', sorted(tids)))
    rec['roc']['cards'][CARD]['t74_muzzle'] = out
    return out
