"""Mk.48 close quarter, Marine Raiders and Delta Force 100 points (Lateralus 27 Dec 2026 16:35 PST, thread Lateralus4 1580640410185764885):
"Mk. 48: Give it close quarter capability. Marine Raiders: Base price 90 -> 100, both loadouts should be +0. Delta Force: Base price 95 -> 100, both
loadouts +0".
- Mk.48 (weapon 531: Green Berets, Rangers RRC, Marine Raiders Standoff): Weapons.CQC, so it also fires in close-quarters fights
  (GetCQCDamageInfo, docs/engine/infantry-dual-weapons.md). Its round 621 already has no minimum range.
- QJY-201 (2012411, Tiger Brigade) gets the flag too: he made it an exact Mk.48 clone on 26 Nov (china_mg_clones_1126.py).
- Marine Raiders: card 70 (Close Quarters) 90 -> 100, option 1520 +10 -> +0; Standoff 1521 stays +0, its loadout row 359 90 -> 100.
- Delta Force: card 150 (Close Quarters) 95 -> 100, option 1849 stays +0; Standoff 1850 +5 -> +0, its loadout row 411 stays 100.
A loadout row costs base + option (audit_swap_prices)."""
MK48, QJY201 = 531, 2012411
SQUADS = {'Marine Raiders': (70, 359, 423, 1520, 1521, (90, 10, 0, 90)), 'Delta Force': (150, 411, 518, 1849, 1850, (95, 0, 5, 100))}


def apply(t, g, ok, rec):
    U, O, M, W, A = (t[k] for k in ('Units', 'OptionsJson', 'ModificationsJson', 'WeaponsJson', 'AmmunitionsJson'))
    for w, name in ((MK48, 'Mk.48'), (QJY201, 'QJY-201')):
        rounds = {r['AmmunitionId'] for r in t['WeaponAmmunitionsJson'].values() if r and r['WeaponId'] == w}
        ok(W[w]['HUDName'] == name and not W[w]['CQC'] and rounds and all(not A[a].get('MinimalRange') for a in rounds), (name, 'before', W[w]['CQC'], rounds))
        g.put('WeaponsJson', w, {'CQC': True})
    out = {'close_quarter': ['Mk.48', 'QJY-201']}
    for name, (card, row, slot, cq, so, before) in SQUADS.items():
        opts = sorted((o for o in O.values() if o and o.get('ModificationId') == slot), key=lambda o: o['Id'])
        ok(U[card]['HUDName'].strip() == U[row]['HUDName'].strip() == name and U[row].get('IsUnitModification') and not U[card].get('OriginalCost') and not U[row].get('OriginalCost'), (name, 'rows'))
        ok(M[slot]['UnitId'] == card and [(o['Id'], o['UIName'], o['ReplaceUnitId']) for o in opts] ==
           [(cq, 'Custom_Option_Closequarters', card), (so, 'Custom_Option_Standoff', row)], (name, 'loadout slot', opts))
        ok((U[card]['Cost'], O[cq]['Cost'], O[so]['Cost'], U[row]['Cost']) == before, (name, 'prices before'))
        ok({o['Id'] for o in O.values() if o and o.get('ReplaceUnitId') in (card, row)} == {cq, so}, (name, 'reached only by its own slot'))
        for i in (card, row): g.put('Units', i, {'Cost': 100})
        for i in (cq, so): g.put('OptionsJson', i, {'Cost': 0})
        out[name] = {'base': [before[0], 100], 'Close Quarters': [before[0] + before[1], 100], 'Standoff': [before[0] + before[2], 100]}
    rec['mk48_raiders_delta_1227'] = out
    return out
