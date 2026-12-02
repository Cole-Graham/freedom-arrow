"""F-111F Aardvark, new card in Airborne (Osama 1 Dec 2026 16:0x PST, thread 1572407822849810463: "We now have the F-111, it is a Mig-31
clone in airframe. We don't have loadouts yet"; 16:4x "F-111 please add the unit into the game"). Model: work/navy-jets-1201 (m_f111_*).
- Airframe = the MiG-31BM's (315): its armour and mobility rows are linked (speed, turn, HP, armour), as asked.
- Weapons and loadouts: placeholders until Osama sends the F-111's own, copied from the F-15E Strike Eagle (287), the closest US strike jet
  (US bombs and pylons). The game body stays US_F15E so those turret points carry the F-15E weapons; the F-111 model replaces it on screen.
- Price and card count: the F-15E's (card copy). Spec 5 Airborne. Runs inside the plb block (new rows), after osama_f15se_1201."""
F15E, MIG31BM, AIRBORNE = 287, 315, 5
NAME = 'F-111F Aardvark'


def apply(t, g, ok, rec):
    U, S = t['Units'], t['SpecializationsJson']
    rows = lambda tab, **kw: [r for r in sorted(t[tab].values(), key=lambda r: r['Id']) if r and all(r.get(k) == v for k, v in kw.items())]
    ok(U[F15E]['HUDName'].strip() == 'F-15E Strike Eagle' and U[MIG31BM]['HUDName'].strip() == 'MiG-31BM' and S[AIRBORNE]['UIName'] == 'Airborne', 'F-15E 287, MiG-31BM 315, spec 5 Airborne')
    ok(not any(u and NAME in (u.get('Name'), u.get('HUDName')) for u in U.values()), NAME + ' name free')
    ok(len(rows('UnitArmorsJson', UnitId=MIG31BM)) >= 1 and len(rows('UnitPropulsionsJson', UnitId=MIG31BM)) == 1, 'MiG-31BM armour + mobility rows')
    tpl = rows('SpecializationAvailabilitiesJson', UnitId=F15E)
    ok(len(tpl) == 1, ('F-15E card rows', tpl))
    d = dict(U[F15E]); d.pop('Id'); d.update({'Name': NAME, 'HUDName': NAME, 'OriginalName': None, 'Description': None, 'DisplayInArmory': True})
    uid = g.add('Units', d)
    for tab in ('UnitAbilitiesJson', 'SensorUnitsJson', 'TurretUnitsJson', 'WeaponAmmunitionsJson'):
        for r in rows(tab, UnitId=F15E): g.add(tab, r, {'UnitId': uid})
    for r in rows('UnitArmorsJson', UnitId=MIG31BM): g.add('UnitArmorsJson', r, {'UnitId': uid})
    for r in rows('UnitPropulsionsJson', UnitId=MIG31BM): g.add('UnitPropulsionsJson', r, {'UnitId': uid})
    nopt = 0
    for m in rows('ModificationsJson', UnitId=F15E):
        nm = g.add('ModificationsJson', m, {'UnitId': uid})
        for o in rows('OptionsJson', ModificationId=m['Id']):
            ok(not o.get('ReplaceUnitId'), ('F-15E option replaces the unit', o['Id'])); g.add('OptionsJson', o, {'ModificationId': nm}); nopt += 1
    g.add('SpecializationAvailabilitiesJson', tpl[0], {'UnitId': uid, 'SpecializationId': AIRBORNE})
    ok([r['SpecializationId'] for r in rows('SpecializationAvailabilitiesJson', UnitId=uid)] == [AIRBORNE], NAME + ' only in Airborne')
    mob = t['MobilityJson'][rows('UnitPropulsionsJson', UnitId=uid)[0]['MobilityId']]
    out = {'unit': uid, 'cards': tpl[0]['MaxAvailabilityXp0'], 'cost': U[uid]['Cost'], 'loadouts': nopt, 'body': U[uid]['ModelFileName'],
           'mobility': {k: mob.get(k) for k in ('MaxSpeedRoad', 'TurnRate', 'Acceleration')}, 'armour_rows': [r['ArmorId'] for r in rows('UnitArmorsJson', UnitId=uid)]}
    rec['osama_f111_1201'] = out
    print('F-111 1201', out)
