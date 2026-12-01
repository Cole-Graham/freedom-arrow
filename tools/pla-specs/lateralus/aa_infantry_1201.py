"""AA infantry prices and armour (Lateralus 1 Dec 2026 13:2x PST, thread 1568104480459722894, "queue it up").
Card price = Units.Cost; a loadout that swaps to another unit row keeps that row at base + option (audit_swap_prices.py), so each swap row
moves with its card. Infantry "Armor" on the card = ArmorsJson.ArmorValue; the two China teams link the existing 4-man row with armour 8
('Armor Infantry Shock 4Men', 20 HP as before) instead of a new row (Lateralus 26 Nov: reuse rows).
- QW-12 Patrol 60 -> 45, armour 6 -> 8;  QW-2 Team 65 -> 50, armour 6 -> 8;  Marine QW-2 Team 70 -> 60
- Troopers AA 55 -> 50 (its armour is already 6; '+RPG' swap row 706 70 -> 65)
- Pararescue: STT loadout +0 -> +15 (swap row 342 60 -> 75)
- Spetsnaz GRU 70 -> 75; Verba loadout default and +0 (row 417 75); Verba + RPG-28 +5 -> +10 (row 125 is the card itself); RPG-28 +30 -> +25 (row 346 100)
- VDV Igla 50 -> 35; PZRK Verba 60 -> 40; PZRK Igla (base loadout Igla-N) 60 -> 40, Igla-S option stays +10 (row 356 70 -> 50)
- Motostrelki Igla 50 -> 45 ('+RPG' swap row 704 50 -> 45)"""
COST = {1145: ('QW-12 Patrol 防空巡逻', 60, 45), 1153: ('QW-2 Team', 65, 50), 1194: ('Marine QW-2 Team', 70, 60), 413: ('Troopers AA', 55, 50),
        706: ('Troopers AA', 70, 65), 342: ('STT', 60, 75), 125: ('Spetsnaz GRU Mix', 70, 75), 417: ('Spetsnaz GRU AA', 75, 75),
        346: ('Spetsnaz GRU AT', 100, 100), 109: ('VDV Igla', 50, 35), 134: ('PZRK Verba', 60, 40), 120: ('PZRK Igla', 60, 40),
        356: ('PZRK Igla-S', 70, 50), 404: ('Motostrelki Igla', 50, 45), 704: ('Motostrelki Igla', 50, 45)}
OPTION = {1489: ('Squad STT', 0, 15, None), 1857: ('Squad SpetsnazGRU AA', 5, 0, True), 1496: ('Squad SpetsnazGRU Mix', 5, 10, False),
          1497: ('Squad SpetsnazGRU AT', 30, 25, None), 1515: ('Squad PZRKIgla S', 10, 10, None)}
ARMOR = {1145: (2012075, 80), 1153: (2012282, 2012281)}   # unit: (UnitArmorsJson row, armour row now) -> 276
SHOCK4 = 276


def apply(t, g, ok, rec):
    U, O, M, UA, AR = t['Units'], t['OptionsJson'], t['ModificationsJson'], t['UnitArmorsJson'], t['ArmorsJson']
    for uid, (name, old, new) in COST.items():
        ok(U[uid]['HUDName'].strip() == name and U[uid]['Cost'] == old and not U[uid].get('OriginalCost'), ('price before', uid, U[uid]['HUDName'], U[uid]['Cost']))
        g.put('Units', uid, {'Cost': new})
    for oid, (name, old, new, default) in OPTION.items():
        ok(O[oid]['Name'] == name and O[oid]['Cost'] == old, ('option before', oid, O[oid]['Name'], O[oid]['Cost']))
        g.put('OptionsJson', oid, {'Cost': new} | ({} if default is None else {'IsDefault': default}))
    ok(AR[SHOCK4]['Name'] == 'Armor Infantry Shock 4Men' and AR[SHOCK4]['ArmorValue'] == 8 and AR[SHOCK4]['MaxHealthPoints'] == 20, 'Shock 4Men row: armour 8, 20 HP')
    for uid, (row, arm) in ARMOR.items():
        ok(UA[row]['UnitId'] == uid and UA[row]['ArmorId'] == arm and AR[arm]['ArmorValue'] == 6 and AR[arm]['MaxHealthPoints'] == 20, ('armour before', uid))
        g.put('UnitArmorsJson', row, {'ArmorId': SHOCK4})
    ok(all(AR[r['ArmorId']]['ArmorValue'] == 6 for r in UA.values() if r and r['UnitId'] in (413, 706)), 'Troopers AA armour already 6')
    ok([o['Id'] for o in O.values() if o and o['ModificationId'] == 411 and o.get('IsDefault')] == [1857], 'Spetsnaz GRU: Verba is the one default')
    # every swap row = card + option (the build's audit_swap_prices.py rule), for the cards changed here
    for o in O.values():
        if not o:continue
        b = M.get(o['ModificationId'], {}).get('UnitId'); r = o.get('ReplaceUnitId')
        if b in COST and r and r != b:ok(U[r]['Cost'] == U[b]['Cost'] + o['Cost'], ('swap row = card + option', b, o['Id'], r, U[r]['Cost']))
    rec['aa_infantry_1201'] = {f'{n.strip()} ({u})': [o, c] for u, (n, o, c) in COST.items()} | {f'option {n}': [o, c] for n, o, c, _ in OPTION.values()} | {'armour 8': ['QW-12 Patrol', 'QW-2 Team']}
    print('AA INFANTRY 1201', rec['aa_infantry_1201'])
