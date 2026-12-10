"""MGM-166 LOSAT optics Medium -> Medium Plus (Lateralus 10 Dec 2026 13:0x PST, thread 1572962048705429598: "give the LOSAT medium+ optics").
The card links one SensorUnitsJson row (2002010) to sensor 2 "Medium Optics" (ground 800); it now links the shared row 23 "Medium Plus Optics"
(ground 1050, low 900, high 1000), as the other Medium Plus vehicles do (Lateralus 26 Nov: reuse rows). LOSAT has no loadout swap rows."""
LOSAT, LINK, MEDIUM, MEDIUM_PLUS = 984, 2002010, 2, 23


def apply(t, g, ok, rec):
    U, SU, SE = t['Units'], t['SensorUnitsJson'], t['SensorsJson']
    ok(U[LOSAT]['HUDName'].strip() == 'MGM-166 LOSAT', ('LOSAT row', U[LOSAT]['HUDName']))
    ok(SE[MEDIUM]['Name'] == 'Medium Optics' and SE[MEDIUM_PLUS]['Name'] == 'Medium Plus Optics', 'optics rows')
    rows = [r for r in SU.values() if r and r['UnitId'] == LOSAT]
    ok([r['Id'] for r in rows] == [LINK] and rows[0]['SensorId'] == MEDIUM, ('LOSAT optics before', [(r['Id'], r['SensorId']) for r in rows]))
    g.put('SensorUnitsJson', LINK, {'SensorId': MEDIUM_PLUS})
    rec['losat_optics_1210'] = {'MGM-166 LOSAT optics': ['Medium Optics (2, ground 800)', 'Medium Plus Optics (23, ground 1050)']}
    return rec['losat_optics_1210']
