"""SEAD plane prices (Lateralus 3 Dec 2026 13:4x, thread 1572962048705429598, "queue all of this up"). Base price = Units.Cost (OriginalCost 0 on
all of these); loadout price = OptionsJson.Cost. No option here swaps the unit (ReplaceUnitId 0), so no swap rows move. Every value is checked first."""
BASE = {  # unit: (name, old, new)
    377: ('EA-6B Prowler', 80, 100), 742: ('EA-18G Growler', 230, 220), 309: ('MiG-35', 170, 165), 950: ('Su-75 Checkmate', 260, 240),
    1251: ('J-31', 250, 255)}
OPTION = {  # option: (unit, old, new)
    29066: (6026, 130, 110), 29065: (6026, 150, 140),                      # F-15SE SEAD / Mixed SEAD
    20119: (742, 25, 30), 20120: (742, 35, 45),                            # EA-18G 2x AIM-7M / 2x AIM-120
    1888: (294, 45, 10), 1889: (294, 45, 10),                              # F-35A HARM port / starboard bay
    29047: (6025, 45, 10), 29056: (6025, 45, 10),                          # F-35A TR3
    20106: (741, 25, 10), 20114: (741, 25, 10),                            # F-35C (F-35B has no HARM option)
    882: (286, 40, 45),                                                    # F-16CJ 2x AGM-88 HARM
    1263: (309, 40, 30), 1256: (309, 40, 30),                              # MiG-35 2x Kh-58UShK inner / middle
    1155: (168, 35, 10),                                                   # Su-34 2x Kh-31P
    20191: (970, 80, 50), 20198: (970, 80, 50),                            # Su-57D 2x Kh-58UShK forward / rear bay
    20156: (744, 35, 30), 20149: (744, 35, 30),                            # MiG-29S 2x Kh-31P inner / middle
    1640: (374, 35, 30),                                                   # Su-25T 2x Kh-31P
    20234: (950, 80, 20),                                                  # Su-75 2x Kh-58UShK
    3131: (311, 35, 30), 3132: (311, 35, 30),                              # MiG-29K 2x Kh-31P inner / middle
    31023: (919, 100, 60),                                                 # H-6K Heavy SEAD
    24653: (966, 170, 75), 24654: (966, 150, 75),                          # J-20S Heavy / Light SEAD
    24612: (974, 110, 95), 24613: (974, 115, 100), 24434: (974, 90, 75),   # J-15D Heavy / Light (2x PL-10) / Light
    24656: (921, 155, 55), 24657: (921, 125, 55),                          # J-35 Heavy / Light SEAD
    24638: (1226, 105, 100),                                               # J-10B Light SEAD
    24426: (1242, 115, 130),                                               # J-11D Heavy SEAD
    24660: (1251, 125, 55)}                                                # J-31 Light SEAD


def apply(t, g, ok, rec):
    U, O, M = t['Units'], t['OptionsJson'], t['ModificationsJson']
    for uid, (name, old, new) in BASE.items():
        ok(U[uid]['HUDName'].strip() == name and U[uid]['Cost'] == old and not U[uid].get('OriginalCost'), ('base before', uid, U[uid]['HUDName'], U[uid]['Cost']))
        g.put('Units', uid, {'Cost': new})
    for oid, (uid, old, new) in OPTION.items():
        o = O[oid]
        ok(M[o['ModificationId']]['UnitId'] == uid and o['Cost'] == old and not o.get('ReplaceUnitId'), ('option before', oid, uid, o.get('UIName'), o['Cost']))
        g.put('OptionsJson', oid, {'Cost': new})
    rec['sead_prices_1203'] = {'base': {n: [a, b] for n, a, b in BASE.values()}, 'options': len(OPTION)}
    print('SEAD PRICES 1203', rec['sead_prices_1203'])
