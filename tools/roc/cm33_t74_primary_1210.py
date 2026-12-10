"""CM-33: T74 is the turret's main gun, T91 AGL second (Tim Gery 10 Dec 2026 08:4x #roc: "Is it possible to reconfigure the CM33 so that the
T91 grenade machine gun becomes the secondary weapon, and the T74 machine gun becomes the primary weapon?").
The game keeps one active gun per turret: the lowest TurretWeapons.WeaponPriority wins (TargetUpdateSystem.TrySetAsActiveWeapon, build
27085931). The other gun is moved onto the active gun's target and drops it if its round cannot reach it. When the active gun has no
target (for example beyond the T74's 600 m), the other gun takes over. Only the CM-33's own station rows change; the CM-32 and CM-34 keep theirs."""
CARD = 'ROC CM-33'
MAIN, SECOND = 'T74', 'T91 40mm AGL'


def apply(t, g, ok, rec):
    T, W, TW = t['TurretsJson'], t['WeaponsJson'], t['TurretWeaponsJson']
    uid = rec['roc']['cards'][CARD]['unit']
    tids = {r['TurretId'] for r in t['TurretUnitsJson'].values() if r and r['UnitId'] == uid}
    mods = {m['Id'] for m in t['ModificationsJson'].values() if m and m['UnitId'] == uid}
    tids |= {o.get(f'Turret{i}Id') for o in t['OptionsJson'].values() if o and o.get('ModificationId') in mods for i in range(21)} - {None, 0}
    name = lambda r: W[r['WeaponId']]['HUDName'].strip()
    out = []
    for tid in sorted(tids):
        rows = sorted([r for r in TW.values() if r and r['TurretId'] == tid], key=lambda r: r['Order'])
        guns = {name(r): r for r in rows}
        if MAIN not in guns or SECOND not in guns: continue
        users = {r['UnitId'] for r in t['TurretUnitsJson'].values() if r and r['TurretId'] == tid}
        ok(users <= {uid}, (CARD, 'station row is the CM-33 own', tid, users))
        m, s = guns[MAIN], guns[SECOND]
        before = (s['WeaponPriority'], m['WeaponPriority'])
        g.put('TurretWeaponsJson', m['Id'], {'WeaponPriority': 0})
        g.put('TurretWeaponsJson', s['Id'], {'WeaponPriority': 1})
        ok(TW[m['Id']]['WeaponPriority'] == 0 and TW[s['Id']]['WeaponPriority'] == 1, (CARD, tid, 'readback T74 0 / T91 1'))
        out.append({'turret': tid, 'name': T[tid]['Name'], 'T91,T74 before': before, 'after': (1, 0), 'orders': [(name(r), r['Order']) for r in rows]})
    ok(len(out) >= 1, (CARD, 'a station with T91 + T74', sorted(tids)))
    for c in ('ROC CM-32', 'ROC CM-34'):
        cu = rec['roc']['cards'][c]['unit']
        ok(not any(o['turret'] in {r['TurretId'] for r in t['TurretUnitsJson'].values() if r and r['UnitId'] == cu} for o in out), (c, 'untouched'))
    rec['roc']['cards'][CARD]['t74_primary'] = out
    return out
