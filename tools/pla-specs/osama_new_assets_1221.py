"""Dev unit copies for Osama's 21 Dec 2026 model downloads (blue dragons thread 1573418243715113213, 03:1x PST: "make dev unit coppies").
Each card is a full copy of an existing unit with its options and shows one of the new models (work/new-assets-1221). Stats, weapons, prices
and card counts are the source unit's: placeholders until Osama gives values. All four are on tools/pla-specs/dev-only-units.json.

  FR Leclerc XLR v2   copy of FR Leclerc XLR (a live card: it keeps its model; this copy shows the cgmodel 756105 Leclerc), same spec
  M1E3 Abrams         copy of Abrams X, same specs
  KR K-SAM Chunma     copy of TEST FR Crotale NG (itself a NASAMS copy), in Blue Dragon (Preview)
  FR Crotale 4x4      copy of TEST FR Crotale NG, same spec (the old card keeps the shelter-only model)

Unit rows are new; armour, mobility, turret, weapon and ammunition rows are the source's own (shared), as tools/roc/v2_cards_1204.py.
Runs last in g.scope('uk')."""
BLUE = 23
# Name (= models.json key): (card name, source unit Name, spec or None = the source's specs)
CARDS = {
    'FR Leclerc XLR v2': ('Leclerc XLR v2', 'FR Leclerc XLR', None),
    'M1E3 Abrams': ('M1E3 Abrams', 'Abrams X', None),
    'KR K-SAM Chunma': ('K-SAM Chunma', 'TEST FR Crotale NG', BLUE),
    'FR Crotale 4x4': ('Crotale 4x4', 'TEST FR Crotale NG', None),
}
LINKS = ('UnitArmorsJson', 'UnitPropulsionsJson', 'UnitAbilitiesJson', 'SensorUnitsJson', 'TurretUnitsJson', 'WeaponAmmunitionsJson')


def apply(t, g, ok, rec):
    U, S = t['Units'], t['SpecializationsJson']

    def rows(tab, **kw):
        return sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])

    res = {}
    for name, (hud, source, spec) in CARDS.items():
        srcs = [i for i, u in U.items() if u and u.get('Name') == source]
        ok(len(srcs) == 1 and not any(u and name in (u.get('Name'), u.get('HUDName')) for u in U.values()), (name, 'one source unit, name free', source, srcs))
        (src,) = srcs
        sas = rows('SpecializationAvailabilitiesJson', UnitId=src)
        ok(sas and not U[src].get('IsUnitModification'), (name, 'source has a deck card'))
        d = dict(U[src]); d.pop('Id'); d.update({'Name': name, 'HUDName': hud, 'Description': None, 'OriginalName': None, 'DisplayInArmory': True})
        if spec is not None: d['CountryId'] = S[spec]['CountryId']
        uid = g.add('Units', d)
        for tab in LINKS:
            for r in rows(tab, UnitId=src): g.add(tab, r, {'UnitId': uid})
        nopt = 0
        for m in rows('ModificationsJson', UnitId=src):
            nm = g.add('ModificationsJson', m, {'UnitId': uid})
            for o in rows('OptionsJson', ModificationId=m['Id']):
                ok(not o.get('ReplaceUnitId'), (name, 'source option swaps the unit', o['Id'])); g.add('OptionsJson', o, {'ModificationId': nm}); nopt += 1
        if spec is None:
            for sa in sas: g.add('SpecializationAvailabilitiesJson', sa, {'UnitId': uid})
        else:
            ok(spec in S, (name, 'spec', spec)); g.add('SpecializationAvailabilitiesJson', sas[0], {'UnitId': uid, 'SpecializationId': spec})
        for tab in LINKS + ('ModificationsJson',):
            ok(len(rows(tab, UnitId=uid)) == len(rows(tab, UnitId=src)), (name, tab, 'copied'))
        mine = rows('SpecializationAvailabilitiesJson', UnitId=uid)
        ok(mine and U[uid]['Cost'] == U[src]['Cost'] and all(S[r['SpecializationId']]['CountryId'] == U[uid]['CountryId'] for r in mine), (name, 'card: source price, spec of its country'))
        res[name] = {'unit': uid, 'hud': hud, 'copy_of': f'{source} ({src})', 'specs': [(r['SpecializationId'], S[r['SpecializationId']]['Name'], r['MaxAvailabilityXp0']) for r in mine],
                     'cost': U[uid]['Cost'], 'options': nopt}
    rec['osama_new_assets_1221'] = res
    print('NEW ASSETS 1221', res)
