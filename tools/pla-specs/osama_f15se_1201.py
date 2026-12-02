"""F-15SE Silent Eagle, new card in Airborne (Osama 1 Dec 2026 16:0x PST, thread 1572407822849810463 "China cosmetic work": "WE have a new
F-15Silent Eagle that will be a new unit in airborne, please add to the air tab"). Model: work/f15se-1201 (blue dragons thread, 1 Dec).
- 'F-15SE Silent Eagle' = a copy of the F-15EX Eagle II (289): same price, airframe, armour and mobility (linked rows), sensors, abilities,
  weapons and loadouts. Stats were not given, so it starts as an exact F-15EX copy; the F-15EX is unchanged.
- Card: a copy of the F-15EX card (same count) in spec 5 (Airborne). Runs inside the plb block (new rows), after osama_us_air_1201."""
F15EX, AIRBORNE = 289, 5
NAME = 'F-15SE Silent Eagle'


def apply(t, g, ok, rec):
    U, S = t['Units'], t['SpecializationsJson']
    rows = lambda tab, **kw: [r for r in sorted(t[tab].values(), key=lambda r: r['Id']) if r and all(r.get(k) == v for k, v in kw.items())]
    ok(U[F15EX]['HUDName'].strip() == 'F-15EX Eagle II' and S[AIRBORNE]['UIName'] == 'Airborne', ('F-15EX 289, spec 5 Airborne', U[F15EX]['HUDName'], S[AIRBORNE]['UIName']))
    ok(not any(u and NAME in (u.get('Name'), u.get('HUDName')) for u in U.values()), NAME + ' name free')
    tpl = rows('SpecializationAvailabilitiesJson', UnitId=F15EX)
    ok(len(tpl) == 1, ('F-15EX card rows', tpl))
    d = dict(U[F15EX]); d.pop('Id'); d.update({'Name': NAME, 'HUDName': NAME, 'OriginalName': None, 'Description': None, 'DisplayInArmory': True})
    uid = g.add('Units', d)
    for tab in ('UnitArmorsJson', 'UnitPropulsionsJson', 'UnitAbilitiesJson', 'SensorUnitsJson', 'TurretUnitsJson', 'WeaponAmmunitionsJson'):
        for r in rows(tab, UnitId=F15EX): g.add(tab, r, {'UnitId': uid})
    nopt = 0
    for m in rows('ModificationsJson', UnitId=F15EX):
        nm = g.add('ModificationsJson', m, {'UnitId': uid})
        for o in rows('OptionsJson', ModificationId=m['Id']):
            ok(not o.get('ReplaceUnitId'), ('F-15EX option replaces the unit', o['Id'])); g.add('OptionsJson', o, {'ModificationId': nm}); nopt += 1
    for tab in ('UnitArmorsJson', 'UnitPropulsionsJson', 'UnitAbilitiesJson', 'SensorUnitsJson', 'TurretUnitsJson', 'WeaponAmmunitionsJson', 'ModificationsJson'):
        ok(len(rows(tab, UnitId=uid)) == len(rows(tab, UnitId=F15EX)), (NAME, tab, 'copied'))
    g.add('SpecializationAvailabilitiesJson', tpl[0], {'UnitId': uid, 'SpecializationId': AIRBORNE})
    ok([r['SpecializationId'] for r in rows('SpecializationAvailabilitiesJson', UnitId=uid)] == [AIRBORNE], NAME + ' only in Airborne')
    out = {'unit': uid, 'cards': tpl[0]['MaxAvailabilityXp0'], 'cost': U[uid]['Cost'], 'loadouts': nopt, 'body': U[uid]['ModelFileName']}
    rec['osama_f15se_1201'] = out
    print('F-15SE 1201', out)
