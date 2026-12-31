"""M60A3 TTS: the default choice of its turret slot still read "M60A1" (the card is a copy of the US M60A1). Text only (Osama 30 Dec 2026 18:0x, Virgil V544)."""
CARD, OLD, NEW = 'ROC M60A3 TTS', 'M60A1', 'M60A3 TTS'


def apply(t, g, ok, rec):
    U, M, O = t['Units'], t['ModificationsJson'], t['OptionsJson']
    (uid,) = [i for i, u in U.items() if u and u.get('Name') == CARD]
    slots = {i for i, m in M.items() if m and m['UnitId'] == uid and m['UIName'] == 'Custom_Slot_Unit_variant'}
    opts = lambda: {i: dict(o) for i, o in O.items() if o and o['ModificationId'] in slots}
    was = opts(); (i,) = [i for i, o in was.items() if o['UIName'] == OLD]
    ok(was[i]['IsDefault'] and not was[i]['ReplaceUnitId'], (CARD, 'the old name is on the default choice', was[i]))
    g.put('OptionsJson', i, {'UIName': NEW})
    if was[i]['ReplaceUnitName'] == OLD: g.put('OptionsJson', i, {'ReplaceUnitName': NEW})
    now = opts()
    ok(now.keys() == was.keys() and all({k for k in now[j] if now[j][k] != was[j][k]} <= ({'UIName', 'ReplaceUnitName'} if j == i else set()) for j in now) and OLD not in [o['UIName'] for o in now.values()], (CARD, 'only the text changed'))
    rec['osama_m60a3_name_1230'] = out = {'option': i, 'names': [o['UIName'] for o in now.values()], 'replace_name': [was[i]['ReplaceUnitName'], now[i]['ReplaceUnitName']], 'cost': now[i]['Cost']}
    return out
