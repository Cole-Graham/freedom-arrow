"""Z-10 family at armour 20 (Osama 1 Dec 2026 23:19 PST, thread 1572407822849810463 "China cosmetic work": "Z-10 variants and Z-21 are 20
armor, Z-19 stays 10 armor"). Helicopters carry an armour value of their own (ArmorsJson.ArmorValue, the shield figure on the card: AH-1W/Z 10,
AH-64D 20, Ka-52 30), separate from health (MaxHealthPoints, 15 on every attack helicopter).
CORRECTED 3 Dec 2026 09:0x (Osama: "I said armor though not HP?"): from 0.9.9b-rc.3 to 0.9.10 this file raised their HEALTH 15 -> 20 and left the
armour alone. Now:
- Z-10, Z-10K, Air Force Z-10, Z-10U share the AH-1W/Z row (101, armour 10): they get their own copy with armour 20, health 15, so the US
  helicopters keep 10.
- Recon Z-10 / Recon Z-10K have their own rows: armour 10 -> 20, health stays 15.
- Z-21 / Recon Z-21 stay on the AH-64D row (8): armour already 20, health 15. Nothing to change.
- Z-19 family: armour 10, as Osama said; not touched."""
Z10 = (913, 978, 1239, 1270)
Z21 = (1104, 1135)
Z10_RECON = (1130, 1131)
ARMOR = 20
HP = 15


def apply(t, g, ok, rec):
    U, UA, AR = t['Units'], t['UnitArmorsJson'], t['ArmorsJson']
    rows = lambda uid: [r for r in sorted(UA.values(), key=lambda r: r['Id']) if r and r['UnitId'] == uid]
    names = {u: U[u]['Name'] for u in Z10 + Z21 + Z10_RECON}
    ok(names == {913: 'PLA Z-10K', 978: 'PLA Z-10', 1239: 'PLA Air Force Z-10', 1270: 'PLA Z-10U', 1104: 'PLA Catalogue Z-21', 1135: 'PLA Recon Z-21',
                 1130: 'PLA Recon Z-10K', 1131: 'PLA Recon Z-10'}, ('helicopter rows', names))
    ok(all([r['ArmorId'] for r in rows(u)] == [101] for u in Z10) and AR[101]['ArmorValue'] == 10 and AR[101]['MaxHealthPoints'] == HP, ('Z-10 family on AH-1 row 101',))
    new = g.add('ArmorsJson', AR[101], {'Name': f'PLA Z-10 family ArmorsJson Armor{ARMOR}', 'ArmorValue': ARMOR})
    for u in Z10:
        for r in rows(u): g.put('UnitArmorsJson', r['Id'], {'ArmorId': new})
    out = {'PLA Z-10 family': {'row': new, 'units': list(Z10)}}
    for u in Z10_RECON:
        (r,) = rows(u);a = AR[r['ArmorId']]
        ok(a['MaxHealthPoints'] == HP and sum(1 for x in UA.values() if x and x['ArmorId'] == r['ArmorId']) == 1, (u, 'own row'))
        g.put('ArmorsJson', r['ArmorId'], {'ArmorValue': ARMOR});out[U[u]['Name']] = r['ArmorId']
    ok(all([r['ArmorId'] for r in rows(u)] == [8] for u in Z21) and AR[8]['ArmorValue'] == ARMOR and AR[8]['MaxHealthPoints'] == HP, 'Z-21 on AH-64D row 8: armour 20, health 15')
    ok(AR[101]['ArmorValue'] == 10 and AR[101]['MaxHealthPoints'] == HP, 'US AH-1 row untouched')
    ok(all(AR[rows(u)[0]['ArmorId']]['ArmorValue'] == ARMOR and AR[rows(u)[0]['ArmorId']]['MaxHealthPoints'] == HP for u in Z10 + Z21 + Z10_RECON), 'Z-10 family and Z-21: armour 20, health 15')
    rec['osama_heli_hp_1201'] = out
    print('HELI ARMOR 1201', out)
