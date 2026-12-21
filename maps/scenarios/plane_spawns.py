"""Matched plane spawns approved by Lateralus for all builds, 16 Dec 2026, message 1582893137205133384.

All lanes on a layout have the same shortest distance to the playable rectangle
and the same straight approach length to their original boundary crossing.
Coordinates from the reviewed plan in Discord message 1582592408347091024.
"""
import math

SETBACK = 2000
# Terrain dimensions, approach length, then spawn UID -> (team UID, X, Z, yaw in degrees).
# Kadaga dimensions follow its two native layouts.
LAYOUTS = {
    'below_the_mountain_1v1': (9000, 9000, 2146, {
        36: (1, 10933.388672, 9511.869141, -115.719876),
        35: (7, 2547.14502, -2000.0, -21.256547),
    }),
    'chernyakhovsky_1v1': (9000, 6000, 2001, {
        47: (1, 9502.850586, 2620.697266, -91.811474),
        52: (7, -1997.149414, 2480.183105, 91.811474),
    }),
    'dead_center_1v1': (9000, 9000, 2001, {
        36: (1, 5104.475586, -2000.0, 1.811474),
        35: (7, 4929.569336, 10995.913086, -178.188526),
    }),
    'jelgavas_pils_1v1': (9000, 9000, 2024, {
        37: (1, 7194.416504, -2000.0, -8.832183),
        61: (7, 5140.90332, 10999.541016, 171.167817),
    }),
    'kadaga_military_base_1v1': (9000, 9000, 2001, {
        39: (1, 10999.78125, 2177.424561, -91.811474),
        43: (7, -2000.0, 1617.798096, 88.188526),
    }),
    'klaipeda_rift_1v1': (12000, 6000, 2001, {
        40: (1, 13840.226562, 2938.616211, -91.811474),
        44: (7, 840.226562, 2433.116211, 91.811474),
    }),
    'mountain_1v1': (9000, 9000, 2039, {
        47: (1, 1540.649658, 9412.191406, 168.775785),
        46: (7, 405.551239, -587.808594, 11.224215),
    }),
    'chkalovsk_2v2': (9000, 9000, 2134, {
        43: (1, -2000.0, 3162.032959, 110.412303),
        41: (7, 11000.0, 1240.849731, -69.587697),
    }),
    'coal_mountain_2v2': (9000, 9000, 2008, {
        47: (1, 2755.847168, -1999.290039, 5.116171),
        48: (1, 9006.207031, -1856.007568, -21.728228),
        54: (7, 2824.527344, 11000.0, 174.883829),
        53: (7, 8240.150391, 11000.0, -174.883829),
    }),
    'dead_center_2v2': (9000, 9000, 2000, {
        63: (1, 4002.308105, -2000.0, 0.0),
        65: (4, 4507.038086, 11000.0, 180.0),
    }),
    'highway_2v2': (9000, 9000, 2000, {
        45: (1, 5012.365234, 11000.0, 180.0),
        44: (7, 5078.195312, -1962.281982, 0.0),
    }),
    'jelgavas_pils_2v2': (9000, 9000, 2024, {
        37: (1, 7193.935059, -1997.515991, -8.832183),
        61: (7, 5140.849121, 11000.0, 171.167817),
    }),
    'baltiisk_3v3': (9000, 9000, 2034, {
        76: (1, 1820.402588, 11000.0, 169.509204),
        80: (4, 10477.236328, -1348.247681, -48.482002),
    }),
    'bay_of_winds_3v3': (12000, 6000, 2880, {
        46: (1, -1465.718506, -1360.760498, 61.804191),
        45: (1, -552.132202, 7921.711426, 131.871127),
        50: (7, 12675.984375, 7881.520508, -130.806178),
        51: (7, 13650.987305, -1127.961914, -66.942579),
    }),
    'dam_3v3': (9000, 6000, 2033, {
        54: (1, -1933.202026, -512.571838, 71.973036),
        53: (4, 10936.660156, 6499.345215, -107.709287),
    }),
    'daugavpils_3v3': (9000, 9000, 2189, {
        35: (1, 8447.421875, -1760.987915, -36.421823),
        40: (7, 972.034302, 11000.0, 156.016028),
    }),
    'airport_4v4': (9000, 9000, 2021, {
        24: (1, 9455.338867, -1947.476929, -15.502147),
        25: (4, -1837.522339, 9789.62793, 112.998764),
    }),
    'cold_harbor_4v4': (9000, 9000, 2442, {
        51: (1, -647.856445, -1888.655273, 39.339344),
        45: (7, 11000.0, 8707.245117, -125.015103),
    }),
    'oil_rush_4v4': (9000, 9000, 2004, {
        67: (1, 11000.0, 4667.693359, -86.379313),
        75: (7, -1996.587402, 4586.668945, 86.379313),
    }),
    'ruda_forest_4v4': (9000, 9000, 2007, {
        62: (1, 11000.0, 5281.966797, -94.786734),
        61: (7, -2000.0, 4479.862793, 85.213266),
    }),
}

