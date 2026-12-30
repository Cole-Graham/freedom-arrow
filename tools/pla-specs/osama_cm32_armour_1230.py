"""CM-32 armour as the ACV's (Osama 30 Dec 2026 03:57: "CM-32 armor (and uparmored) should have the same armor profile as the ACV"; Virgil V465: its hull sisters CM-33, CM-34 and CM-34 AACV follow). The ACV as it is on ITS CARD IN THE
MOD, not the base game's old rows 143 and 308: plain HEAT 60 / 30 / 40 / 30 (front, rear, sides, top), kinetic the same; uparmoured HEAT 350 / 30 / 400 / 30, kinetic 60 / 30 / 60 / 30; 12 health both. The option costs 10 on both.
Read from the ACV's finished rows, so it follows them if they move before this step. Prices, seats, weapons and speed stay."""
ACV, CARDS = 'ACV', ('ROC CM-32', 'ROC CM-33', 'ROC CM-34', 'ROC CM-34 AACV')
KEEP = ('Id', 'Name', 'IsDefault', 'ModelFileName')


def apply(t, g, ok, rec, dev):
    if not dev: return {}   # a release build has no Taiwanese units
    U, A, O = t['Units'], t['ArmorsJson'], t['OptionsJson']; rows = lambda tab, **kw: sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])
    def unit(n): ids = [i for i, r in U.items() if r and (r.get('Name') or '').strip() == n]; ok(len(ids) == 1, (n, 'one unit', ids)); return ids[0]
    def slot(u):
        s, = [m for m in rows('ModificationsJson', UnitId=u) if m['UIName'] == 'Custom_Slot_Armor']; o = sorted((o for o in rows('OptionsJson', ModificationId=s['Id']) if o['ArmorId']), key=lambda o: o['Order']); ok(len(o) == 2 and o[0]['Cost'] == 0, (U[u]['Name'], 'plain and uparmoured', [(x['UIName'], x['Cost']) for x in o])); return o
    acv = slot(unit(ACV)); numbers = lambda a: {k: v for k, v in A[a].items() if k not in KEEP}; out = {'ACV': {'uparmoured costs': acv[1]['Cost']}}; mine = {unit(n) for n in CARDS}; done = {}
    for n in CARDS:
        for o, src in zip(slot(unit(n)), acv):
            a = o['ArmorId']; ok({r['UnitId'] for r in rows('UnitArmorsJson', ArmorId=a)} <= mine and done.setdefault(a, src['ArmorId']) == src['ArmorId'], (n, 'an armour row of these cards alone', a))
        out[n] = {'cost': U[unit(n)]['Cost'], 'uparmoured costs': slot(unit(n))[1]['Cost']}
    before = {a: numbers(a) for a in done}
    for a, s in done.items(): g.put('ArmorsJson', a, numbers(s)); ok(numbers(a) == numbers(s), (a, 'every number of the ACV row', s))
    show = lambda x: {'health': x['MaxHealthPoints'], **{k: [x[f'{k}Armor{p}'] for p in ('Front', 'Rear', 'Sides', 'Top')] for k in ('Heat', 'Kin')}}
    rec['osama_cm32_armour_1230'] = {**out, 'plain': show(numbers(acv[0]['ArmorId'])), 'uparmoured': show(numbers(acv[1]['ArmorId'])), 'rows': sorted(done), 'was': [show(before[a]) for a in sorted(done)][:2]}; return rec['osama_cm32_armour_1230']
