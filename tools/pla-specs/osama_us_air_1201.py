"""US air cards (Osama 1 Dec 2026 15:5x PST: "F-35C, EA-18G, F-21 Super Tomcat moved to USMC. F-35A cloned and the clone is placed in Air
(now called Airborne). The new F-35A is called F-35A TR3").
- F-35C (741), EA-18G Growler (742) and F-21 Super Tomcat (981): their only card row moves from spec 5 to the USMC (3); same card counts.
- Spec 5 (vanilla 'Airborne infantry', shown as 'Air Naval' since 23 Nov) is shown as 'Airborne'.
- F-35A TR3: a copy of the F-35A (294) with the same price, airframe, sensors, abilities, weapons and 20 bay/wingtip loadouts. It links the
  F-35A's own armour and mobility rows (ability-row reuse rule). 2 cards in spec 5, as the F-35A has in the Stryker spec. The F-35A is unchanged.
Runs inside the plb block (new rows)."""
F35A, USMC, AIRBORNE = 294, 3, 5
MOVE = {741: 'F-35C', 742: 'EA-18G Growler', 981: 'F-21 Super Tomcat'}
NAME = 'F-35A TR3'


def apply(t, g, ok, rec):
    U, S, SA, M, O = t['Units'], t['SpecializationsJson'], t['SpecializationAvailabilitiesJson'], t['ModificationsJson'], t['OptionsJson']
    rows = lambda tab, **kw: [r for r in sorted(t[tab].values(), key=lambda r: r['Id']) if r and all(r.get(k) == v for k, v in kw.items())]
    ok(S[USMC]['UIName'] == 'ui_spec_usmc_name' and S[AIRBORNE]['Name'] == 'Airborne infantry' and S[AIRBORNE]['CountryId'] == S[USMC]['CountryId'] == 2,
       'spec 3 = USMC, spec 5 = US Airborne infantry')
    out = {'moved': {}}
    for uid, hud in MOVE.items():
        r = rows('SpecializationAvailabilitiesJson', UnitId=uid)
        ok(U[uid]['HUDName'].strip() == hud and len(r) == 1 and r[0]['SpecializationId'] == AIRBORNE, (hud, 'one card row in spec 5', r))
        g.put('SpecializationAvailabilitiesJson', r[0]['Id'], {'SpecializationId': USMC})
        out['moved'][hud] = (r[0]['Id'], r[0]['MaxAvailabilityXp0'])
    g.put('SpecializationsJson', AIRBORNE, {'UIName': 'Airborne'})

    ok(U[F35A]['HUDName'].strip() == 'F-35A' and U[F35A]['CountryId'] == 2, 'F-35A 294')
    ok(not any(u and NAME in (u.get('Name'), u.get('HUDName')) for u in U.values()), NAME + ' name free')
    tpl = rows('SpecializationAvailabilitiesJson', UnitId=F35A)
    ok(len(tpl) == 1, ('F-35A card rows', tpl))
    d = dict(U[F35A]); d.pop('Id'); d.update({'Name': NAME, 'HUDName': NAME, 'OriginalName': None, 'Description': None, 'DisplayInArmory': True})
    uid = g.add('Units', d)
    for tab in ('UnitArmorsJson', 'UnitPropulsionsJson', 'UnitAbilitiesJson', 'SensorUnitsJson', 'TurretUnitsJson', 'WeaponAmmunitionsJson'):
        for r in rows(tab, UnitId=F35A): g.add(tab, r, {'UnitId': uid})
    nopt = 0
    for m in rows('ModificationsJson', UnitId=F35A):
        nm = g.add('ModificationsJson', m, {'UnitId': uid})
        for o in rows('OptionsJson', ModificationId=m['Id']):
            ok(not o.get('ReplaceUnitId'), ('F-35A option replaces the unit', o['Id'])); g.add('OptionsJson', o, {'ModificationId': nm}); nopt += 1
    for tab in ('UnitArmorsJson', 'UnitPropulsionsJson', 'UnitAbilitiesJson', 'SensorUnitsJson', 'TurretUnitsJson', 'WeaponAmmunitionsJson', 'ModificationsJson'):
        ok(len(rows(tab, UnitId=uid)) == len(rows(tab, UnitId=F35A)), (NAME, tab, 'copied'))
    ok(nopt == 20, (NAME, 'loadouts', nopt))
    g.add('SpecializationAvailabilitiesJson', tpl[0], {'UnitId': uid, 'SpecializationId': AIRBORNE})
    ok([r['SpecializationId'] for r in rows('SpecializationAvailabilitiesJson', UnitId=uid)] == [AIRBORNE], NAME + ' only in Airborne')
    out['f35a_tr3'] = {'unit': uid, 'cards': tpl[0]['MaxAvailabilityXp0'], 'cost': U[uid]['Cost'], 'loadouts': nopt}
    rec['osama_us_air_1201'] = out
    print('US AIR 1201', out)
