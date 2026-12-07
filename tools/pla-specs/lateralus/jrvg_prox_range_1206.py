"""JRVG-1 76 mm proximity round ranges and dispersion (Lateralus 6 Dec 2026 18:5x PST, thread Lateralus3: "Set JRVG-1 proximity ammo ranges to:
helicopter: 2100m / low alt: 2100m / high alt: 1600m / and set its dispersion to the same as its other ammunition (3.8 / 4.5)").
Card values are twice the stored ones (docs/engine/missile-flight.md, nlos.md).
- Round 2009953 (76 mm HE (proximity), unit 952 JRVG-1): LowAltRange 1200 -> 1050 raw (2100 m), HighAltRange 900 -> 800 raw (1600 m),
  helicopter range (helicopter-range.json "ammo", HeliRange.cs) 1200 -> 1050 raw (2100 m). GroundRange 700 (1400 m) unchanged.
- Dispersion 0.1 / 0.1 (osama_jrvg_missiles_1204, Osama 5 Dec) -> the JRVG-1's other round 2009951: horizontal 2.25, vertical 1.9 raw,
  which the card shows as 4.5 / 3.8."""
PROX, OTHER, UNIT = 2009953, 2009951, 952
LOW, HIGH, HELI = 1050.0, 800.0, 1050.0


def apply(t, g, ok, rec, heli):
    A, U = t['AmmunitionsJson'], t['Units']
    p, o = A[PROX], A[OTHER]
    ok(U[UNIT]['HUDName'] == 'JRVG-1' and p['HUDName'] == '76 mm HE (proximity)' and o['HUDName'] == '76 mm radar-assisted AA gun HE', 'JRVG-1 rows')
    ok((o['DispersionHorizontalRadius'], o['DispersionVerticalRadius']) == (2.25, 1.9), ('JRVG-1 other round dispersion 2.25/1.9 (card 4.5/3.8)', o['DispersionHorizontalRadius'], o['DispersionVerticalRadius']))
    before = {k: p.get(k) for k in ('LowAltRange', 'HighAltRange', 'DispersionHorizontalRadius', 'DispersionVerticalRadius')}
    before['heli'] = heli['ammo'].get(str(PROX))
    g.put('AmmunitionsJson', PROX, {'LowAltRange': LOW, 'HighAltRange': HIGH, 'DispersionHorizontalRadius': o['DispersionHorizontalRadius'], 'DispersionVerticalRadius': o['DispersionVerticalRadius']})
    heli['ammo'][str(PROX)] = HELI
    rec['jrvg_prox_range_1206'] = {'before': before, 'after': {'LowAltRange': LOW, 'HighAltRange': HIGH, 'heli': HELI, 'dispersion': [2.25, 1.9]}}
    return rec['jrvg_prox_range_1206']
