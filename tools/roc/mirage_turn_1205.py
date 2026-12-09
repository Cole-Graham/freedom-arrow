"""Mirage 2000-5 card turn radius 600 (Tim Gery 5 Dec 2026 23:0x, #roc: "Change the turn radius of the Mirage 2000-5 in the ROC specialization to 600.").
The card was 765: both Mirage mobility rows (Base and 2x fuel tanks, its own) use vanilla preset 18 'Fighter-F16', which the F-16s, Su-27SM, J-10s and
others share. So the Mirage gets its own copy of preset 18 on both rows. Native card: AircraftHelper.GetRotationRadius = 2 x MaxSpeed x
(1 + 1/tan(MaxSpeedYaw deg)), rounded down to a multiple of 5 (lateralus_f21_turn_1130.py). At MaxSpeed 225, MaxSpeedYaw 55 -> 71.57 gives 599.95 -> 600.
The five horizontal yaw rates scale together (as the F-21 and J-36); speed, pitch, roll and everything else stay. Calculated from native code, not
yet measured in game. Runs last inside g.scope('roc') so no other ROC ID moves."""
import math
CARD, PRESET, YAW, TARGET = 'ROC Mirage 2000-5', 18, 71.57, 600
YAWS = ('MinSpeedYaw', 'MaxSpeedYaw', 'AfterburnYaw', 'CornerSpeedYaw', 'CornerAfterburnSpeedYaw')


def card(speed, yaw):
    return int(round(2 * speed * (1 + 1 / math.tan(math.radians(yaw))))) // 5 * 5


def apply(t, g, ok, rec):
    U, F, MO, P = t['Units'], t['FlyPresetsJson'], t['MobilityJson'], t['UnitPropulsionsJson']
    (u,) = [i for i, x in U.items() if x and x.get('Name') == CARD]
    mods = {m['Id'] for m in t['ModificationsJson'].values() if m and m['UnitId'] == u}
    mobs = sorted({r['MobilityId'] for r in P.values() if r and r['UnitId'] == u})
    ok(len(mobs) == 2 and all(m >= 2900000 and MO[m]['FlyPresetId'] == PRESET for m in mobs), (CARD, 'two own mobility rows on preset 18', mobs))
    ok(all({r['UnitId'] for r in P.values() if r and r['MobilityId'] == m} == {u} for m in mobs), (CARD, 'mobility rows not shared'))
    ok(all(o.get('MobilityId') in (0, None, *mobs) for o in t['OptionsJson'].values() if o and o['ModificationId'] in mods), (CARD, 'option mobility override'))
    f = F[PRESET]; old = f['MaxSpeedYaw']; before = card(f['MaxSpeed'], old); r = YAW / old
    ok(before == 765 and f['MaxSpeed'] == 225.0, (CARD, 'card turn radius 765 before', before))
    fp = g.add('FlyPresetsJson', f, {'Name': 'ROC Mirage 2000-5 turn600', **{k: round(f[k] * r, 6) for k in YAWS}})
    for m in mobs: g.put('MobilityJson', m, {'FlyPresetId': fp})
    after = card(F[fp]['MaxSpeed'], F[fp]['MaxSpeedYaw'])
    ok(after == TARGET and all(MO[m]['FlyPresetId'] == fp for m in mobs), (CARD, 'card turn radius', after))
    ok(F[PRESET]['MaxSpeedYaw'] == old, 'preset 18 unchanged')
    ok([k for k in F[fp] if k not in ('Id', 'Name', *YAWS) and F[fp][k] != f[k]] == [], (CARD, 'only yaw rates differ from preset 18'))
    rec['roc']['mirage_turn_1205'] = {'card_turn_radius': [before, after], 'preset': fp, 'mobility': mobs, 'yaw': {k: [f[k], F[fp][k]] for k in YAWS}}
    print(CARD, 'card turn radius', before, '->', after, 'preset', fp, {k: F[fp][k] for k in YAWS})


