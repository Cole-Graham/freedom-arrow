"""Tracked Rapier, both cards, and Skyranger 30, both cards (Osama 1 Jan 2027, Virgil V1005). All four are dev only.
Tracked Rapier (7036 radar, 7625 TOTE): "tracked rapier should be 1800 high alt and 2200 low alt", "can engage missiles", "please fix tracked rapier speed", "Tracked rapier tote should get a special sensor, is it EOTS? so its like SA but it can't be SEADED".
- Reach 2,000 / 1,000 -> 2,200 m low and 1,800 m high, the base game's RBS 70 Bolid. The flight carries 4,700 m in a straight line (docs/engine/missile-flight.md), so it stays.
- Both hit SEAD and cruise missiles too (TargetType 24 -> 792, the AIM-9 of the SLAMRAAM).
- TOTE: the missile is guided from the vehicle (seeker 100, takes the target again, as the Bolid). Still no radar: nothing for an anti-radar missile. The game has no table field for a thermal tracker (SensorType is in no table).
- Speed: an option's mobility wins over the unit's (docs/engine/cargo-capacity.md), and both armour options named the base game's HMMWV rows, so changing the unit's rows alone does nothing. One row of our own = the M548A3's tracks in every number, on the unit and on both options; the "Slow"
  row leaves. The add-on armour no longer slows it: the M548A3 has one speed. Sound of the M548A3 (M113).
Skyranger 30 (7082, 7252): "skyranger 30 should be the same as the pgl-625 stat wise": gun, round, missile launcher and missile have the PGL-625's number in every field; names, pictures, models, sounds and effects stay. Its radar row, 170 points. The hull stays the Boxer's.
  The Hunter AD had the same rows and keeps the old numbers in copies."""
RAPIER, TOTE, SKY, PGL, HUNTER, M548 = 'TEST UK Tracked Rapier', 'UK Tracked Rapier TOTE', ('DE Skyranger 30', 'DE Skyranger 30 v2'), 'PLA PGL-625', 'SG Hunter AD', 'M548A3 '
LOOK = {'Id', 'Name', 'HUDName', 'HUDIcon', 'HUDMultiplier', 'UiOptions', 'ModelFileName', 'AudioPreset', 'FXPreset', 'VfxCountPerShot', 'VfxCountPerShotMax', 'IsDefault'}
RAPIER_REACH = {'LowAltRange': 1100.0, 'HighAltRange': 900.0, 'TargetType': 792}


