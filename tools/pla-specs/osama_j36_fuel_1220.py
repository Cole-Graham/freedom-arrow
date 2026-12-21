"""J-36 fuel 360 / 120 (Osama 20 Dec 2026 22:1x PST, thread 1567745029781454889: "J-36 should have extended fuel range, that means probably in
the 360/120 level (if not more)").
The J-36 flew on a copy of the vanilla F-22 flight row, 270 s of fuel and 60 s of afterburner (LoiteringTime / AfterBurningLoiteringTime),
as the F-35A. It takes the level of the J-20, J-20S, J-50 and Su-57 rows: 360 / 120, read from the J-20 row. Only the J-36 uses its row.
Speed, turn and the fly preset are not changed."""
UNIT, LIKE = 'PLA J-36', 'PLA J-20'
KEYS = ('LoiteringTime', 'AfterBurningLoiteringTime')


def apply(t, g, ok, rec):
    U, UP, MO = t['Units'], t['UnitPropulsionsJson'], t['MobilityJson']
    def row(name):
        u = [i for i, r in U.items() if r and r.get('Name') == name]
        ok(len(u) == 1, (name, 'one unit', len(u)))
        m = sorted({r['MobilityId'] for r in UP.values() if r and r['UnitId'] == u[0]})
        ok(len(m) == 1, (name, 'one flight row', m))
        return u[0], m[0]
    u, m = row(UNIT); _, like = row(LIKE)
    users = sorted({r['UnitId'] for r in UP.values() if r and r['MobilityId'] == m})
    users += sorted({t['ModificationsJson'][o['ModificationId']]['UnitId'] for o in t['OptionsJson'].values() if o and o.get('MobilityId') == m} - set(users))
    ok(users == [u], (UNIT, 'only the J-36 uses its flight row', users))
    ok([MO[m][k] for k in KEYS] == [270.0, 60.0] and [MO[like][k] for k in KEYS] == [360.0, 120.0], (UNIT, 'before 270 / 60; J-20 360 / 120', [MO[m][k] for k in KEYS], [MO[like][k] for k in KEYS]))
    g.put('MobilityJson', m, {k: MO[like][k] for k in KEYS})
    ok([MO[m][k] for k in KEYS] == [360.0, 120.0], (UNIT, 'fuel 360 / 120'))
    rec['osama_j36_fuel_1220'] = {'unit': u, 'mobility': m, 'fuel': [270, 360], 'afterburner': [60, 120]}
    return rec['osama_j36_fuel_1220']
