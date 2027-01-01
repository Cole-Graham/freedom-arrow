"""Plane spawns: every one 5,500 map units (11 km on the cards) from the middle of its map, whatever the length of the map.

Lateralus 1 Jan 2027, thread 1568104480459722894: "I feel like they're a bit too far away now", "air spawns should stay the same distance away
regardless of the map length", then "B" (11 km of 12 / 11 / 10) and yes to spawns inside the red line on maps whose teams start in the corners.
From 16 Dec 2026 to then they stood 2,000 units outside the play area: 10.9 to 16.9 km from the middle, 13.8 on average (9.6 before that).

- The middle is the centre of the play area. The two Mountain maps have an odd shape: there it is the centre of the zones, and the spawns face it.
- On the other maps a spawn stays on its flight line of 16 Dec (same heading, same place where it crosses the red line), only the distance changed.
- Checked at every build: the distance, the team, that the line crosses the play area, and that planes start behind their team's ground spawns.
"""
import math

DISTANCE = 5500
BEHIND_GROUND = 1000   # least distance behind the rearmost ground or helicopter spawn of the team, seen from the middle
FROM_ZONES = {'mountain_1v1', 'below_the_mountain_1v1'}
# Terrain dimensions, then spawn UID -> (team UID, X, Z, yaw in degrees).
# Kadaga dimensions follow its two native layouts.
LAYOUTS = {
    'below_the_mountain_1v1': (9000, 9000, {
        36: (1, 9492.662, 8262.235, -130.937188),
        35: (7, 3211.844, -414.040, 22.739282),
    }),
    'chernyakhovsky_1v1': (9000, 6000, {
        47: (1, 9240.998, 2612.416, -91.811474),
        52: (7, -1742.724, 2472.136, 91.811474),
    }),
    'dead_center_1v1': (9000, 9000, {
        36: (1, 5136.290, -994.055, 1.811474),
        35: (7, 4897.998, 9997.650, -178.188526),
    }),
    'jelgavas_pils_1v1': (9000, 9000, {
        37: (1, 7031.971, -954.553, -8.832183),
        61: (7, 5310.893, 9905.543, 171.167817),
    }),
    'kadaga_military_base_1v1': (9000, 9000, {
        39: (1, 9998.890, 2145.770, -91.811474),
        43: (7, -967.261, 1650.460, 88.188526),
    }),
    'klaipeda_rift_1v1': (12000, 6000, {
        40: (1, 12831.275, 2906.706, -91.811474),
        44: (7, 1843.567, 2401.384, 91.811474),
    }),
    'meandering_river_1v1': (9000, 9000, {
        43: (1, 6170.385, 9997.360, -177.800882),
        48: (7, 6028.844, -999.924, 0.134585),
    }),
    'mountain_1v1': (9000, 9000, {
        47: (1, 1388.998, 9881.027, 162.075492),
        46: (7, 578.531, -249.380, 27.072745),
    }),
    'chkalovsk_2v2': (9000, 9000, {
        43: (1, -988.174, 2785.491, 110.412303),
        41: (7, 9942.859, 1634.255, -69.587697),
    }),
    'coal_mountain_2v2': (9000, 9000, {
        47: (1, 2879.356, -619.802, 5.116171),
        48: (1, 8217.600, 122.836, -21.728228),
        54: (7, 2945.748, 9646.061, 174.883829),
        53: (7, 8060.465, 8993.063, -174.883829),
    }),
    'dead_center_2v2': (9000, 9000, {
        63: (1, 4002.308, -989.800, 0.000000),
        65: (4, 4507.038, 9997.374, 180.000000),
    }),
    'highway_2v2': (9000, 9000, {
        45: (1, 5012.365, 10013.029, 180.000000),
        44: (7, 5078.195, -971.882, 0.000000),
    }),
    'jelgavas_pils_2v2': (9000, 9000, {
        37: (1, 7023.824, -902.731, -8.832183),
        61: (7, 5302.942, 9956.820, 171.167817),
    }),
    'baltiisk_3v3': (9000, 9000, {
        76: (1, 2107.025, 9452.138, 169.509204),
        80: (4, 8329.978, 552.689, -48.482002),
    }),
    'bay_of_winds_3v3': (12000, 6000, {
        46: (1, 1309.526, 127.051, 61.804191),
        45: (1, 1465.703, 6113.046, 131.871127),
        50: (7, 10568.402, 6061.908, -130.806178),
        51: (7, 10692.509, 131.338, -66.942579),
    }),
    'dam_3v3': (9000, 6000, {
        54: (1, -152.625, 66.899, 71.973036),
        53: (4, 9154.425, 5930.243, -107.709287),
    }),
    'daugavpils_3v3': (9000, 9000, {
        35: (1, 7065.551, 111.842, -36.421823),
        40: (7, 1609.723, 9566.650, 156.016028),
    }),
    'chernyakhovsky_3v3': (9000, 6000, {
        35: (1, -113.509, 5994.250, 135.804747),
        36: (7, 9676.154, 1140.584, -73.490528),
    }),
    'airport_4v4': (9000, 9000, {
        24: (1, 8663.745, 906.502, -15.502147),
        25: (4, 876.501, 8637.663, 112.998764),
    }),
    'cold_harbor_4v4': (9000, 9000, {
        51: (1, 1066.915, 203.453, 39.339344),
        45: (7, 9163.348, 7420.486, -125.015103),
    }),
    'oil_rush_4v4': (9000, 9000, {
        67: (1, 9996.777, 4731.174, -86.379313),
        75: (7, -996.204, 4649.970, 86.379313),
    }),
    'ruda_forest_4v4': (9000, 9000, {
        62: (1, 9955.970, 5194.541, -94.786734),
        61: (7, -999.632, 4563.633, 85.213266),
    }),
}

