"""Air defence / SEAD / artillery range rework (Lateralus 3 Dec 2026, thread 1572962048705429598: proposal v2 + MLRS round numbers, "queue all
of this up"). Sheet: AA / SEAD / Artillery Range Proposal (v2), 1N-43eilgGI3yUoQozsDScX9XGPzhAuFH2znMddmZayQ. Calculator: work/range-prop-20261202.
Raw values (card metres = raw x 2), rounded to 25 raw = 50 card m:
- SAM: every SAM round on a unit with the Long-Range SAM Radar (abilities 59 / 123) and on no other unit: LowAltRange / HighAltRange +10%; BurnTime
  longer so the chase against a target fleeing at 225 keeps its ratio to the new range (MaxSpeed and Acceleration unchanged).
- Optics: every sensor row used only by those units: OpticsLowAltitude / OpticsHighAltitude +10%.
- SEAD (Seeker 200): GroundRange +10%, BurnTime for the same reach margin.
- Artillery (20) / MLRS (40): GroundRange x 5200/5500 (M1299 Iron Thunder 2750 -> 2600); longest MLRS 3250 -> 3100 and 3050 -> 2900 (Lateralus).
  Not changed: TOS-1 rounds, MICLIC, UR-77, Zubr A-22 (535), mortars.
Every row is checked against its value at codex/development a8b2aea6 first."""
SAM = {
    138: (1175.0, 1300, 1175.0, 1300, 3.0, 3.5), 154: (1175.0, 1300, 1175.0, 1300, 4.0, 4.6), 211: (1300.0, 1425, 1300.0, 1425, 4.0, 4.6), 
    216: (900.0, 1000, 900.0, 1000, 1.5, 1.9), 217: (1100.0, 1200, 1100.0, 1200, 2.0, 2.4), 220: (1300.0, 1425, 1300.0, 1425, 4.0, 4.6), 
    225: (925.0, 1025, 925.0, 1025, 2.0, 2.4), 226: (975.0, 1075, 975.0, 1075, 2.0, 2.4), 263: (975.0, 1075, 975.0, 1075, 1.5, 1.9), 
    497: (1100.0, 1200, 1100.0, 1200, 3.0, 3.5), 547: (1175.0, 1300, 1175.0, 1300, 4.0, 4.6), 548: (1250.0, 1375, 1250.0, 1375, 4.0, 4.6), 
    603: (925.0, 1025, 925.0, 1025, 2.7, 3.2), 618: (900.0, 1000, 900.0, 1000, 1.5, 1.9), 2010573: (800.0, 875, 600.0, 650, 2.0, 2.4), 
    2010587: (925.0, 1025, 925.0, 1025, 1.5, 1.9), 2010601: (925.0, 1025, 925.0, 1025, 2.0, 2.4), 2010615: (975.0, 1075, 975.0, 1075, 2.0, 2.4), 
    2014535: (1175.0, 1300, 1175.0, 1300, 4.0, 4.6), 2014550: (1175.0, 1300, 1175.0, 1300, 4.0, 4.6), 2014556: (1300.0, 1425, 1300.0, 1425, 4.0, 4.6), 
    2019953: (1200.0, 1325, 1200.0, 1325, 3.0, 3.5), 2900010: (1175.0, 1300, 1175.0, 1300, 4.0, 4.6), 3000001: (1100.0, 1200, 1100.0, 1200, 4.0, 4.5)}   # id: (low, new low, high, new high, burn, new burn)
OPTICS = {
    8: (2000.0, 2200, 2650.0, 2925), 27: (2000.0, 2200, 2650.0, 2925), 36: (2000.0, 2200, 2650.0, 2925), 2010567: (2000.0, 2200, 2650.0, 2925), 
    2010581: (2000.0, 2200, 2650.0, 2925), 2010595: (2000.0, 2200, 2650.0, 2925), 2010609: (2000.0, 2200, 2650.0, 2925), 
    2014531: (2000.0, 2200, 2650.0, 2925), 2014546: (2000.0, 2200, 2650.0, 2925), 2014565: (2000.0, 2200, 2650.0, 2925)}   # sensor id: (low, new low, high, new high)
SEAD = {
    271: (3500.0, 3850, 3.0, 3.6), 298: (4000.0, 4400, 3.5, 4.2), 301: (2500.0, 2750, 2.0, 2.6), 315: (4000.0, 4400, 3.5, 4.2), 
    397: (1500.0, 1650, 2.0, 2.5), 400: (1750.0, 1925, 2.0, 2.5), 2016701: (3500.0, 3850, 3.0, 3.6), 2016729: (3500.0, 3850, 3.0, 3.6), 
    2017964: (4000.0, 4400, 3.5, 4.2), 2900022: (4000.0, 4400, 3.5, 4.2)}   # id: (ground, new ground, burn, new burn)
