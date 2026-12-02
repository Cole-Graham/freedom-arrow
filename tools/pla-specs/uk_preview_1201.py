"""United Kingdom (Preview) spec and cards for the 5 UK models Osama downloaded (1 Dec 2026 10:4x PST, thread 1573418243715113213: "I downloaded
some UK vehicles can you apply the 5 step process", "and we add it in the preview as a UK faction", "make the union jack their spec symbol",
"there's 2 challengers too by the way, they go in the euro faction and their previw is for the time being dev only", 11:1x "stats can be whatever
since the unit card is hidden in armory").
Spec 80 under Eurocorp (country 5), a copy of spec 25 Germany (Preview) with icon FA_UK (the Union Jack as a white silhouette, ChinaUi.cs).
Like germany_cards_1123.py, each card is a full copy of a US unit WITH its options; stats, weapons and prices are placeholders, and the stat card
is hidden by PreviewCards.cs. FAModels draws the UK models (work/uk-20261201; models.json key = Name). Every build (Osama 1 Dec 21:5x "the UK preview is in the live version"; dev builds only before): the batch runs it inside g.scope('uk') (IDs from the uk block in mod/id-reservations.json) when roc_hook.dev_version."""
UK, EURO, GERMANY = 80, 5, 25
# Name: (HUDName, parent unit id, parent HUDName, cost, cards). 1 Dec 13:0x (Osama): 'remove challenger 2 desert' -> that card is gone (model m_chal2b unused). 13:1x (Osama): "let's not use the FV510 warrior milan for now" -> 'UK Warrior 3' removed too (model m_warrior3 kept, unused).
# 1 Dec 21:2x (Osama): "UK only has the Challenger 2, bulldog and the Warrior as the preview (not woodland or milan warrior)": Ajax and the
# Woodland Warrior cards removed (their models stay in the Assets, unused).
CARDS = {
    'UK Challenger 2': ('Challenger 2', 191, 'M1A2 SEP v3', 265, 2),
    'UK Warrior': ('FV510 Warrior', 15, 'M2A2 Bradley', 50, 4),
    'UK Bulldog': ('FV432 Bulldog', 185, 'M113A3', 25, 4),
}


def apply(t, g, ok, rec):
    U, S, SA = t['Units'], t['SpecializationsJson'], t['SpecializationAvailabilitiesJson']

    def rows(tab, **kw):
        return sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])

    ok(UK not in S and S[GERMANY]['UIName'] == 'Germany (Preview)' and S[GERMANY]['CountryId'] == EURO, 'spec 80 free; Germany (Preview) spec 25 under Eurocorp')
    g.put('SpecializationsJson', UK, {**{k: v for k, v in S[GERMANY].items() if k != 'Id'}, 'Name': 'EU United Kingdom Preview',
          'UIName': 'United Kingdom (Preview)', 'Icon': 'FA_UK',
          'UIDescription': 'PREVIEW. Every card is a copy of a US unit: stats, weapons and prices are placeholders.'})
    tpl = next(r for r in SA.values() if r and r['UnitId'] == 2 and r['SpecializationId'] == 4)
    res = {}
    for name, (hud, parent, phud, cost, n) in CARDS.items():
        ok(U[parent]['HUDName'] == phud and U[parent]['CountryId'] == 2, (name, 'parent', parent, U[parent]['HUDName']))
        ok(not any(u and name in (u.get('Name'), u.get('HUDName')) for u in U.values()), name + ' name free')
        d = dict(U[parent]); d.pop('Id')
        d.update({'Name': name, 'HUDName': hud, 'Cost': cost, 'OriginalCost': 0, 'Description': None, 'OriginalName': None, 'DisplayInArmory': True, 'CountryId': EURO})
        uid = g.add('Units', d)   # inside g.scope('uk'): the uk reserved block (mod/id-reservations.json)
        for tab, field, target in (('UnitArmorsJson', 'ArmorId', 'ArmorsJson'), ('UnitPropulsionsJson', 'MobilityId', 'MobilityJson')):
            for r in rows(tab, UnitId=parent):
                g.add(tab, r, {'UnitId': uid, field: g.add(target, t[target][r[field]], {'Name': f'{t[target][r[field]]["Name"]} {name} UKPreview'})})
        for tab in ('UnitAbilitiesJson', 'SensorUnitsJson', 'TurretUnitsJson', 'WeaponAmmunitionsJson'):
            for r in rows(tab, UnitId=parent): g.add(tab, r, {'UnitId': uid})
        nopt = 0
        for m in rows('ModificationsJson', UnitId=parent):
            nm = g.add('ModificationsJson', m, {'UnitId': uid})
            for o in rows('OptionsJson', ModificationId=m['Id']): g.add('OptionsJson', o, {'ModificationId': nm}); nopt += 1
        g.add('SpecializationAvailabilitiesJson', tpl, {'UnitId': uid, 'SpecializationId': UK, 'MaxAvailabilityXp0': n})
        for tab in ('UnitAbilitiesJson', 'SensorUnitsJson', 'UnitArmorsJson', 'UnitPropulsionsJson', 'TurretUnitsJson', 'WeaponAmmunitionsJson', 'ModificationsJson'):
            ok(len(rows(tab, UnitId=uid)) == len(rows(tab, UnitId=parent)), (name, tab, 'copied'))
        res[name] = {'unit': uid, 'hud': hud, 'parent': f'{phud} ({parent})', 'cost': cost, 'cards': n, 'options': nopt}
    ok(sorted(r['UnitId'] for r in SA.values() if r and r['SpecializationId'] == UK) == sorted(v['unit'] for v in res.values()), 'spec 80 = the UK cards')
    rec['uk_cards'] = {'spec': UK, 'cards': res}
    print('UK', res)
