"""F-CK-1 A MLU and F-CK-1 C card turn radius 765 -> 600 (Tim Gery 10 Dec 2026 10:3x #roc: "Adjust the turn performance of the F-CK-1 A MLU and
F-CK-1 C to 600."). As lateralus_f21_turn_1130.py: card = AircraftHelper.GetRotationRadius = 2 x MaxSpeed x (1 + 1/tan(MaxSpeedYaw)), rounded down
to a multiple of 5; the five horizontal yaw rates scale together, speed, pitch and roll stay. Both cards ('ROC F-CK-1' is the F-CK-1 C) fly the ROC
mobility rows 'Plane F16 Base' and 'Plane F16 BLK52 2xFuel' (only these two units), which use the game's F-16 fly preset 18 (shared by 23 mobility
rows). They get one ROC copy of preset 18; vanilla F-16s keep theirs. Options of these cards that switch to a vanilla mobility row
(139, the F-16's) get a ROC copy of that row on the new preset. Calculated from native code, not yet measured in game."""
import math
CARDS, TARGET, PRESET = ('ROC F-CK-1 A MLU', 'ROC F-CK-1'), 600, 18
YAWS = ('MinSpeedYaw', 'MaxSpeedYaw', 'AfterburnYaw', 'CornerSpeedYaw', 'CornerAfterburnSpeedYaw')


def card(speed, yaw):
    return int(round(2 * speed * (1 + 1 / math.tan(math.radians(yaw))))) // 5 * 5


def apply(t, g, ok, rec):
    U, F, MO, P, O, M = (t[k] for k in ('Units', 'FlyPresetsJson', 'MobilityJson', 'UnitPropulsionsJson', 'OptionsJson', 'ModificationsJson'))
    uids = [next(i for i, u in U.items() if u and u.get('Name') == n) for n in CARDS]
    ok(sorted(U[u]['HUDName'].strip() for u in uids) == ['F-CK-1 A MLU', 'F-CK-1 C'], ('F-CK-1 cards', [U[u]['HUDName'] for u in uids]))
    mods = {m['Id'] for m in M.values() if m and m['UnitId'] in uids}
    own = {r['MobilityId'] for r in P.values() if r and r['UnitId'] in uids}
    ok(len(own) == 2 and all(MO[m]['FlyPresetId'] == PRESET for m in own)
       and {r['UnitId'] for r in P.values() if r and r['MobilityId'] in own} == set(uids), ('F-CK-1 mobility rows own, on preset 18', sorted(own)))
    # options that switch to a mobility row (the 2x fuel tank package uses vanilla 139, shared with F-16s): a ROC copy for the F-CK-1 options
    shared = {}
    for o in sorted((o for o in O.values() if o and o['ModificationId'] in mods and o.get('MobilityId')), key=lambda o: o['Id']):
        m = o['MobilityId']
        if m in own: continue
        ok(MO[m]['FlyPresetId'] == PRESET, ('F-CK-1 option mobility on preset 18', o['Id'], m))
        if m not in shared: shared[m] = g.add('MobilityJson', MO[m], {'Name': 'ROC F-CK-1 ' + (MO[m].get('Name') or '')})
        g.put('OptionsJson', o['Id'], {'MobilityId': shared[m]})
    mobs = own | set(shared.values())
    f = F[PRESET]; old = f['MaxSpeedYaw']; before = card(f['MaxSpeed'], old)
    yaw = math.degrees(math.atan(1 / (TARGET / (2 * f['MaxSpeed']) - 1)))
    while card(f['MaxSpeed'], yaw) < TARGET: yaw -= 0.001
    while card(f['MaxSpeed'], yaw) > TARGET: yaw += 0.001
    r = yaw / old
    pid = g.add('FlyPresetsJson', f, {'Name': 'ROC F-CK-1 ' + f['Name'], **{k: round(f[k] * r, 8) for k in YAWS}})
    for m in sorted(mobs): g.put('MobilityJson', m, {'FlyPresetId': pid})
    after = card(F[pid]['MaxSpeed'], F[pid]['MaxSpeedYaw'])
    ok(after == TARGET and card(F[PRESET]['MaxSpeed'], F[PRESET]['MaxSpeedYaw']) == before
       and all(MO[m]['FlyPresetId'] == pid for m in mobs), ('F-CK-1 card turn radius', before, after))
    out = {'units': uids, 'mobility': sorted(mobs), 'option_mobility_copies': shared, 'preset': (PRESET, pid), 'card_turn_radius': (before, after),
           'MaxSpeedYaw': (old, round(F[pid]['MaxSpeedYaw'], 4)), 'MaxSpeed': f['MaxSpeed']}
    rec['roc_fck1_turn_1210'] = out
    return out