def apply(t, g, ok, rec):
    from lynx_spaag_dps_1124 import rof
    U, W, A, AB, MB, O = (t[k] for k in ('Units', 'WeaponsJson', 'AmmunitionsJson', 'AbilitiesJson', 'MobilityJson', 'OptionsJson')); by = {u['Name']: i for i, u in U.items() if u}; out = {}
    rows = lambda tab, **kw: sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])
    options = lambda u: [o for m in rows('ModificationsJson', UnitId=u) for o in rows('OptionsJson', ModificationId=m['Id'])]
    load = lambda u: {k: (r['WeaponId'], r['AmmunitionId'], r['Quantity'], r['Id']) for r in rows('WeaponAmmunitionsJson', UnitId=u) for k in ['missile' if W[r['WeaponId']]['Type'] == 86 else 'gun']}
    if any(n not in by for n in (RAPIER, TOTE, *SKY)): return 'no dev cards'   # a release has no TOTE and no card for the others

    # Tracked Rapier
    bolid = next(a for a in A.values() if a and a['Name'] == 'Missile AA RBS70 Bolid Vehicles'); tracks, = [r['MobilityId'] for r in rows('UnitPropulsionsJson', UnitId=by[M548])]; pair = [by[RAPIER], by[TOTE]]
    old = {r['MobilityId'] for u in pair for r in rows('UnitPropulsionsJson', UnitId=u)}; ok(len(old) == 2 and {r['UnitId'] for m in old for r in rows('UnitPropulsionsJson', MobilityId=m)} == set(pair), 'the Rapiers share two speed rows, nobody else has them'); keep = min(old)
    g.put('MobilityJson', keep, {**{k: v for k, v in MB[tracks].items() if k != 'Id'}, 'Name': 'Tracks Tracked Rapier'})
    for u in pair:
        a, b = rows('UnitPropulsionsJson', UnitId=u); ok((a['MobilityId'], b['MobilityId']) == (keep, max(old)), 'speed rows'); g.remove('UnitPropulsionsJson', b['Id']); r = load(u)['missile'][1]; ok((A[r]['LowAltRange'], A[r]['HighAltRange'], A[r]['TargetType']) == (1000.0, 500.0, 24) and rows('WeaponAmmunitionsJson', AmmunitionId=r)[1:] == [], ('Rapier round before', r))
        was = [o['MobilityId'] for o in options(u) if o['MobilityId']]; ok([MB[m]['MaxSpeedRoad'] for m in was] == [115.0, 100.0], ('both armour options bring a HMMWV speed', was))
        for o in options(u):
            if o['MobilityId']: g.put('OptionsJson', o['Id'], {'MobilityId': keep})
        g.put('AmmunitionsJson', r, {**RAPIER_REACH, **({'Seeker': bolid['Seeker'], 'CanReaquire': True} if u == by[TOTE] else {})}); g.put('Units', u, {'AudioPreset': U[by[M548]]['AudioPreset']})
        radar = [AB[x] for x in {r_['AbilityId'] for r_ in rows('UnitAbilitiesJson', UnitId=u)} | {o[f'Ability{i}Id'] for o in options(u) for i in (1, 2, 3) if o.get(f'Ability{i}Id')} if AB[x]['IsRadar']]
        ok(len(radar) == (u == by[RAPIER]), (U[u]['Name'], 'radar', [x['Name'] for x in radar])); ok([A[r][k] for k in ('LowAltRange', 'HighAltRange', 'Seeker', 'MaxSeekerDistance', 'CanReaquire')] == [bolid[k] for k in ('LowAltRange', 'HighAltRange', 'Seeker')] + [2500.0 if radar else bolid['MaxSeekerDistance'], True], (U[u]['Name'], 'guided as the Bolid'))
        ok({o['MobilityId'] for o in options(u) if o['MobilityId']} == {keep} == {r_['MobilityId'] for r_ in rows('UnitPropulsionsJson', UnitId=u)} and all(MB[keep][k] == v for k, v in MB[tracks].items() if k not in ('Id', 'Name')), 'the M548A3 speed in every number'); ok(A[r]['MuzzleVelocity'] * 2 + .5 * A[r]['Acceleration'] * 4 + 3.5 * A[r]['MaxSpeed'] > 1650, 'flight longer than the reach')
        out[U[u]['HUDName']] = {'round': r, 'low_m': round(2 * A[r]['LowAltRange'] * (radar[0]['RadarLowAltWeaponRangeModifier'] if radar else 1)), 'high_m': round(2 * A[r]['HighAltRange']), 'road': MB[keep]['MaxSpeedRoad'], 'cost': U[u]['Cost']}
    g.remove('MobilityJson', max(old))

    # Skyranger 30
    pgl, sky, hunter = by[PGL], [by[n] for n in SKY], by.get(HUNTER); like, have = load(pgl), load(sky[0]); ok(load(sky[1]).keys() == have.keys() == like.keys() and all(load(sky[1])[k][:3] == have[k][:3] for k in have), 'both cards fire the same')
    frozen = {(tab, i): dict(t[tab][i]) for k in like for tab, i in (('WeaponsJson', like[k][0]), ('AmmunitionsJson', like[k][1]))}; stinger = have['missile'][1]; frozen['AmmunitionsJson', stinger] = dict(A[stinger])
    dps = lambda w, a: round(rof(W[w], False) * A[a]['Damage'], 2); before = {'gun_dps_without_reload': dps(*have['gun'][:2]), 'gun_dps_with_reload': round(rof(W[have['gun'][0]], True) * A[have['gun'][1]]['Damage'], 2)}
    if hunter:
        mine = load(hunter); ok(all(mine[k][:2] == have[k][:2] for k in have), 'the Hunter AD fires the same rows'); copy = {have[k][0]: g.add('WeaponsJson', W[have[k][0]], {'Name': W[have[k][0]]['Name'] + ' Hunter AD'}) for k in have}; ahead = g.add('AmmunitionsJson', A[have['gun'][1]], {'Name': A[have['gun'][1]]['Name'] + ' Hunter AD'})
        for k in mine: g.put('WeaponAmmunitionsJson', mine[k][3], {'WeaponId': copy[have[k][0]], **({'AmmunitionId': ahead} if k == 'gun' else {})})
        r, = rows('TurretUnitsJson', UnitId=hunter); mount = g.add('TurretsJson', t['TurretsJson'][r['TurretId']], {'Name': 'MainTurret Hunter AD'})
        for w in rows('TurretWeaponsJson', TurretId=r['TurretId']): g.add('TurretWeaponsJson', w, {'TurretId': mount, 'WeaponId': copy[w['WeaponId']]})
        for o in options(hunter):
            if o['Turret0Id'] == r['TurretId']: g.put('OptionsJson', o['Id'], {'Turret0Id': mount})
        g.put('TurretUnitsJson', r['Id'], {'TurretId': mount}); ok({o['Turret0Id'] for o in options(hunter) if o['Turret0Id']} == {mount} and {x['WeaponId'] for x in rows('TurretWeaponsJson', TurretId=mount)} == set(copy.values()) == {x[0] for x in load(hunter).values()}, 'the Hunter AD on its own turret')
        out['Hunter AD'] = {'weapons': list(copy.values()), 'round': ahead}
    missile = g.add('AmmunitionsJson', A[stinger], {'Name': 'NLDE Fliegerfaust 2 Stinger Skyranger 30'}); changed = {}
    for k, tab, i, src in (('gun', 'WeaponsJson', have['gun'][0], like['gun'][0]), ('gun round', 'AmmunitionsJson', have['gun'][1], like['gun'][1]), ('launcher', 'WeaponsJson', have['missile'][0], like['missile'][0]), ('missile', 'AmmunitionsJson', missile, like['missile'][1])):
        a, b = t[tab][i], t[tab][src]; d = {f: b.get(f) if b.get(f) is not None else type(a[f])() for f in set(a) | set(b) if f not in LOOK and (a.get(f) or 0) != (b.get(f) or 0)}; changed[k] = {f: [a.get(f), v] for f, v in sorted(d.items())}; g.put(tab, i, d)
        ok(all((t[tab][i].get(f) or 0) == (b.get(f) or 0) for f in set(t[tab][i]) | set(b) if f not in LOOK), (k, 'the PGL-625 in every number'))
    radar, = [r['AbilityId'] for r in rows('UnitAbilitiesJson', UnitId=pgl)]; eye = lambda u: {k: v for k, v in t['SensorsJson'][rows('SensorUnitsJson', UnitId=u)[0]['SensorId']].items() if k not in LOOK}
    for u in sky:
        mine = load(u); own, = [r for r in rows('UnitAbilitiesJson', UnitId=u) if AB[r['AbilityId']]['IsRadar']]
        for o in options(u):
            for i in (1, 2, 3):
                if o.get(f'Ability{i}Id') == own['AbilityId']: g.put('OptionsJson', o['Id'], {f'Ability{i}Id': radar})
        g.put('UnitAbilitiesJson', own['Id'], {'AbilityId': radar}); g.put('Units', u, {'Cost': U[pgl]['Cost']})
        for k in mine: g.put('WeaponAmmunitionsJson', mine[k][3], {'Quantity': like[k][2], **({'AmmunitionId': missile} if k == 'missile' else {})})
        named = {o[f'Ability{i}Id'] for o in options(u) for i in (1, 2, 3) if o.get(f'Ability{i}Id')}; ok({x for x in named if AB[x]['IsRadar']} == {radar} and named <= {r['AbilityId'] for r in rows('UnitAbilitiesJson', UnitId=u)}, 'the radar of the PGL-625'); ok(eye(u) == eye(pgl) and U[u]['Cost'] == 170 and [load(u)[k][2] for k in like] == [like[k][2] for k in like], (U[u]['Name'], 'sight, price, rounds carried'))
        ok(all(len(rows('UnitAbilitiesJson', UnitId=u, AbilityId=x)) == 1 for x in named), 'no ability twice')
    import json; from lynx_spaag_dps_1124 import CFG
    listed = json.load(open(CFG)); ok({like['gun'][0], have['gun'][0]} <= set(listed['weapons']) and {like[k][0] for k in like} | {have[k][0] for k in have} <= set(listed['sameUnitClaimWeapons']), 'SpaagWeapons.cs treats both guns and launchers alike (burst refill, card damage without reload, no double shot at one missile)')
    users = {r['UnitId'] for i in (have['gun'][0], have['missile'][0]) for r in rows('WeaponAmmunitionsJson', WeaponId=i)} | {r['UnitId'] for i in (have['gun'][1], missile) for r in rows('WeaponAmmunitionsJson', AmmunitionId=i)}; ok(users == set(sky), ('only the two Skyrangers fire the changed rows', users))
    ok(all(t[tab][i] == r for (tab, i), r in frozen.items()), 'PGL-625 and the base game Stinger as before'); out['Skyranger 30'] = {'units': sky, 'cost': 170, 'before': before, 'gun_dps_without_reload': dps(have['gun'][0], have['gun'][1]), 'changed': changed, 'missile': missile}
    rec['osama_rapier_skyranger_0101'] = out
    return out
