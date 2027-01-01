"""Plane low-altitude optics 4,000 -> 5,000 m on the card, against helicopters still 4,000 m (Lateralus 1 Jan 2027 13:33 PST, thread 1577130538488176651:
"I want to increase plane optics at low altitude from 4000 -> 5000 (but keep helicopter optics at 4000m)").
Sensors 6 (fighters), 9 (attack planes, bombers, transports) and 24 (AC-130): OpticsLowAltitude 2000 -> 2500 raw (card metres = raw x 2). Only planes use them.
Against a helicopter the game reads the same low-altitude value; HeliRange.cs puts helicopterOptics of helicopter-range.json in its place, so heli_range.HELI_OPTICS
keeps these three at 2000. Recon drones (sensors 3, 14, 20, 32, 33, 34: 2,500 and 3,200 m) and the helicopters' own sensors are unchanged."""
import heli_range

SENSORS, OLD, NEW = (6, 9, 24), 2000.0, 2500.0


def apply(t, g, ok, rec):
    S, U, n = t['SensorsJson'], t['Units'], {}
    for i in SENSORS:
        users = {r['UnitId'] for r in t['SensorUnitsJson'].values() if r and r['SensorId'] == i and r['UnitId'] in U}
        ok(S[i]['OpticsLowAltitude'] == OLD and heli_range.HELI_OPTICS.get(i) == OLD, ('plane sensor before, helicopter value kept', i, S[i]['OpticsLowAltitude']))
        ok(users and all(U[u].get('Type') == 16 for u in users), ('sensor is planes only', i, [u for u in users if U[u].get('Type') != 16]))
        g.put('SensorsJson', i, {'OpticsLowAltitude': NEW}); n[str(i)] = len(users)
    rec['plane_low_optics_0101'] = {'low_raw': [OLD, NEW], 'card_m': [OLD * 2, NEW * 2], 'helicopter_m': OLD * 2, 'units': n}


def check(t, ok):
    """on the final tables: every plane at 5,000 m low sees helicopters at 4,000 m, and no other unit has the new value"""
    got = {i: x['helicopterOptics'] for x in heli_range.contract(t)['sensors'] for i in x['sensors'] if x['low'] == NEW}
    ok(got == {i: OLD for i in SENSORS}, ('low-altitude optics 2500: exactly the plane sensors, 2000 against helicopters', got))
