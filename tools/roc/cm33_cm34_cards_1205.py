"""CM-33 and CM-34 back in the Armory vehicle tab (Tim Gery 5 Dec 2026 04:2x, #roc: "I would like the CM33 and CM34 to also appear in the vehicle
section of the Armory."). Since 2 Dec they were transport-only (roc.py TRANSPORT_ONLY, then the CM-32 unit-variant slot made them
IsUnitModification with no spec row). Each gets its own ROC spec row again, so it is a card in the vehicle tab (CategoryType 2, from the
Stryker ICV) and stays an infantry transport (the transport links on the squads' rows are unchanged). The CM-32, CM-21 and AAV7 stay
transport-only. Runs inside g.scope('roc') after the IDF scripts, so no earlier ROC row ID moves."""
CARDS = ('ROC CM-33', 'ROC CM-34')
TEMPLATE = 'ROC CM-11'   # a ROC vehicle card: its spec row is the template (spec, XP columns)


def apply(t, g, ok, rec):
    U, TA = t['Units'], t['TransportAvailabilitiesJson']

    def rows(tab, **kw):
        return sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])

    uid = {u['Name']: i for i, u in U.items() if u and u.get('Name') in CARDS + (TEMPLATE,)}
    (tsa,) = rows('SpecializationAvailabilitiesJson', UnitId=uid[TEMPLATE])
    n = max([r['MaxAvailabilityXp0'] for r in rows('SpecializationAvailabilitiesJson', UnitId=22)] or [4])   # roc.py rule: parent Stryker ICV's, else 4
    out = {}
    for name in CARDS:
        u = uid[name]; links = sorted(r['SpecializationAvailabilityId'] for r in TA.values() if r and r['UnitId'] == u)
        ok(U[u]['IsUnitModification'] and U[u]['DisplayInArmory'] and U[u]['CategoryType'] == 2 and U[u]['Type'] != 2
           and not rows('SpecializationAvailabilitiesJson', UnitId=u) and links, (name, 'transport-only before the change', U[u]['IsUnitModification']))
        g.put('Units', u, {'IsUnitModification': False})
        g.add('SpecializationAvailabilitiesJson', tsa, {'UnitId': u, 'MaxAvailabilityXp0': n})
        (sa,) = rows('SpecializationAvailabilitiesJson', UnitId=u)
        ok(sa['SpecializationId'] == tsa['SpecializationId'] and not U[u]['IsUnitModification']
           and sorted(r['SpecializationAvailabilityId'] for r in TA.values() if r and r['UnitId'] == u) == links,
           (name, 'own ROC card in the vehicle tab, transport links kept', sa))
        out[U[u]['HUDName']] = {'unit': u, 'cost': U[u]['Cost'], 'cards': n, 'transport_for': len(links)}
    for name in ('ROC CM-32', 'ROC CM-21', 'ROC AAV7'):
        (u,) = [i for i, x in U.items() if x and x.get('Name') == name]
        ok(not rows('SpecializationAvailabilitiesJson', UnitId=u), (name, 'stays transport-only'))
    rec['roc_cm33_cm34_cards_1205'] = out
    print('ROC CM-33/CM-34 CARDS', out)
