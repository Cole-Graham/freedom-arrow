"""Helicopter air-to-air missiles aim in 1 to 2 s, never 0 (Lateralus 1 Jan 2027, thread 1568104480459722894: "some Chinese helicopters have 0 second aim time on their air-to-air missiles, it should be 1-2 s").
Cause: PL-5E, PL-9 and PL-10 were made from the plane launchers, which have no aim time. The fixes of 13 and 20 Dec (lateralus_heli_aam_1213.py, osama_heli_aam_1220.py) gave them the helicopter reload but kept the 0 s.
A rule, not a list: each launcher of a helicopter whose seeking missiles hit aircraft only. All others had 1 to 2 s already, in every country. Runs on the final tables.

Rounds of their own (13:06: "they should have seperate ammo from the airplane ammo, because planes and helicopters have different standards in vanilla BA for some stats"). The three shared one round with the planes. Each of those
is a copy of a base-game plane missile that also has a helicopter round: the helicopters get a copy that takes each value in which that helicopter round differs from its plane round. Damage, fuse, name and icon stay, and so does
the plane round. Their launchers also turn the nose to the target (HasPriorityOnChassis), as every helicopter launcher of the base game does and no plane launcher: these rounds leave straight ahead and cannot turn before ignition."""
from shorad_aim_1231 import carriers
AIM, HELI = (1.0, 2.0), 8
ROUNDS = {2016381: ('PL-10', 59, 398), 2016975: ('PL-9', 158, 734), 2017060: ('PL-5E', 165, 399)}   # our plane round: base-game plane round it copies (AIM-9, R-73, R-60), helicopter round of the same missile
LOOK = {'Id', 'Name', 'HUDName', 'HUDIcon', 'ModelFileName', 'RadioFuseDistance', 'VfxCountPerShotMax'}


def own_rounds(t, g, ok, mine, heli):
    U, W, A, WA, out = t['Units'], t['WeaponsJson'], t['AmmunitionsJson'], t['WeaponAmmunitionsJson'], {}
    for a, (name, plane, rotor) in ROUNDS.items():
        ok(A[a]['HUDName'] == name and not (off := {k for k in A[a] if A[a][k] != A[plane][k]} - LOOK), (name, 'the plane round of the base game', off))
        new = {k: A[rotor][k] for k in A[plane] if A[plane][k] != A[rotor][k] and k not in LOOK}
        ok({'SupplyCost', 'ResupplyTime', 'MinimalRange', 'HighAltRange', 'MuzzleVelocity', 'Acceleration'} <= set(new), (name, 'what a helicopter round has of its own', sorted(new)))
        rows = [r for r in WA.values() if r and r['AmmunitionId'] == a and r['WeaponId'] in mine]; ok(rows and all(U[r['UnitId']]['Type'] == HELI for r in rows if U.get(r['UnitId'])), (name, 'helicopter rows', len(rows)))
        i = g.add('AmmunitionsJson', A[a], {**new, 'Name': A[a]['Name'].strip() + ' heli'}); heli['ammo'][str(i)] = A[i]['LowAltRange']
        for r in rows: g.put('WeaponAmmunitionsJson', r['Id'], {'AmmunitionId': i})
        out[i] = (name, {k: (A[a][k], v) for k, v in new.items()})
    for i in mine:
        if not W[i]['HasPriorityOnChassis']: g.put('WeaponsJson', i, {'HasPriorityOnChassis': True})
    both = {}
    for r in WA.values():
        if r and U.get(r['UnitId']) and (r['WeaponId'] in mine or U[r['UnitId']]['Type'] == 16): both.setdefault(r['AmmunitionId'], set()).add(U[r['UnitId']]['Type'])
    ok(not (bad := [A[i]['HUDName'] for i, x in both.items() if x == {HELI, 16}]), ('no air-to-air round shared by planes and helicopters', bad))
    return out


def apply(t, g, ok, rec, heli):
    U, W, A = t['Units'], t['WeaponsJson'], t['AmmunitionsJson']; on, rounds, done = carriers(t), {}, {}
    for r in t['WeaponAmmunitionsJson'].values():
        if r and A.get(r['AmmunitionId']): rounds.setdefault(r['WeaponId'], []).append(A[r['AmmunitionId']])
    mine = {}
    for i, units in on.items():
        units = {u for u in units if U.get(u)}
        if W.get(i) and rounds.get(i) and any(U[u]['Type'] == HELI for u in units) and all(a['Seeker'] and a['GroundRange'] <= 0 and max(a['LowAltRange'], a['HighAltRange']) > 0 for a in rounds[i]): mine[i] = units
    for i, units in sorted(mine.items()):
        if (W[i]['AimTimeMin'], W[i]['AimTimeMax']) != (0.0, 0.0): continue
        ok({U[u]['Type'] for u in units} == {HELI}, (i, W[i]['HUDName'], 'carried by helicopters only: a plane needs its own row'))
        g.put('WeaponsJson', i, dict(zip(('AimTimeMin', 'AimTimeMax'), AIM))); done[i] = (W[i]['HUDName'].strip(), sorted({U[u]['HUDName'].strip() for u in units}))
    ok(len(mine) >= 25 and all((W[i]['AimTimeMin'], W[i]['AimTimeMax']) == AIM for i in mine), ('every helicopter air-to-air missile aims in 1 to 2 s', len(mine), {i: (W[i]['HUDName'], W[i]['AimTimeMin'], W[i]['AimTimeMax']) for i in mine if (W[i]['AimTimeMin'], W[i]['AimTimeMax']) != AIM}))
    own = own_rounds(t, g, ok, mine, heli); rec['heli_aam_aim_0101'] = {'aim': {str(i): x for i, x in done.items()}, 'rounds': {str(i): x for i, x in own.items()}}
    return {'launchers': len(mine), 'changed': done, 'rounds': own}
