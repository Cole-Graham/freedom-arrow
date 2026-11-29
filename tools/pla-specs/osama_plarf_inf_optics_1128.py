"""PLARF infantry optics (Osama 28 Nov 2026 22:1x PST, thread 1567745029781454889: "All infantry in the INF tab of PLARF should have medium+ optics,
right now half are missing it").
Cards of spec 19 (PLARF Rocket/Reservist Force) in the INF tab (CategoryType 1), none with loadout rows: 4 already had sensor 23 'Medium Plus Optics'
(QJZ-89 Team, QLZ-87 Team, PF-98 Team, Counter-Raid Team); 5 had sensor 4 'Bad Optics' (Reservists 预备役, HJ-73D Team, FN-6 Team, Infantry 步兵,
Thermobaric Team). Their SensorUnits rows link 23 instead (existing row, ability-row-reuse rule). Runs at the end, after every optics section."""
PLARF, INF_TAB, MEDPLUS, BAD = 19, 1, 23, 4


def apply(t, g, ok, rec):
    U, SA, SU, SE, O, M = (t[k] for k in ('Units', 'SpecializationAvailabilitiesJson', 'SensorUnitsJson', 'SensorsJson', 'OptionsJson', 'ModificationsJson'))
    ok(SE[MEDPLUS]['Name'] == 'Medium Plus Optics' and SE[BAD]['Name'] == 'Bad Optics', 'sensors 23 / 4')
    inf = sorted({r['UnitId'] for r in SA.values() if r and r['SpecializationId'] == PLARF and U[r['UnitId']].get('CategoryType') == INF_TAB})
    ok(not any(o and o.get('ReplaceUnitId') and M.get(o['ModificationId'], {}).get('UnitId') in inf for o in O.values()), 'no loadout rows on PLARF INF cards')
    before = {U[u]['HUDName']: [SE[r['SensorId']]['Name'] for r in SU.values() if r and r['UnitId'] == u] for u in inf}
    ok(sorted(before.values()) == sorted([['Bad Optics']] * 5 + [['Medium Plus Optics']] * 4), ('PLARF INF optics before', before))
    changed = []
    for r in list(SU.values()):
        if r and r['UnitId'] in inf and r['SensorId'] == BAD:g.put('SensorUnitsJson', r['Id'], {'SensorId': MEDPLUS});changed.append(U[r['UnitId']]['HUDName'])
    after = {U[u]['HUDName']: [SE[r['SensorId']]['Name'] for r in SU.values() if r and r['UnitId'] == u] for u in inf}
    ok(all(v == ['Medium Plus Optics'] for v in after.values()) and len(changed) == 5, ('PLARF INF all Medium+', after))
    rec['osama_plarf_inf_optics_1128'] = {'bad_to_medium_plus': changed, 'already': [k for k, v in before.items() if v == ['Medium Plus Optics']]}
    print('PLARF INF OPTICS', rec['osama_plarf_inf_optics_1128'])
