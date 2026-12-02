"""Z-10 family and Z-21 at 20 armour (Osama 1 Dec 2026 23:3x PST, thread 1572407822849810463 "China cosmetic work": "Z-10 variants and Z-21 are 20
armor, Z-19 stays 10 armor"). The card's armour figure for a helicopter is its health (MaxHealthPoints; every side armour value is 0).
- Z-10, Z-10K, Air Force Z-10, Z-10U share the AH-1W/Z armour row (101) and the Z-21 / Recon Z-21 share the AH-64D's (8): each group gets its own
  copy at 20, so the US helicopters keep 15. Recon Z-10 / Recon Z-10K have their own rows: set to 20.
- Z-19 family: not changed here (it is 15 in the data; asked in the thread)."""
Z10 = (913, 978, 1239, 1270)
Z21 = (1104, 1135)
Z10_RECON = (1130, 1131)
HP = 20


def apply(t, g, ok, rec):
    U, UA, AR = t['Units'], t['UnitArmorsJson'], t['ArmorsJson']
    rows = lambda uid: [r for r in sorted(UA.values(), key=lambda r: r['Id']) if r and r['UnitId'] == uid]
    names = {u: U[u]['Name'] for u in Z10 + Z21 + Z10_RECON}
    ok(names == {913: 'PLA Z-10K', 978: 'PLA Z-10', 1239: 'PLA Air Force Z-10', 1270: 'PLA Z-10U', 1104: 'PLA Catalogue Z-21', 1135: 'PLA Recon Z-21',
                 1130: 'PLA Recon Z-10K', 1131: 'PLA Recon Z-10'}, ('helicopter rows', names))
    out = {}
    for group, src, label in ((Z10, 101, 'PLA Z-10 family'), (Z21, 8, 'PLA Z-21')):
        ok(all([r['ArmorId'] for r in rows(u)] == [src] for u in group) and AR[src]['MaxHealthPoints'] == 15, (label, 'shared row', src))
        new = g.add('ArmorsJson', AR[src], {'Name': f'{label} ArmorsJson HP{HP}', 'MaxHealthPoints': HP})
        for u in group:
            for r in rows(u): g.put('UnitArmorsJson', r['Id'], {'ArmorId': new})
        out[label] = {'row': new, 'units': list(group)}
    for u in Z10_RECON:
        (r,) = rows(u);ok(AR[r['ArmorId']]['MaxHealthPoints'] == 15 and sum(1 for x in UA.values() if x and x['ArmorId'] == r['ArmorId']) == 1, (u, 'own row'))
        g.put('ArmorsJson', r['ArmorId'], {'MaxHealthPoints': HP});out[U[u]['Name']] = r['ArmorId']
    ok(AR[101]['MaxHealthPoints'] == 15 and AR[8]['MaxHealthPoints'] == 15, 'US AH-1 / AH-64 rows untouched')
    ok(all(AR[rows(u)[0]['ArmorId']]['MaxHealthPoints'] == HP for u in Z10 + Z21 + Z10_RECON), 'Z-10 family and Z-21 at 20')
    rec['osama_heli_hp_1201'] = out
    print('HELI HP 1201', out)
