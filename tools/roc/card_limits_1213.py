"""ROC cards a deck may take (MaxAvailabilityXp0), Tim Gery 13 Dec 2026 18:33 UTC (#roc): "Adjustments to ROC-specific Weapon Loadout Capacities
ROC Marine: +6 to maximum loadout capacity / CM-12: ... set to 4 / MTWV: ... 6 / HEMTT: ... 2 / Mirage 2000-5: ... 2 / F-CK-1 A MLU: ... 3".
"Loadout capacity" read as the deck card limit, as in his earlier "maximum carry limit for the CM25 TOW to 4 cards" (roc.py CARD_LIMIT).
Tim Gery 18:37 UTC corrected the Marine: "ROC Marines: 4 → 6" (not +6 = 10).
Only these ROC cards change; their vanilla parents and the v2 copies keep theirs. Runs after fck1_split_1204.py (the A MLU card is made there)."""
SET = {'ROC Marine': 6, 'ROC CM-12': 4, 'ROC MTWV': 6, 'ROC HEMTT': 2, 'ROC Mirage 2000-5': 2, 'ROC F-CK-1 A MLU': 3}


def apply(t, g, ok, rec):
    U, SA = t['Units'], t['SpecializationAvailabilitiesJson']
    out = {}
    for name in SET:
        uid = [i for i, u in U.items() if u and u.get('Name') == name]
        sas = sorted((r for r in SA.values() if r and r['UnitId'] in uid), key=lambda r: r['Id'])
        ok(len(uid) == 1 and len(sas) == 1, ('ROC card limit: one card', name, uid, len(sas)))
        was = sas[0]['MaxAvailabilityXp0']
        new = SET[name]
        g.put('SpecializationAvailabilitiesJson', sas[0]['Id'], {'MaxAvailabilityXp0': new})
        ok(SA[sas[0]['Id']]['MaxAvailabilityXp0'] == new, ('ROC card limit readback', name, new))
        out[U[uid[0]]['HUDName'].strip()] = f'{was} -> {new}'
    rec['roc_card_limits_1213'] = out
    return out
