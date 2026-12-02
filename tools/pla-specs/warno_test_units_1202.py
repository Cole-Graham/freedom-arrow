"""TEST cards for the 20 'WARNO mod' vehicle models (Osama 2 Dec 2026 02:0x PST, thread 1572407822849810463: "add them to the dev build as units I
can see (add a TEST) in the name so I know they won't show up even in the previews for live. And you can just add the units and set some stats for
them based on what you know"). Models: work/warno-20261202 (Sketchfab rran81 uploads; local/dev test only until ownership is confirmed).
Like uk_preview_1201.py, each card is a full copy of a US unit WITH its options, in the nation's preview spec (UK 80, Germany 25, France 24,
Eurocorp country 5). HUDName starts with 'TEST ', so lateralus/release_content_1128.py removes every card in a release or RC and package.py leaves
the models out of release/RC model builds. Runs inside g.scope('uk') right after uk_preview_1201 (uk reserved block)."""
EURO, UK, GERMANY, FRANCE = 5, 80, 25, 24
# Name (= models.json key): (HUDName after 'TEST ', spec, parent unit id, parent HUDName, cost, cards). Parents: the closest US role.
CARDS = {
    'TEST UK Challenger 3': ('Challenger 3', UK, 191, 'M1A2 SEP v3', 280, 2),
    'TEST UK Ajax': ('Ajax', UK, 16, 'M2A3 Bradley', 70, 3),
    'TEST UK Boxer MIV': ('Boxer MIV', UK, 22, 'Stryker ICV', 50, 4),
    'TEST UK Mastiff PPV': ('Mastiff PPV', UK, 22, 'Stryker ICV', 40, 4),
    'TEST UK Jackal 2 MWMIK': ('Jackal 2 MWMIK', UK, 48, 'Humvee GMV', 40, 4),
    'TEST UK Stormer HVM': ('Stormer HVM', UK, 27, 'M6 Linebacker ', 110, 2),
    'TEST UK Archer': ('Archer FH77BW', UK, 247, 'M109A6 Paladin', 140, 2),
    'TEST UK MAN SV': ('MAN SV Truck', UK, 52, 'LMTV', 40, 4),
    'TEST DE Ozelot': ('Ozelot', GERMANY, 10, 'AN/TWQ-1 Avenger', 90, 2),
    'TEST DE Fennek MG3': ('Fennek MG3', GERMANY, 51, 'Humvee LRAS3', 55, 3),
    'TEST DE IRIS-T SLM': ('IRIS-T SLM', GERMANY, 545, 'IRIS-T SLM', 110, 2),
    'TEST FR Crotale NG': ('Crotale NG', FRANCE, 508, 'NASAMS', 110, 2),
    'TEST FR VBMR Griffon': ('VBMR Griffon', FRANCE, 22, 'Stryker ICV', 45, 4),
    'TEST FR VBMR Griffon VOA': ('VBMR Griffon VOA', FRANCE, 21, 'Stryker RV', 70, 2),
    'TEST FR VBCI': ('VBCI', FRANCE, 29, 'LAV-25', 55, 4),
    'TEST FR EBRC Jaguar': ('EBRC Jaguar', FRANCE, 24, 'Stryker MGS', 85, 3),
    'TEST FR CAESAR': ('CAESAR', FRANCE, 452, 'Stryker SPH', 110, 2),
    'TEST FR Tiger HAP': ('Tiger HAP', FRANCE, 87, 'AH-1W Supercobra', 75, 2),
    'TEST FR Tiger HAD': ('Tiger HAD', FRANCE, 86, 'AH-1Z Viper', 110, 2),
    'TEST FR GBC 180': ('GBC 180 Truck', FRANCE, 52, 'LMTV', 40, 4),
}
SLUG = {'TEST UK Challenger 3': 'chal3', 'TEST UK Ajax': 'ajaxw', 'TEST UK Boxer MIV': 'boxer', 'TEST UK Mastiff PPV': 'mastiff',
        'TEST UK Jackal 2 MWMIK': 'jackal', 'TEST UK Stormer HVM': 'stormer', 'TEST UK Archer': 'archer', 'TEST UK MAN SV': 'mansv',
        'TEST DE Ozelot': 'ozelot', 'TEST DE Fennek MG3': 'fennek', 'TEST DE IRIS-T SLM': 'irist', 'TEST FR Crotale NG': 'crotale',
        'TEST FR VBMR Griffon': 'griffon', 'TEST FR VBMR Griffon VOA': 'griffonvoa', 'TEST FR VBCI': 'vbci', 'TEST FR EBRC Jaguar': 'jaguar',
        'TEST FR CAESAR': 'caesar', 'TEST FR Tiger HAP': 'tigerhap', 'TEST FR Tiger HAD': 'tigerhad', 'TEST FR GBC 180': 'gbc180'}


