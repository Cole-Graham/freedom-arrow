"""PHL-16 370 mm rocket supply cost (Osama 3 Dec 2026 23:1x PST, thread 1573561286803980289: "Please fix the PHL-16 ammo weight. It should be more
than the himars even. Probably 500 per?", after a player pointed out 165 kg per PHL-16 rocket against 660 kg per HIMARS rocket).
BRE6/BRE8 370 mm round 2010439 (PHL-16 only): SupplyCost 165 -> 500 kg per rocket. A full 8-rocket reload is 4,000 kg, above the HIMARS's
6 x 660 = 3,960 kg. Resupply time (40 s), damage and the BRE3 300 mm round (750 kg) are unchanged."""
BRE68 = 2010439


def apply(t, g, ok, rec):
    A = t['AmmunitionsJson']
    ok(A[BRE68]['Name'] == 'PLA PHL-16 PHL-16 370 mm rockets ammunition' and A[BRE68]['SupplyCost'] == 165.0, ('PHL-16 370 mm 165 kg before', A[BRE68]['SupplyCost']))
    g.put('AmmunitionsJson', BRE68, {'SupplyCost': 500.0})
    ok(A[BRE68]['SupplyCost'] == 500.0, 'PHL-16 370 mm 500 kg per rocket')
    rec['osama_phl16_supply_1203'] = {'ammo': BRE68, 'supply_kg': 500}
    print('PHL-16 SUPPLY 1203', rec['osama_phl16_supply_1203'])
