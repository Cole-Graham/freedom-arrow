"""Weapons on plane mounts without a model never merge (Lateralus 29 Dec 2026, thread 1568104480459722894: "For some reason the MAKO no longer fires").

Cause: since 27 Dec (osama_f35_sidewinders_1227) the F-35 carry both AMRAAM, and the Sidewinder pair, on bay mounts without a model. The weapons there were the game's normal ones, with CanBeMerged on. At spawn the game joins
mergeable weapons with the same round (UnitEcsBuilder.CombinePylonsOnAircraft); for a mount without a model it finds no weapon points and stops with "Weapon merge for unit=F-35A failed". By then it has already joined the two
bays when they carry the same weapon and has destroyed their mounts, but the list of mounts is not replaced: each launch then fails in WeaponShellSpawnData.GetShellSpawnPosition, so the weapon never fires.
Logs: 24 matches with an F-35 before the change, no error; after it nearly every one, in live 0.9.16b and 0.9.16c too.
Fix: such a mount gets its own copy of the weapon with CanBeMerged off, as the game's own armed bay mounts without a model have (Tu-142 RBK-250, B-2 AGM-181A, B-1 AGM-86B). Rounds, counts, prices and options are unchanged.
For all planes, so the British and Dutch F-35 of the previews are covered. Runs after every section that makes loadouts; the new rows come last. check() stops the build when a plane option uses such a mount with a mergeable weapon."""
PLANE = 16
SLOTS = [f'Turret{n}Id' for n in range(21)]


def mounts(t):
    """{turret: units} of the mounts without a model, with a mergeable weapon, that a plane's option uses"""
    U, T, W, M = t['Units'], t['TurretsJson'], t['WeaponsJson'], t['ModificationsJson']
    armed = {}
    for r in t['TurretWeaponsJson'].values():
        if r and T.get(r['TurretId']) and not T[r['TurretId']].get('ModelFileName') and W[r['WeaponId']]['CanBeMerged']: armed.setdefault(r['TurretId'], []).append(r['WeaponId'])
    out = {}
    for o in t['OptionsJson'].values():
        m = o and M.get(o['ModificationId'])
        if m and U.get(m['UnitId']) and U[m['UnitId']]['Type'] == PLANE:
            for k in SLOTS:
                if o.get(k) in armed: out.setdefault(o[k], set()).add(m['UnitId'])
    return out


def apply(t, g, ok, rec):
    U, W = t['Units'], t['WeaponsJson']; copies, out = {}, {}
    for turret, units in sorted(mounts(t).items()):
        for link in sorted((r for r in t['TurretWeaponsJson'].values() if r and r['TurretId'] == turret), key=lambda r: r['Id']):
            old = link['WeaponId']
            if not W[old]['CanBeMerged']: continue
            if old not in copies: copies[old] = g.add('WeaponsJson', W[old], {'Name': W[old]['Name'].strip() + ' NoMerge', 'CanBeMerged': False})
            new = copies[old]; g.put('TurretWeaponsJson', link['Id'], {'WeaponId': new})
            for u in sorted(units):
                rows = [r for r in sorted(t['WeaponAmmunitionsJson'].values(), key=lambda r: r['Id'] if r else 0) if r and r['UnitId'] == u]
                if any(r['WeaponId'] == new for r in rows): continue
                mine = [r for r in rows if r['WeaponId'] == old]; ok(mine, (U[u]['HUDName'], 'has rounds for', W[old]['Name']))
                for r in mine: g.add('WeaponAmmunitionsJson', r, {'WeaponId': new})
                out.setdefault(U[u]['Name'], []).append(W[new]['Name'])
    ok(copies, 'the F-35 bay mounts are found')
    rec['bay_mount_merge_1229'] = {'weapons': {str(k): v for k, v in copies.items()}, 'planes': out}
    return {**rec['bay_mount_merge_1229'], 'checked': check(t, ok)}


def check(t, ok):
    left = mounts(t); ok(not left, ('plane mounts without a model need a weapon with CanBeMerged off, or the plane cannot fire (bay_mount_merge_1229.py)', left)); return True