# F-5E (card 'ROC F-5F') card turn radius 600 (Tim Gery 9 Dec 2026 06:0x, #roc: "Changed the F5E turning radius to 600."). Same method as the
# Mirage: its own copy of the fly preset its own mobility rows use, with the five horizontal yaw rates scaled together so the native card formula
# gives the target. MaxSpeedYaw is solved for target + 2 m (card() rounds down to a multiple of 5). Calculated from native code, not yet measured
# in game. Runs after the Cheetah 105 (the last ROC rows) so no other ROC ID moves.
def turn(t, g, ok, rec, card_name, target, key):
    U, F, MO, P = t['Units'], t['FlyPresetsJson'], t['MobilityJson'], t['UnitPropulsionsJson']
    (u,) = [i for i, x in U.items() if x and x.get('Name') == card_name]
    mods = {m['Id'] for m in t['ModificationsJson'].values() if m and m['UnitId'] == u}
    mobs = sorted({r['MobilityId'] for r in P.values() if r and r['UnitId'] == u})
    presets = {MO[m]['FlyPresetId'] for m in mobs}
    ok(mobs and all(m >= 2900000 for m in mobs) and len(presets) == 1, (card_name, 'own mobility rows on one fly preset', mobs, presets))
    ok(all({r['UnitId'] for r in P.values() if r and r['MobilityId'] == m} == {u} for m in mobs), (card_name, 'mobility rows not shared'))
    # An option that points at the shared vanilla row its own copy was made from ('<name> ROC F-5F') takes the copy, or that loadout keeps the
    # old turn (F-5E Strike package, after-aacv-1205: vanilla 'Plane F16 BLK52 2xFuel' 139 -> its own 2900024; the rows are the same except the name).
    own = {MO[m]['Name']: m for m in mobs}
    for o in [o for o in t['OptionsJson'].values() if o and o['ModificationId'] in mods and o.get('MobilityId') not in (0, None, *mobs)]:
        m = own.get(f"{MO[o['MobilityId']]['Name']} {card_name}")
        ok(m and [k for k in MO[m] if k not in ('Id', 'Name') and MO[m][k] != MO[o['MobilityId']][k]] == [], (card_name, 'option mobility has an own copy', o['Id'], o['MobilityId']))
        rec.setdefault('roc', {}).setdefault(key + '_options', []).append([o['Id'], o['MobilityId'], m]); g.put('OptionsJson', o['Id'], {'MobilityId': m})
    ok(all(o.get('MobilityId') in (0, None, *mobs) for o in t['OptionsJson'].values() if o and o['ModificationId'] in mods), (card_name, 'option mobility override'))
    (pid,) = presets; f = F[pid]; old = f['MaxSpeedYaw']; before = card(f['MaxSpeed'], old)
    yaw = math.degrees(math.atan(1 / ((target + 2) / (2 * f['MaxSpeed']) - 1))); r = yaw / old
    fp = g.add('FlyPresetsJson', f, {'Name': f'{card_name} turn{target}', **{k: round(f[k] * r, 6) for k in YAWS}})
    for m in mobs: g.put('MobilityJson', m, {'FlyPresetId': fp})
    after = card(F[fp]['MaxSpeed'], F[fp]['MaxSpeedYaw'])
    ok(after == target and all(MO[m]['FlyPresetId'] == fp for m in mobs), (card_name, 'card turn radius', after))
    ok(F[pid]['MaxSpeedYaw'] == old, (card_name, 'source preset unchanged', pid))
    ok([k for k in F[fp] if k not in ('Id', 'Name', *YAWS) and F[fp][k] != f[k]] == [], (card_name, 'only yaw rates differ from the source preset'))
    rec['roc'][key] = {'card_turn_radius': [before, after], 'source_preset': pid, 'preset': fp, 'mobility': mobs, 'yaw': {k: [f[k], F[fp][k]] for k in YAWS}}
    print(card_name, 'card turn radius', before, '->', after, 'preset', pid, '->', fp, {k: F[fp][k] for k in YAWS})
