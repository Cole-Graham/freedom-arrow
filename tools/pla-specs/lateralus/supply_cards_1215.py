"""Lateralus, 15 Dec 2026. Increase four-card supply trucks in every specialization."""
CARGO_TRUCK = 14  # UnitRole.CargoTruck, build 27085931


def apply(t, g, ok, rec):
    table = 'SpecializationAvailabilitiesJson'
    rows = [r for r in t[table].values() if r and t['Units'][r['UnitId']]['Role'] == CARGO_TRUCK]
    selected = [r for r in rows if r['MaxAvailabilityXp0'] == 4]
    ok(selected, 'expected four-card supply trucks')
    for row in selected:
        g.put(table, row['Id'], {'MaxAvailabilityXp0': 6})
    ok(all(r['MaxAvailabilityXp0'] == 6 for r in selected)
       and all(r['MaxAvailabilityXp0'] != 4 for r in rows), 'supply trucks 4 -> 6 by specialization')
    rec['supply_cards_1215'] = {'units': sorted({r['UnitId'] for r in selected}), 'rows': len(selected)}
    return rec['supply_cards_1215']