# Plane spawns kept as authored (Lateralus 20 Dec 2026, thread 1580640410185764885: "Don't touch the air spawns for this one").
# Osama's own 3v3 (20 Dec 2026 21:3x PST, thread 1567745029781454889: "why were the air spawns moved so far back on my cherny map?"): his two
# plane spawns stay where he put them, inside the terrain. The matched lanes of 1092993a (2,000 outside the terrain: spawn 35 moved 3,070,
# spawn 36 moved 2,170) were not asked for. To match them again: work/cherny-3v3-1220/tools/planes.py gives 2086 /
# 35: (1, -1454.162488, 7373.102858, 135.804747), 36: (7, 11000.0, 748.204464, -73.490528).
AS_AUTHORED = {'kronstadt_4v4', 'chernyakhovsky_3v3'}


def apply(layout, head, objects):
    width, height, approach, lanes = LAYOUTS[layout]
    zone = next(o for o in objects if o['_type'] == 7 and o['_uid'] == head['spz'])
    assert not zone.get('rotate', {}).get('Y'), (layout, 'review rotated play zone')
    # PlayableZone.SetPlayZone clips oversized play zones to terrain.
    def limits(axis, extent):
        centre, half = zone['pos'][axis], zone['scale'][axis] / 2
        return max(0, centre - half), min(extent, centre + half)

    left, right = limits('X', width)
    bottom, top = limits('Z', height)
    planes = [o for o in objects if o['_type'] == 10 and 5 in o['spawnType2']]
    assert sorted(o['_uid'] for o in planes) == sorted(lanes), (layout, 'plane markers changed')

    def entry(x, z, yaw):
        # First intersection on the heading line, negative for an inside spawn.
        bounds = []
        for p, d, lo, hi in ((x, math.sin(yaw), left, right), (z, math.cos(yaw), bottom, top)):
            if abs(d) < 1e-9:
                assert lo <= p <= hi, (layout, 'lane misses the play area')
            else:
                bounds.append(sorted(((lo - p) / d, (hi - p) / d)))
        distance = max(b[0] for b in bounds)
        assert distance < min(b[1] for b in bounds), (layout, 'lane misses the play area')
        return distance, (x + distance * math.sin(yaw), z + distance * math.cos(yaw))

    for spawn in planes:
        uid = spawn['_uid']
        team, x, z, degrees = lanes[uid]
        assert spawn['team']['id'] == team and spawn['spawnType2'] == [5], (layout, uid)
        pos, rot = spawn['pos'], spawn['rotate']
        old = 2 * math.atan2(rot['Y'], rot['W'])
        before, crossing = entry(pos['X'], pos['Z'], old)
        yaw = math.radians(degrees)
        length, proposed = entry(x, z, yaw)
        depth = math.hypot(max(left - x, 0, x - right), max(bottom - z, 0, z - top))
        assert abs(depth - SETBACK) < 0.01, (layout, uid, 'setback', depth)
        assert abs(length - approach) < 0.01 and length > before, (layout, uid, 'approach', length)
        assert math.dist(crossing, proposed) < 0.01, (layout, uid, 'crossing changed')
        pos.update(X=x, Z=z, SqrMagnitude=x*x + pos['Y']**2 + z*z)
        rot.update(X=0.0, Y=math.sin(yaw/2), Z=0.0, W=math.cos(yaw/2))