# Plane spawns kept as authored (Lateralus 20 Dec 2026, thread 1580640410185764885: "Don't touch the air spawns for this one").
AS_AUTHORED = {'kronstadt_4v4'}


def apply(layout, head, objects):
    width, height, lanes = LAYOUTS[layout]
    zone = next(o for o in objects if o['_type'] == 7 and o['_uid'] == head['spz'])
    assert not zone.get('rotate', {}).get('Y'), (layout, 'review rotated play zone')
    # PlayableZone.SetPlayZone clips oversized play zones to terrain.
    def limits(axis, extent):
        centre, half = zone['pos'][axis], zone['scale'][axis] / 2
        return max(0, centre - half), min(extent, centre + half)

    left, right = limits('X', width)
    bottom, top = limits('Z', height)
    middle = (left + right) / 2, (bottom + top) / 2
    if layout in FROM_ZONES:
        zones = [o['pos'] for o in objects if o['_type'] == 15]
        middle = sum(p['X'] for p in zones) / len(zones), sum(p['Z'] for p in zones) / len(zones)
    planes = [o for o in objects if o['_type'] == 10 and 5 in o['spawnType2']]
    assert sorted(o['_uid'] for o in planes) == sorted(lanes), (layout, 'plane markers changed')

    def crosses(x, z, yaw):
        # The heading line has a part inside the play area, ahead of the spawn.
        near, far = 0, math.inf
        for p, d, lo, hi in ((x, math.sin(yaw), left, right), (z, math.cos(yaw), bottom, top)):
            if abs(d) < 1e-9:
                if not lo <= p <= hi:
                    return False
            else:
                a, b = sorted(((lo - p) / d, (hi - p) / d))
                near, far = max(near, a), min(far, b)
        return near < far

    for spawn in planes:
        uid = spawn['_uid']
        team, x, z, degrees = lanes[uid]
        assert spawn['team']['id'] == team and spawn['spawnType2'] == [5], (layout, uid)
        yaw = math.radians(degrees)
        out = (x - middle[0]) / DISTANCE, (z - middle[1]) / DISTANCE
        assert abs(math.hypot(*out) - 1) * DISTANCE < 0.01, (layout, uid, 'distance from the middle', math.hypot(*out) * DISTANCE)
        assert crosses(x, z, yaw), (layout, uid, 'lane misses the play area')
        ground = max((o['pos']['X'] - middle[0]) * out[0] + (o['pos']['Z'] - middle[1]) * out[1]
                     for o in objects if o['_type'] == 10 and 5 not in o['spawnType2'] and o['team']['id'] == team)
        assert DISTANCE - ground >= BEHIND_GROUND, (layout, uid, 'too close behind the ground spawns', DISTANCE - ground)
        if layout in FROM_ZONES:
            assert abs(math.sin(yaw) + out[0]) < 1e-4 and abs(math.cos(yaw) + out[1]) < 1e-4, (layout, uid, 'does not face the zones')
        pos, rot = spawn['pos'], spawn['rotate']
        pos.update(X=x, Z=z, SqrMagnitude=x*x + pos['Y']**2 + z*z)
        rot.update(X=0.0, Y=math.sin(yaw/2), Z=0.0, W=math.cos(yaw/2))
