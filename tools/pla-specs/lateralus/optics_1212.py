"""PLA optics (Lateralus 12 Dec 2026 14:5x PST, thread 1568104480459722894): ZBL-191 Medium -> Medium+ (both HJ-16 loadouts, one unit row),
ZTZ-99A Good -> Medium+ while its loadouts that rename it ZTZ-99B (GL-6 APS, LSDW + GL-6 APS) and ZTZ-99B2 (full package) stay Good,
ZBD-251 Medium -> Medium+, Lynx IFV Medium -> Medium+.
Each unit's SensorUnitsJson link moves to the shared row 23 "Medium Plus Optics" (ground 1050, low 900, high 1000; Lateralus 26 Nov: reuse rows).
The ZTZ-99B/99B2 options get MainSensorId = the old row 2009069 "PLA ZTZ-99A optics" (ground 1375 Good, low 1100), the way vanilla options set
optics (LAV-25A2 -> Good Optics); the other ZTZ-99A protection options get MainSensorId 23 so every option names its optics.
Rows shared with other units are not edited: 2010733 (ZBD-251 and ZSD-251) and 2011269 (ZSL-92B, ZSL-191, Lynx IFV) keep their values."""
MEDIUM_PLUS, GOOD_99A = 23, 2009069
LINKS = {979: ('ZBL-191', 2010322, 2010321), 904: ('ZTZ-99A', 2009070, 2009069), 1056: ('ZBD-251', 2010734, 2010733), 1433: ('Lynx IFV', 2021311, 2011269)}
PROTECTION_99A = 2019383
GOOD_OPTIONS = (31172, 31173, 29080)        # ReplaceUnitName ZTZ-99B, ZTZ-99B, ZTZ-99B2
PLUS_OPTIONS = (31098, 31099, 31100)        # no jammer, JD-3 jammer, LSDW (stay ZTZ-99A)


def apply(t, g, ok, rec):
    U, SU, SE, O = t['Units'], t['SensorUnitsJson'], t['SensorsJson'], t['OptionsJson']
    ok(SE[MEDIUM_PLUS]['Name'] == 'Medium Plus Optics' and SE[MEDIUM_PLUS]['OpticsGround'] == 1050.0, 'Medium Plus row 23')
    ok(SE[GOOD_99A]['Name'] == 'PLA ZTZ-99A optics' and SE[GOOD_99A]['OpticsGround'] == 1375.0, 'ZTZ-99A Good row')
    out = {}
    for uid, (hud, link, before) in LINKS.items():
        ok(U[uid]['HUDName'].strip() == hud, (uid, U[uid]['HUDName']))
        rows = [r for r in SU.values() if r and r['UnitId'] == uid]
        ok([r['Id'] for r in rows] == [link] and rows[0]['SensorId'] == before, (hud, 'optics before', [(r['Id'], r['SensorId']) for r in rows]))
        g.put('SensorUnitsJson', link, {'SensorId': MEDIUM_PLUS})
        out[hud] = [f"{SE[before]['Name']} ({before}, ground {SE[before]['OpticsGround']:g})", 'Medium Plus Optics (23, ground 1050)']
    opts = {o['Id']: o for o in O.values() if o and o.get('ModificationId') == PROTECTION_99A}
    ok(set(opts) == set(GOOD_OPTIONS) | set(PLUS_OPTIONS), ('ZTZ-99A protection options', sorted(opts)))
    for i in GOOD_OPTIONS:
        ok((opts[i].get('ReplaceUnitName') or '').startswith('ZTZ-99B') and not opts[i].get('MainSensorId'), (i, 'ZTZ-99B option'))
        g.put('OptionsJson', i, {'MainSensorId': GOOD_99A})
    for i in PLUS_OPTIONS:
        ok(not opts[i].get('ReplaceUnitName') and not opts[i].get('MainSensorId'), (i, 'ZTZ-99A option'))
        g.put('OptionsJson', i, {'MainSensorId': MEDIUM_PLUS})
    out['ZTZ-99A loadouts'] = {opts[i]['UIName']: 'Good (2009069)' for i in GOOD_OPTIONS} | {opts[i]['UIName']: 'Medium Plus (23)' for i in PLUS_OPTIONS}
    rec['optics_1212'] = out
    return out
