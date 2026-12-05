"""CM-33 and CM-34 shown in the Armory like the CM-32, still transport-only (Tim Gery 5 Dec 2026, #roc). 04:2x: "I would like the CM33 and CM34
to also appear in the vehicle section of the Armory"; 04:3x, after they were given cards: "I want to keep using the CM33 and CM34 as transport
vehicles for the infantry, rather than having them listed separately in the vehicle category. I simply want the CM33 and CM34 to appear in the
preview section within the Armory."
The CM-32 unit-variant slot (roc.py VARIANTS) marked both IsUnitModification; the slot was removed on 2 Dec (VARIANTS_OFF), but the flag stayed,
so they were the only ROC transports hidden from the Armory unit list. This clears the flag, so they match the CM-32 and CM-21: DisplayInArmory,
not a unit modification, no ROC spec row (no deck card), every infantry transport link kept. Runs inside g.scope('roc') after the IDF scripts."""
CARDS = ('ROC CM-33', 'ROC CM-34')
LIKE = ('ROC CM-32', 'ROC CM-21')   # transport-only ROC vehicles the Armory already shows


def apply(t, g, ok, rec):
    U, TA, O = t['Units'], t['TransportAvailabilitiesJson'], t['OptionsJson']

    def rows(tab, **kw):
        return sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])

    uid = {u['Name']: i for i, u in U.items() if u and u.get('Name') in CARDS + LIKE}
    state = lambda u: (U[u]['DisplayInArmory'], U[u]['IsUnitModification'], U[u]['CategoryType'], bool(rows('SpecializationAvailabilitiesJson', UnitId=u)))
    ok(all(state(uid[n]) == (True, False, 2, False) for n in LIKE), ('CM-32 / CM-21 template state', {n: state(uid[n]) for n in LIKE}))
    out = {}
    for name in CARDS:
        u = uid[name]; links = sorted(r['SpecializationAvailabilityId'] for r in TA.values() if r and r['UnitId'] == u)
        ok(state(u) == (True, True, 2, False) and links and not any(o and o.get('ReplaceUnitId') == u for o in O.values()),
           (name, 'hidden variant flag left from the removed CM-32 slot, no option swaps to it', state(u)))
        g.put('Units', u, {'IsUnitModification': False})
        ok(state(u) == state(uid['ROC CM-32']) and sorted(r['SpecializationAvailabilityId'] for r in TA.values() if r and r['UnitId'] == u) == links,
           (name, 'shown in the Armory like the CM-32, no deck card, transport links kept', state(u)))
        out[U[u]['HUDName']] = {'unit': u, 'cost': U[u]['Cost'], 'transport_for': len(links)}
    rec['roc_cm33_cm34_armory_1205'] = out
    print('ROC CM-33/CM-34 ARMORY', out)
