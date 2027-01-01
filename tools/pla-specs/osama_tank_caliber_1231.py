"""Every tank gun says its calibre. Osama 31 Dec 2026 23:0x, thread 1567745029781454889: "for tanks, the weapon itself should say the caliber, like the M8 M35 missing its 105mm". Most guns of the base game do already
("M256 120mm"); the same form for the ones that do not: every main gun (weapon type 110) and the two autocannons that are the main weapon of a tank (M10 Booker XM913, BMPT Terminator). Names only."""
MAIN = 110
NAMES = {'M35': 105, '2A46M-1': 125, '2A46M-2': 125, '2A46M-4': 125, '2A46M-5-01': 125, '2A28 Grom': 73, 'Rh-130 L/52': 130, 'Rheinmetall Rh-120 L/44': 120}
AUTO = {658: ('XM913', 50), 338: ('Twin 2А42', 30)}


def apply(t, g, ok, rec):
    W, A = t['WeaponsJson'], t['AmmunitionsJson']; rounds = {}
    for r in t['WeaponAmmunitionsJson'].values():
        if r: rounds.setdefault(r['WeaponId'], set()).add((A[r['AmmunitionId']]['HUDName'] or '').strip())
    todo = {i: (w['HUDName'].strip(), NAMES.get(w['HUDName'].strip())) for i, w in W.items() if w and w['Type'] == MAIN and i in rounds and 'mm' not in w['HUDName'] and 'мм' not in w['HUDName']}
    ok(all(mm for _, mm in todo.values()) and {n for n, _ in todo.values()} == set(NAMES), ('main guns without a calibre', todo))
    for i, (n, mm) in AUTO.items(): ok(W[i]['HUDName'].strip() == n, (i, n)); todo[i] = n, mm
    for i, (n, mm) in todo.items():
        said = {x for x in rounds[i] if x[:3].strip('mx ').isdigit()}; ok(all(int(''.join(c for c in x[:3] if c.isdigit())) == mm for x in said), (i, n, mm, 'the rounds say the same', sorted(said)))
        g.put('WeaponsJson', i, {'HUDName': f'{n} {mm}mm'})
    rec['osama_tank_caliber_1231'] = {str(i): W[i]['HUDName'] for i in sorted(todo)}; return rec['osama_tank_caliber_1231']
