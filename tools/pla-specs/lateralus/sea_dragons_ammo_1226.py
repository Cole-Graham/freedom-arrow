"""Sea Dragons 蛟龙 (1191): QCQ-05 ammunition 20 -> 160 per man (Lateralus 26 Dec 2026 15:1x PST, thread 1568104480459722894: "Yes fix it").
20 is the downed pilot's MP5SD6 amount; the other SMG squads have 160 (KNT MP5SD6, Snow Leopards QCQ-171), shown as 480 on the card for one man
(x HUDMultiplier 3). infantry_ammo_1122.py raised the QCW-05 rows; this squad's QCQ-05 is another weapon row and kept the old amount."""
UNIT, OLD, KNT_ROW = 1191, 20, 3034


def apply(t, g, ok, rec):
    W, WA = t['WeaponsJson'], t['WeaponAmmunitionsJson']
    knt = WA[KNT_ROW]
    ok(W[knt['WeaponId']]['HUDName'].strip() == 'MP5SD6' and knt['Quantity'] == 160, ('KNT MP5SD6 row', knt))
    ok(t['Units'][UNIT]['HUDName'] == 'Sea Dragons 蛟龙', 'Sea Dragons 蛟龙 1191')
    rows = [r for r in WA.values() if r and r['UnitId'] == UNIT and W[r['WeaponId']]['HUDName'].strip() == 'QCQ-05']
    ok(len(rows) == 1 and rows[0]['Quantity'] == OLD, ('one QCQ-05 row at 20', rows))
    g.put('WeaponAmmunitionsJson', rows[0]['Id'], {'Quantity': knt['Quantity']})
    rec['sea_dragons_ammo_1226'] = {'row': rows[0]['Id'], 'quantity': [OLD, WA[rows[0]['Id']]['Quantity']]}
    ok(rec['sea_dragons_ammo_1226']['quantity'][1] == 160, 'QCQ-05 160')
    return rec['sea_dragons_ammo_1226']
