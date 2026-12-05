"""ROC v2 cards for side-by-side Arsenal comparison (Osama 4 Dec 2026 20:3x, blue dragons thread: "when we add to the dev build, call it the same
unit but maybe v2 so we can side by side compare", "Yes V2 but they need the layers"). Each v2 card is a full copy of the ROC unit (same stats,
weapons, options, card count) named '<name> v2'; its models.json entry (roc-models.json) shows the teammate's model with the layer pass in the
Arsenal and the current ROC battle model in battle. ROC only loads in dev/test builds. Runs inside g.scope('roc') after roc.apply."""
CARDS = ['ROC Tien Kung III', 'ROC Kung Feng VI', 'ROC Land Sword II', 'ROC Hsiung Feng IIE']
LINKS = ('UnitArmorsJson', 'UnitPropulsionsJson', 'UnitAbilitiesJson', 'SensorUnitsJson', 'TurretUnitsJson', 'WeaponAmmunitionsJson')


def apply(t, g, ok, rec):
    U, SA = t['Units'], t['SpecializationAvailabilitiesJson']

    def rows(tab, **kw):
        return sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])

    res = {}
    for name in CARDS:
        (src,) = [i for i, u in U.items() if u and u.get('Name') == name]
        sas = rows('SpecializationAvailabilitiesJson', UnitId=src)
        ok(len(sas) == 1 and not any(u and u.get('Name') == name + ' v2' for u in U.values()), (name, 'one ROC card, v2 name free'))
        d = dict(U[src]); d.pop('Id'); d.update({'Name': name + ' v2', 'HUDName': U[src]['HUDName'] + ' v2'})
        uid = g.add('Units', d)
        for tab in LINKS:
            for r in rows(tab, UnitId=src): g.add(tab, r, {'UnitId': uid})
        for m in rows('ModificationsJson', UnitId=src):
            nm = g.add('ModificationsJson', m, {'UnitId': uid})
            for o in rows('OptionsJson', ModificationId=m['Id']): g.add('OptionsJson', o, {'ModificationId': nm})
        g.add('SpecializationAvailabilitiesJson', sas[0], {'UnitId': uid})
        for tab in LINKS + ('ModificationsJson',):
            ok(len(rows(tab, UnitId=uid)) == len(rows(tab, UnitId=src)), (name, tab, 'copied'))
        res[name + ' v2'] = {'unit': uid, 'copy_of': src, 'hud': U[src]['HUDName'] + ' v2', 'cost': U[src]['Cost'], 'cards': sas[0]['MaxAvailabilityXp0']}
    rec['roc_v2_1204'] = res
    print('ROC V2 CARDS', [(v['unit'], v['hud']) for v in res.values()])
