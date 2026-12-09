"""Cheetah 105 (Tim Gery 9 Dec 2026, #roc: "Add a Cheetah 105 wheeled combat vehicle to the ROC specialization, based on the Stryker MGS").
A card in the ROC spec that copies the Stryker MGS (unit 24) the same way roc.py CARDS copies its parents: own armour and mobility rows, the
MGS's abilities, sensors, turrets, rounds and options (none swap to a US unit), the MGS price and card count, and the MGS model and paint
(skin donor 24) until a Cheetah model exists. Not in roc.py CARDS: a new card there takes an ID that later ROC rows pin (Frogmen Fire Support
5073). Runs last inside g.scope('roc'), so no earlier ROC ID moves."""
NAME, HUD, PARENT, PHUD = 'ROC Cheetah 105', 'Cheetah 105', 24, 'Stryker MGS'
COPIES = ('UnitAbilitiesJson', 'SensorUnitsJson', 'TurretUnitsJson', 'WeaponAmmunitionsJson')


def apply(t, g, ok, rec):
    U = t['Units']

    def rows(tab, **kw):
        return sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])

    p, spec = U[PARENT], rec['roc']['spec']
    ok(p['HUDName'].strip() == PHUD and p.get('ContentMembership', -1) == -1 and p['DisplayInArmory'] and p['Type'] != 2
       and not any(u and NAME in (u.get('Name'), u.get('HUDName')) for u in U.values()), (NAME, 'parent', PARENT, p['HUDName'], 'name free'))
    d = dict(p)
    d.update({'Name': NAME, 'HUDName': HUD, 'OriginalCost': 0, 'Description': None, 'OriginalName': None, 'DisplayInArmory': True, 'CountryId': 2})
    uid = g.add('Units', d)
    for tab, field, target in (('UnitArmorsJson', 'ArmorId', 'ArmorsJson'), ('UnitPropulsionsJson', 'MobilityId', 'MobilityJson')):
        for r in rows(tab, UnitId=PARENT):
            g.add(tab, r, {'UnitId': uid, field: g.add(target, t[target][r[field]], {'Name': f'{t[target][r[field]]["Name"]} {NAME}'})})
    for tab in COPIES:
        for r in rows(tab, UnitId=PARENT): g.add(tab, r, {'UnitId': uid})
    nopt = 0
    for m in rows('ModificationsJson', UnitId=PARENT):
        keep = [o for o in rows('OptionsJson', ModificationId=m['Id'])]
        ok(not any(o.get('ReplaceUnitId') for o in keep), (NAME, 'MGS option swaps to a US unit', [o['Id'] for o in keep if o.get('ReplaceUnitId')]))
        nm = g.add('ModificationsJson', m, {'UnitId': uid})
        for o in keep: g.add('OptionsJson', o, {'ModificationId': nm}); nopt += 1
    n = max([r['MaxAvailabilityXp0'] for r in rows('SpecializationAvailabilitiesJson', UnitId=PARENT)] or [4])
    sa = rows('SpecializationAvailabilitiesJson', SpecializationId=spec)[0]
    g.add('SpecializationAvailabilitiesJson', sa, {'UnitId': uid, 'SpecializationId': spec, 'MaxAvailabilityXp0': n,
          'MaxAvailabilityXp1': 0, 'MaxAvailabilityXp2': 0, 'MaxAvailabilityXp3': 0})
    for tab in COPIES + ('UnitArmorsJson', 'UnitPropulsionsJson'):
        ok(len(rows(tab, UnitId=uid)) == len(rows(tab, UnitId=PARENT)), (NAME, tab, 'copied'))
    ok(U[uid]['Cost'] == p['Cost'] and U[uid]['CategoryType'] == p['CategoryType'] and len(rows('SpecializationAvailabilitiesJson', UnitId=uid)) == 1,
       (NAME, 'MGS price and tab, one ROC card row', U[uid]['Cost'], U[uid]['CategoryType']))
    rec['roc']['cards'][NAME] = {'unit': uid, 'hud': HUD, 'parent': f'{PHUD} ({PARENT})', 'cost': U[uid]['Cost'], 'cards': n, 'options': nopt, 'men': 0}
    return rec['roc']['cards'][NAME]