ARTY = {
    4: (2400.0, 2275), 15: (3250.0, 3100), 37: (1850.0, 1750), 38: (3250.0, 3100), 64: (2150.0, 2025), 66: (1350.0, 1275), 67: (2750.0, 2600), 
    68: (2150.0, 2025), 73: (1350.0, 1275), 149: (2150.0, 2025), 152: (2400.0, 2275), 174: (1850.0, 1750), 214: (2350.0, 2225), 215: (1650.0, 1550), 
    228: (2350.0, 2225), 229: (2500.0, 2375), 236: (2000.0, 1900), 237: (2000.0, 1900), 261: (2150.0, 2025), 281: (2400.0, 2275), 347: (2150.0, 2025), 
    348: (2150.0, 2025), 349: (2150.0, 2025), 412: (2500.0, 2375), 413: (2150.0, 2025), 419: (1850.0, 1750), 420: (1850.0, 1750), 421: (2000.0, 1900), 
    423: (2750.0, 2600), 424: (2150.0, 2025), 425: (2150.0, 2025), 426: (2150.0, 2025), 428: (2750.0, 2600), 429: (3050.0, 2900), 430: (3050.0, 2900), 
    431: (1350.0, 1275), 432: (1350.0, 1275), 443: (2900.0, 2750), 444: (2900.0, 2750), 446: (3500.0, 3300), 481: (2400.0, 2275), 489: (2350.0, 2225), 
    503: (2250.0, 2125), 565: (2500.0, 2375), 581: (2250.0, 2125), 587: (650.0, 625), 605: (2150.0, 2025), 606: (2150.0, 2025), 607: (2300.0, 2175), 
    610: (2400.0, 2275), 611: (2500.0, 2375), 612: (2400.0, 2275), 613: (2500.0, 2375), 625: (2600.0, 2450), 718: (2350.0, 2225), 910: (2250.0, 2125), 
    928: (3250.0, 3100), 929: (3250.0, 3100), 930: (2750.0, 2600), 931: (2750.0, 2600), 932: (2750.0, 2600), 933: (2750.0, 2600), 934: (3050.0, 2900), 
    935: (3050.0, 2900), 2009157: (2500.0, 2375), 2009169: (2750.0, 2600), 2009397: (1850.0, 1750), 2009545: (1850.0, 1750), 2009577: (2250.0, 2125), 
    2010163: (1850.0, 1750), 2010413: (1850.0, 1750), 2010427: (2250.0, 2125), 2010439: (3050.0, 2900), 2010451: (3050.0, 2900), 2010465: (1850.0, 1750), 
    2010479: (1850.0, 1750), 2010491: (2150.0, 2025), 2010505: (1850.0, 1750), 2010519: (2000.0, 1900), 2010533: (1850.0, 1750), 2010547: (2150.0, 2025), 
    2017442: (3050.0, 2900), 2017460: (3250.0, 3100), 2017461: (3250.0, 3100), 2018337: (2350.0, 2225), 2018338: (2500.0, 2375), 2018339: (2500.0, 2375), 
    2018750: (2350.0, 2225), 2018751: (2500.0, 2375), 2018752: (2500.0, 2375), 2018959: (1850.0, 1750), 2018961: (1850.0, 1750), 2018963: (1850.0, 1750), 
    2018965: (1850.0, 1750), 2021360: (1850.0, 1750), 2021527: (1350.0, 1275), 2021528: (1350.0, 1275), 2900011: (1850.0, 1750), 2900012: (1850.0, 1750), 
    2900013: (2900.0, 2750), 2900014: (2300.0, 2175)}   # id: (ground, new ground)
KEEP = (535, 467, 558, 178, 179)


def apply(t, g, ok, rec):
    A, S = t['AmmunitionsJson'], t['SensorsJson']
    # ROC rows (29xxxxx) exist only when ROC is loaded (dev builds); RC/release builds skip them (0.9.11-rc.1, 6 Dec).
    live = lambda T, D: {k: v for k, v in D.items() if not (k >= 2900000 and k not in T)}
    for k, (lo, nlo, hi, nhi, b, nb) in live(A, SAM).items():
        a = A[k]; ok((a['TrajectoryType'], a['LowAltRange'], a['HighAltRange'], a['BurnTime']) == (110, lo, hi, b), ('SAM before', k, a['Name'], a['LowAltRange'], a['HighAltRange'], a['BurnTime']))
        g.put('AmmunitionsJson', k, {'LowAltRange': float(nlo), 'HighAltRange': float(nhi), 'BurnTime': float(nb)})
    for k, (lo, nlo, hi, nhi) in live(S, OPTICS).items():
        s = S[k]; ok((s['OpticsLowAltitude'], s['OpticsHighAltitude']) == (lo, hi), ('optics before', k, s['Name'], s['OpticsLowAltitude'], s['OpticsHighAltitude']))
        g.put('SensorsJson', k, {'OpticsLowAltitude': float(nlo), 'OpticsHighAltitude': float(nhi)})
    for k, (gr, ngr, b, nb) in live(A, SEAD).items():
        a = A[k]; ok((a['Seeker'], a['GroundRange'], a['BurnTime']) == (200, gr, b), ('SEAD before', k, a['Name'], a['GroundRange'], a['BurnTime']))
        g.put('AmmunitionsJson', k, {'GroundRange': float(ngr), 'BurnTime': float(nb)})
    for k, (gr, ngr) in live(A, ARTY).items():
        a = A[k]; ok(a['TrajectoryType'] in (20, 40) and a['GroundRange'] == gr, ('artillery before', k, a['Name'], a['GroundRange']))
        g.put('AmmunitionsJson', k, {'GroundRange': float(ngr)})
    ok(all(k not in ARTY for k in KEEP) and A[423]['GroundRange'] == 2600.0 and A[178]['GroundRange'] == 750.0, 'Iron Thunder 2600, TOS-1 750, excluded rows untouched')
    rec['range_rework_1203'] = {'sam': len(SAM), 'optics': len(OPTICS), 'sead': len(SEAD), 'artillery_mlrs': len(ARTY)}
    print('RANGE REWORK 1203', rec['range_rework_1203'])
