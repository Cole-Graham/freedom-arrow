"""IFV-style supply: double the capacity, keep the starting amount (Lateralus 3 Dec 2026, thread 1567745029781454889:
"we want 250/500, 400/800, 800/1600 ... double their capacity but keep the starting amount the same"; "queue it for 0.9.11").
Every AbilitiesJson row with IsResupplyAbility and ResupplyPoints > 0 gets ResupplyPoints x 2 (the pool's maximum). The runtime hook
mod/source/conquest/SupplyStart.cs spawns the pool at half of the maximum, which is the old ResupplyPoints. Rows are changed in place,
so every unit (vanilla, China, ROC) that links a resupply row gets it; no unit is re-linked."""
from collections import Counter


def apply(t, g, ok, rec):
    AB, UA = t['AbilitiesJson'], t['UnitAbilitiesJson']
    rows = {i: r for i, r in AB.items() if r.get('IsResupplyAbility') and (r.get('ResupplyPoints') or 0) > 0}
    ok(len(rows) >= 10, ('resupply rows found', len(rows)))
    pairs = Counter()
    for i, r in rows.items():
        old = r['ResupplyPoints']
        g.put('AbilitiesJson', i, {'ResupplyPoints': old * 2})
        pairs[f'{old}->{old * 2}'] += 1
    units = sorted({x['UnitId'] for x in UA.values() if x and x['AbilityId'] in rows})
    ok(units, 'units with a resupply ability')
    types = Counter(t['Units'][u].get('Type') for u in units)
    rec['lateralus_ifv_supply_x2_1203'] = {'rows': len(rows), 'values': dict(pairs), 'units': len(units), 'unit_types': dict(types)}
    print('IFV SUPPLY x2 1203', len(rows), 'rows', dict(pairs), len(units), 'units', dict(types))
