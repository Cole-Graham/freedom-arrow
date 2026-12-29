"""FV432 Bulldog, Osama 28 Dec 2026, 22:10 PST: "bulldog gets 700HEAT front and side armor but only 75 KE armor all around" (V263).
HEAT front and sides 700; KE front, sides and rear 75. HEAT rear and top, KE top and health stay. The card's armour options pointed at the shared rows of the M113A3, so the Bulldog gets two rows of its own; the cage armour keeps
its step above the standard armour. Price unchanged (25): the base game charges 25 for reactive armour on its carriers (M1283 AMPV, Stryker), so 50 would be the rule."""
UNIT, HEAT, KE = 'UK Bulldog', 700, 75
SIDES = ('HeatArmorFront', 'HeatArmorRear', 'HeatArmorSides', 'HeatArmorTop', 'KinArmorFront', 'KinArmorRear', 'KinArmorSides', 'KinArmorTop')


def apply(t, g, ok, rec):
    U, A = t['Units'], t['ArmorsJson']; rows = lambda tab, **kw: sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])
    u, = [i for i, r in U.items() if r and r.get('Name') == UNIT]; m, = [m for m in rows('ModificationsJson', UnitId=u) if m['UIName'] == 'Custom_Slot_Armor']; base, cage = sorted(rows('OptionsJson', ModificationId=m['Id']), key=lambda o: o['Order'] or 0); links = rows('UnitArmorsJson', UnitId=u)
    a, b = A[base['ArmorId']], A[cage['ArmorId']]; ok(a['Name'].strip() == 'Armor M113A3 Base' and b['Name'].strip() == 'Armor M113A3 SLAT' and len(links) == 2, ('the M113A3 rows', a['Name'], b['Name']))
    new = {**{k: a[k] for k in SIDES}, 'HeatArmorFront': HEAT, 'HeatArmorSides': HEAT, 'KinArmorFront': KE, 'KinArmorSides': KE, 'KinArmorRear': KE}; step = {k: new[k] + b[k] - a[k] for k in SIDES}; out = {}
    for o, src, val, link, name in ((base, a, new, links[0], 'Armor UK Bulldog'), (cage, b, step, links[1], 'Armor UK Bulldog SLAT')):
        i = g.add('ArmorsJson', src, {'Name': name, **val}); g.put('OptionsJson', o['Id'], {'ArmorId': i}); g.put('UnitArmorsJson', link['Id'], {'ArmorId': i}); out[o['UIName']] = {'row': i, 'cost': o['Cost'], **val}
    rec['osama_bulldog_1228'] = {'unit': u, 'cost': U[u]['Cost'], 'armour': out}; return rec['osama_bulldog_1228']
