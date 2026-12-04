"""Chinese artillery supply costs in line with US / Russia (Osama 3 Dec 2026 23:3x PST, thread 1573561286803980289: "Can you double check all
Chinese artillery has the same supply cost"; "I'm ok with changes 1, 2, and 4"). Audit: work/phl16-weight-1203/arty-report.txt.
- (1) PHL-16 370 mm: osama_phl16_supply_1203.py (165 -> 500 kg).
- (2) SR-5 220 mm rockets, HE 2017460 and cluster 2017461 (SR-5 only): 165 -> 300 kg, the Russian 220 mm Uragan's cost.
- (4) PLL-05 / Lynx Howitzer 120 mm gun-mortar HE 2021523 and smoke 2021524: 40 -> 20 kg, the PLL-05's other 120 mm round and every
  US / Russian 120 mm mortar shell.
- (3) Lynx 81 mm mortar stays at 30 kg (Osama: "The lynx 81 is a vaselisk though no so it has a different cost")."""
CHANGES = {2017460: ('PLA SR-5 Fire Dragon 70 220 mm', 165.0, 300.0), 2017461: ('PLA SR-5 Fire Dragon 70 220 mm cluster', 165.0, 300.0),
           2021523: ('PLA Lynx Howitzer 120 mm gun-mortar ammunition', 40.0, 20.0), 2021524: ('PLA Lynx Howitzer 120 mm smoke', 40.0, 20.0)}


def apply(t, g, ok, rec):
    A = t['AmmunitionsJson']
    for i, (name, old, new) in CHANGES.items():
        ok(A[i]['Name'] == name and A[i]['SupplyCost'] == old, (i, A[i]['Name'], A[i]['SupplyCost']))
        g.put('AmmunitionsJson', i, {'SupplyCost': new})
        ok(A[i]['SupplyCost'] == new, (i, 'supply', new))
    rec['osama_china_arty_supply_1203'] = {str(i): v[2] for i, v in CHANGES.items()}
    print('CHINA ARTY SUPPLY 1203', rec['osama_china_arty_supply_1203'])