def apply(t, g, ok, rec):
    U, S, SA = t['Units'], t['SpecializationsJson'], t['SpecializationAvailabilitiesJson']

    def rows(tab, **kw):
        return sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])

    ok(all(S[s]['CountryId'] == EURO for s in (UK, GERMANY, FRANCE)), 'UK / Germany / France preview specs under Eurocorp')
    tpl = next(r for r in SA.values() if r and r['UnitId'] == 2 and r['SpecializationId'] == 4)
    res = {}
    for name, (hud, spec, parent, phud, cost, n) in CARDS.items():
        ok(U[parent]['HUDName'] == phud and U[parent]['CountryId'] == 2, (name, 'parent', parent, U[parent]['HUDName']))
        ok(not any(u and name in (u.get('Name'), u.get('HUDName')) for u in U.values()), name + ' name free')
        d = dict(U[parent]); d.pop('Id')
        d.update({'Name': name, 'HUDName': 'TEST ' + hud, 'Cost': cost, 'OriginalCost': 0, 'Description': None, 'OriginalName': None,
                  'DisplayInArmory': True, 'CountryId': EURO})
        uid = g.add('Units', d)
        for tab, field, target in (('UnitArmorsJson', 'ArmorId', 'ArmorsJson'), ('UnitPropulsionsJson', 'MobilityId', 'MobilityJson')):
            for r in rows(tab, UnitId=parent):
                g.add(tab, r, {'UnitId': uid, field: g.add(target, t[target][r[field]], {'Name': f'{t[target][r[field]]["Name"]} {name}'})})
        for tab in ('UnitAbilitiesJson', 'SensorUnitsJson', 'TurretUnitsJson', 'WeaponAmmunitionsJson'):
            for r in rows(tab, UnitId=parent): g.add(tab, r, {'UnitId': uid})
        nopt = 0
        for m in rows('ModificationsJson', UnitId=parent):
            nm = g.add('ModificationsJson', m, {'UnitId': uid})
            for o in rows('OptionsJson', ModificationId=m['Id']): g.add('OptionsJson', o, {'ModificationId': nm}); nopt += 1
        g.add('SpecializationAvailabilitiesJson', tpl, {'UnitId': uid, 'SpecializationId': spec, 'MaxAvailabilityXp0': n})
        for tab in ('UnitAbilitiesJson', 'SensorUnitsJson', 'UnitArmorsJson', 'UnitPropulsionsJson', 'TurretUnitsJson', 'WeaponAmmunitionsJson', 'ModificationsJson'):
            ok(len(rows(tab, UnitId=uid)) == len(rows(tab, UnitId=parent)), (name, tab, 'copied'))
        res[name] = {'unit': uid, 'hud': 'TEST ' + hud, 'spec': spec, 'parent': f'{phud.strip()} ({parent})', 'cost': cost, 'cards': n, 'options': nopt}
    rec['warno_test_units_1202'] = res
    print('WARNO TEST UNITS', [(v['unit'], v['hud'], v['spec']) for v in res.values()])
