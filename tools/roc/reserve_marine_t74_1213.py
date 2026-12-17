"""ROC Reserve Marine: its own 'T74 (Reserve)' (Tim Gery 13 Dec 2026 18:1x UTC #roc: "Add a standalone T74 (Reserve) to replace the T74 used by
the "Reserve Marine" unit in the ROC specialization; the stats remain unchanged"). A copy of the shared ROC T74 weapon row with only Name and
HUDName changed; same round and ammo rows. Every other T74 user (Riflemen squads, vehicle mounts) keeps the shared row. Runs after every other
ROC squad row, before death_order_1213.py."""
CARD = 'ROC Reserve Marine'


def apply(t, g, ok, rec):
    W, WA, SM, SW = (t[k] for k in ('WeaponsJson', 'WeaponAmmunitionsJson', 'SquadMembersJson', 'SquadWeaponsJson'))
    uid = rec['roc']['cards'][CARD]['unit']
    old = {m['PrimaryWeaponId'] for m in SM.values() if m and m['UnitId'] == uid and W[m['PrimaryWeaponId']]['HUDName'].strip() == 'T74'}
    ok(len(old) == 1, (CARD, 'one T74 weapon', old))
    (ow,) = old
    # Tim Gery 13 Dec 18:1x UTC (#roc): "Rename T74 (Reserve) to M240B" (shown name; no other weapon is named M240B).
    ok(not any(w and (w.get('HUDName') or '').strip() == 'M240B' for w in W.values()), 'no other weapon named M240B')
    nw = g.add('WeaponsJson', W[ow], {'Name': 'ROC M240B (Reserve Marine)', 'HUDName': 'M240B'})
    n = 0
    for m in SM.values():
        if m and m['UnitId'] == uid and m['PrimaryWeaponId'] == ow: g.put('SquadMembersJson', m['Id'], {'PrimaryWeaponId': nw}); n += 1
    for tab in (SW, WA):
        for r in tab.values():
            if r and r['UnitId'] == uid and r['WeaponId'] == ow: g.put('SquadWeaponsJson' if tab is SW else 'WeaponAmmunitionsJson', r['Id'], {'WeaponId': nw})
    skip = {'Id', 'Name', 'HUDName'}
    left = sorted({r['UnitId'] for r in WA.values() if r and r['WeaponId'] == ow})
    ok(n == 3 and {k: v for k, v in W[nw].items() if k not in skip} == {k: v for k, v in W[ow].items() if k not in skip}
       and not any(r and r['UnitId'] == uid and r['WeaponId'] == ow for tab in (SW, WA) for r in tab.values()) and uid not in left and left,
       (CARD, 'M240B (was T74 (Reserve)): 3 gunners, T74 stats, shared T74 kept elsewhere', n, left))
    out = {'unit': uid, 'weapon': f'{ow} -> {nw}', 'gunners': n, 'rounds': {r['AmmunitionId']: r['Quantity'] for r in WA.values() if r and r['UnitId'] == uid and r['WeaponId'] == nw},
           'shared_t74_units': len(left)}
    rec['roc_reserve_marine_t74_1213'] = out
    return out
