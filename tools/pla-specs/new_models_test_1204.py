"""TEST cards for the 9 new seller models (Osama 4 Dec 2026 05:3x PST, thread 1572407822849810463 "China cosmetic work": "please try to
modify them as little as you can. Let's just see how they show up in the armory as is. Can you build it?"). Models: work/new-models-1204
(Drive folder "New Models"; seller maps as shipped, no colour pass). AS21 Redback added 5 Dec from Shawn's converted .blend (work/as21-1205), no weapons; K21 105 added 6 Dec (work/k21-105-1206).
Copy of warno_test_units_1202.py: each card is a full copy of a US unit WITH its options; stats, weapons and prices are placeholders. HUDName starts
with 'TEST ', so lateralus/release_content_1128.py removes every card in a release or RC and package.py leaves the models out of release/RC model
builds. Specs: France/Germany/UK (Preview) under Eurocorp, Blue Dragon (Preview) for the two Japanese vehicles, the China 'Test' spec for the robot
wolf; each card takes its spec's country. Runs inside g.scope('uk') right after warno_test_units_1202 (uk reserved block)."""
EURO, UK, GERMANY, FRANCE, BLUE, PLA_TEST = 5, 80, 25, 24, 23, 22
# Name (= models.json key): (HUDName after 'TEST ', spec, parent unit id, parent HUDName, cost, cards). Parents: the closest US role.
CARDS = {
    'TEST FR AMX-10P HOT': ('AMX-10P HOT', FRANCE, 25, 'Stryker ATGM', 70, 3),
    'TEST UK FV101 Scorpion': ('FV101 Scorpion', UK, 182, 'M551A1 Sheridan', 70, 3),
    'TEST UK FV120 Spartan MILAN': ('FV120 Spartan MILAN', UK, 25, 'Stryker ATGM', 65, 3),
    'TEST DE Wiesel 1 TOW': ('Wiesel 1 TOW', GERMANY, 6, 'Humvee TOW-2', 45, 4),
    'TEST DE Tiger UHT': ('Tiger UHT', GERMANY, 86, 'AH-1Z Viper', 110, 2),
    'TEST DE Tornado IDS': ('Tornado IDS', GERMANY, 287, 'F-15E Strike Eagle', 160, 2),
    'TEST JP Type 87 RCV': ('Type 87 RCV', BLUE, 21, 'Stryker RV', 60, 3),
    'TEST JP RCV (P)': ('RCV (P)', BLUE, 21, 'Stryker RV', 75, 3),
    'TEST CN Robot Wolf': ('Robot Wolf', PLA_TEST, 51, 'Humvee LRAS3', 30, 4),
    # Shawn1989 5 Dec 04:0x: "This is the model for Korean AS-21 IFV, please import the model to the game for Osama Review, no weapons"
    'TEST KR AS21 Redback': ('AS21 Redback', BLUE, 16, 'M2A3 Bradley', 60, 3),
    # Shawn1989 6 Dec 16:1x: "Add K-21 105mm to Blue Dragon, remap the texture by following the similar camo options on K-21 in the mod".
    # Card for review: placeholder M8 AGS stats (105 mm tracked light tank), Shawn gave none. Model: work/k21-105-1206 (own K21 camo + Plain).
    'TEST KR K21 105': ('K21 105', BLUE, 183, 'M8 AGS', 90, 3),
}
# No weapons: the copied weapon rows stay (a mounted weapon without an ammunition row hides the unit in the Armory) but carry 0 rounds.
NO_AMMO = {'TEST KR AS21 Redback'}
SLUG = {'TEST FR AMX-10P HOT': 'amx10phot', 'TEST UK FV101 Scorpion': 'fv101', 'TEST UK FV120 Spartan MILAN': 'fv120',
        'TEST DE Wiesel 1 TOW': 'wiesel', 'TEST DE Tiger UHT': 'tigeruht', 'TEST DE Tornado IDS': 'tornado', 'TEST JP Type 87 RCV': 'type87rcv',
        'TEST JP RCV (P)': 'rcvp', 'TEST CN Robot Wolf': 'robowolf', 'TEST KR AS21 Redback': 'as21',
        'TEST KR K21 105': 'k21105'}


def apply(t, g, ok, rec):
    U, S, SA = t['Units'], t['SpecializationsJson'], t['SpecializationAvailabilitiesJson']

    def rows(tab, **kw):
        return sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])

    ok(all(S[s]['CountryId'] == EURO for s in (UK, GERMANY, FRANCE)) and S[BLUE]['CountryId'] == 2 and S[PLA_TEST]['CountryId'] == 4, 'preview/test specs and their countries')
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
            for r in rows(tab, UnitId=parent): g.add(tab, r, {'UnitId': uid, **({'Quantity': 0} if tab == 'WeaponAmmunitionsJson' and name in NO_AMMO else {})})
        nopt = 0
        for m in rows('ModificationsJson', UnitId=parent):
            nm = g.add('ModificationsJson', m, {'UnitId': uid})
            for o in rows('OptionsJson', ModificationId=m['Id']): g.add('OptionsJson', o, {'ModificationId': nm}); nopt += 1
        g.add('SpecializationAvailabilitiesJson', tpl, {'UnitId': uid, 'SpecializationId': spec, 'MaxAvailabilityXp0': n})
        for tab in ('UnitAbilitiesJson', 'SensorUnitsJson', 'UnitArmorsJson', 'UnitPropulsionsJson', 'TurretUnitsJson', 'WeaponAmmunitionsJson', 'ModificationsJson'):
            ok(len(rows(tab, UnitId=uid)) == len(rows(tab, UnitId=parent)), (name, tab, 'copied'))
        if name in NO_AMMO: ok(all(r['Quantity'] == 0 for r in rows('WeaponAmmunitionsJson', UnitId=uid)), (name, 'no rounds'))
        res[name] = {'unit': uid, 'hud': 'TEST ' + hud, 'spec': spec, 'parent': f'{phud.strip()} ({parent})', 'cost': cost, 'cards': n, 'options': nopt}
    rec['new_models_test_1204'] = res
    print('NEW MODELS TEST UNITS', [(v['unit'], v['hud'], v['spec']) for v in res.values()])
