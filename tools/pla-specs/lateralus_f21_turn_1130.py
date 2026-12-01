"""F-21 Super Tomcat card turn radius 900 (Osama 30 Nov 2026 22:4x PST, thread 1567745029781454889: "F-14 Tomcat 900 turn radius (from Lateralus)").
The F-21 (981) is the only Tomcat. Its flight preset 2001970 'F21 Fighter Bomber 950 kph' and mobility 2001971 are its own (checked), so the preset is
edited in place. Native card: AircraftHelper.GetRotationRadius = 2 x MaxSpeed x (1 + 1/tan(MaxSpeedYaw deg)), rounded down to a multiple of 5
(fighter_turn.py, 0.7 dev.37). At MaxSpeed 263.89, MaxSpeedYaw 54.8 gives 900.35 -> 900. The five horizontal yaw rates scale together; speed,
pitch, roll and everything else stay. Calculated from native code, not yet measured in game."""
import math
UNIT, PRESET, MOB, YAW = 981, 2001970, 2001971, 54.8
YAWS = ('MinSpeedYaw', 'MaxSpeedYaw', 'AfterburnYaw', 'CornerSpeedYaw', 'CornerAfterburnSpeedYaw')


def card(speed, yaw):
    return int(round(2 * speed * (1 + 1 / math.tan(math.radians(yaw))))) // 5 * 5


def apply(t, g, ok, rec):
    U, F, MO, P = t['Units'], t['FlyPresetsJson'], t['MobilityJson'], t['UnitPropulsionsJson']
    ok(U[UNIT]['HUDName'].strip() == 'F-21 Super Tomcat' and MO[MOB]['FlyPresetId'] == PRESET, ('F-21 rows', U[UNIT]['HUDName'], MO[MOB]['FlyPresetId']))
    ok({r['UnitId'] for r in P.values() if r and r['MobilityId'] == MOB} == {UNIT}, 'F-21 mobility shared')
    ok({m['Id'] for m in MO.values() if m and m.get('FlyPresetId') == PRESET} == {MOB}, 'F-21 preset shared')
    mods = {m['Id'] for m in t['ModificationsJson'].values() if m and m['UnitId'] == UNIT}
    ok(all(o.get('MobilityId') in (0, None, MOB) for o in t['OptionsJson'].values() if o and o['ModificationId'] in mods), 'F-21 option mobility override')
    f = F[PRESET]; old = f['MaxSpeedYaw']; before = card(f['MaxSpeed'], old); r = YAW / old
    g.put('FlyPresetsJson', PRESET, {k: round(f[k] * r, 8) for k in YAWS})
    after = card(f['MaxSpeed'], YAW); ok(after == 900, ('F-21 card turn radius', after))
    rec['f21_turn_1130'] = {'card_turn_radius': [before, after], 'MaxSpeedYaw': [old, YAW]}
    print('F-21 card turn radius', before, '->', after, 'MaxSpeedYaw', old, '->', YAW)
