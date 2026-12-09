"""TEST cards for the 12 UK seller models (Osama 4 Dec 2026 16:2x-16:4x PST, thread 1573418243715113213 "blue dragons": "use my pc to process
them like the ztz-99b", "and glass", "add these all to the next dev build"). Models: work/uk-models-1204 (Drive folder "New Models", cgmodel
847006-906590): seller paint kept on a fresh atlas with crevice darkening + worn edges (ownskin keep_seller), painted windows made glossy glass.
Same card recipe as new_models_test_1204.py: each card copies a US unit WITH its options; stats, weapons and prices are placeholders; 'TEST '
names keep them out of releases/RCs. Spec: United Kingdom (Preview).
9 Dec 2026 (Osama 00:3x "we need the centurion and striker to be in the test and sky sabre"): Centurion AVRE (cgmodel 905671), FV102 Striker
(901421) and Sky Sabre (847006, stood on its end: turned upright and to face forward) added, work/uk-models-1209, same pipeline."""
EURO, UK = 5, 80
# Name (= models.json key): (HUDName after 'TEST ', spec, parent unit id, parent HUDName, cost, cards). Parents: the closest US role.
CARDS = {
    'TEST UK Challenger 1': ('Challenger 1', UK, 53, 'M1A1 HC', 160, 3),
    'TEST UK FV438 Swingfire': ('FV438 Swingfire', UK, 25, 'Stryker ATGM', 65, 3),
    'TEST UK Tracked Rapier': ('Tracked Rapier', UK, 10, 'AN/TWQ-1 Avenger', 90, 3),
    'TEST UK Saxon': ('Saxon', UK, 22, 'Stryker ICV', 30, 4),
    'TEST UK FV601 Saladin': ('FV601 Saladin', UK, 24, 'Stryker MGS', 55, 3),
    'TEST UK FV721 Fox': ('FV721 Fox', UK, 21, 'Stryker RV', 40, 3),
    'TEST UK Ferret': ('Ferret', UK, 51, 'Humvee LRAS3', 30, 4),
    'TEST UK FV622 Stalwart': ('FV622 Stalwart', UK, 242, 'HEMTT', 40, 4),
    'TEST UK Land Rover 101': ('Land Rover 101', UK, 47, 'Humvee', 20, 4),
    'TEST UK LSV': ('LSV', UK, 249, 'Humvee RWS', 30, 4),
    'TEST UK Lynx AH': ('Lynx AH', UK, 86, 'AH-1Z Viper', 100, 2),
    'TEST UK Scout AH.1': ('Scout AH.1', UK, 106, 'AH-6 Killer Egg', 35, 3),
    'TEST UK Centurion AVRE': ('Centurion AVRE', UK, 788, 'M728 CEV', 70, 3),
    'TEST UK FV102 Striker': ('FV102 Striker', UK, 25, 'Stryker ATGM', 65, 3),
    'TEST UK Sky Sabre': ('Sky Sabre', UK, 508, 'NASAMS', 110, 2),
}
SLUG = {'TEST UK Challenger 1': 'ukchal1', 'TEST UK FV438 Swingfire': 'ukfv438', 'TEST UK Tracked Rapier': 'ukrapier', 'TEST UK Saxon': 'uksaxon',
        'TEST UK FV601 Saladin': 'ukfv601', 'TEST UK FV721 Fox': 'ukfv721', 'TEST UK Ferret': 'ukferret', 'TEST UK FV622 Stalwart': 'ukfv622',
        'TEST UK Land Rover 101': 'uklr101', 'TEST UK LSV': 'uklsv', 'TEST UK Lynx AH': 'uklynx', 'TEST UK Scout AH.1': 'ukscout',
        'TEST UK Centurion AVRE': 'ukcentavre', 'TEST UK FV102 Striker': 'ukstriker', 'TEST UK Sky Sabre': 'ukskysabre'}


def apply(t, g, ok, rec):
    U, S, SA = t['Units'], t['SpecializationsJson'], t['SpecializationAvailabilitiesJson']

    def rows(tab, **kw):
        return sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])

    ok(S[UK]['CountryId'] == EURO, 'UK preview spec country')
    tpl = next(r for r in SA.values() if r and r['UnitId'] == 2 and r['SpecializationId'] == 4)
    res = {}
    for name, (hud, spec, parent, phud, cost, n) in CARDS.items():
        ok(U[parent]['HUDName'] == phud and U[parent]['CountryId'] == 2, (name, 'parent', parent, U[parent]['HUDName']))
        ok(not any(u and name in (u.get('Name'), u.get('HUDName')) for u in U.values()), name + ' name free')
        d = dict(U[parent]); d.pop('Id')
        d.update({'Name': name, 'HUDName': 'TEST ' + hud, 'Cost': cost, 'OriginalCost': 0, 'Description': None, 'OriginalName': None,
                  'DisplayInArmory': True, 'CountryId': S[spec]['CountryId']})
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
    rec['uk_models_test_1204'] = res
    print('UK MODELS TEST UNITS', [(v['unit'], v['hud'], v['spec']) for v in res.values()])
