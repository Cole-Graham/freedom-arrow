"""Every tank gun says its calibre. Osama 31 Dec 2026 23:0x, thread 1567745029781454889: "for tanks, the weapon itself should say the caliber, like the M8 M35 missing its 105mm". Most guns of the base game do already
("M256 120mm"); the same form for the ones that do not: every main gun (weapon type 110) and the two autocannons that are the main weapon of a tank (M10 Booker XM913, BMPT Terminator). Names only."""
MAIN = 110
# old name: (short name, calibre). Short since 1 Jan 2027 (Virgil V848 E): the weapon list of the card has 96 units for a name, then it shows three dots (weapon_name_width.py)
NAMES = {'M35': ('M35', 105), '2A46M-1': ('2A46M1', 125), '2A46M-2': ('2A46M2', 125), '2A46M-5-01': ('2A46M5', 125), '2A28 Grom': ('Grom', 73), 'Rh-130 L/52': ('Rh-130', 130), 'Rheinmetall Rh-120 L/44': ('Rh-120', 120)}
STAYS = {'2A46M-4': 125}   # "2A46M4 125mm" is 96.1 wide, a tenth too much: the base game's name stays
AUTO = {658: ('XM913', 'XM913', 50), 338: ('Twin 2А42', '2x 2А42', 30)}


def apply(t, g, ok, rec):
    W, A = t['WeaponsJson'], t['AmmunitionsJson']; rounds = {}
    for r in t['WeaponAmmunitionsJson'].values():
        if r: rounds.setdefault(r['WeaponId'], set()).add((A[r['AmmunitionId']]['HUDName'] or '').strip())
    todo = {i: (w['HUDName'].strip(), *NAMES.get(w['HUDName'].strip(), (None, None))) for i, w in W.items() if w and w['Type'] == MAIN and i in rounds and 'mm' not in w['HUDName'] and 'мм' not in w['HUDName'] and w['HUDName'].strip() not in STAYS}
    ok(all(mm for _, _, mm in todo.values()) and {n for n, _, _ in todo.values()} == set(NAMES), ('main guns without a calibre', todo))
    for i, (n, s, mm) in AUTO.items(): ok(W[i]['HUDName'].strip() == n, (i, n)); todo[i] = n, s, mm
    new = {f'{s} {mm}mm' for _, s, mm in todo.values()}; ok(len(new) == len({n for n, _, _ in todo.values()}) and not [w['Name'] for i, w in W.items() if w and i not in todo and (w['HUDName'] or '').strip() in new], ('two different guns with one name', sorted(new)))
    for i, (n, s, mm) in todo.items():
        said = {x for x in rounds[i] if x[:3].strip('mx ').isdigit()}; ok(all(int(''.join(c for c in x[:3] if c.isdigit())) == mm for x in said), (i, n, mm, 'the rounds say the same', sorted(said)))
        g.put('WeaponsJson', i, {'HUDName': f'{s} {mm}mm'})
    rec['osama_tank_caliber_1231'] = {str(i): W[i]['HUDName'] for i in sorted(todo)}; return rec['osama_tank_caliber_1231']
