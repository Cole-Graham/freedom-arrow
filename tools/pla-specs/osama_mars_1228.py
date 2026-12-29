"""MARS II, Osama 28 Dec 2026, 22:18 PST: "don't the germans operate the M270s? can't we give that to the germans" (V271). The Bundeswehr's M270 is the MARS II: a German card, an exact copy of the base game's M270A2 GMLRS (190):
body, rockets, numbers, option prices, two cards. No number of our own. Dev only, spec 25.
Osama 29 Dec 2026 13:46: "Germany's M270 and the French one are not the extended range versions, UK gets the extended range version in its mech spec": the MARS II is now the copy of
the base game's M270A1 MLRS (376: 5,500 m rockets, 200 points) instead; what leaves that copy and where the British card goes: osama_orders_1317_1229.py.
clone() copies a card of the base game as it is in the mod: every row, under a new or an existing unit."""
LINKS = ('UnitArmorsJson', 'UnitPropulsionsJson', 'UnitAbilitiesJson', 'SensorUnitsJson', 'TurretUnitsJson', 'WeaponAmmunitionsJson')
OWN = ('Id', 'Name', 'HUDName', 'CountryId', 'DisplayInArmory', 'Description', 'OriginalName', 'OriginalCost', 'ContentMembership')
EURO = 5


def clone(t, g, ok, source, name, hud, spec, into=None):
    """into: the unit that becomes the copy and keeps its number and its card (its own rows leave); else a new unit."""
    U = t['Units']; rows = lambda tab, **kw: sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])
    def one(n): ids = [i for i, r in U.items() if r and (r.get('Name') or '').strip() == n]; ok(len(ids) == 1, (n, 'one unit', ids)); return ids[0]
    p = one(source); body = {k: v for k, v in U[p].items() if k not in OWN}
    if into:
        u = one(into); ok([r['SpecializationId'] for r in rows('SpecializationAvailabilitiesJson', UnitId=u)] == [spec], (into, 'its card'))
        for m in rows('ModificationsJson', UnitId=u):
            for o in rows('OptionsJson', ModificationId=m['Id']): g.remove('OptionsJson', o['Id'])
            g.remove('ModificationsJson', m['Id'])
        for tab in LINKS:
            for r in rows(tab, UnitId=u): g.remove(tab, r['Id'])
        g.put('Units', u, {**body, 'HUDName': hud})
    else:
        ok(not any(r and r.get('Name') == name for r in U.values()), (name, 'new'))
        u = g.add('Units', {**U[p], 'Name': name, 'HUDName': hud, 'CountryId': EURO, 'DisplayInArmory': True, 'Description': None, 'OriginalName': None, 'OriginalCost': 0, 'ContentMembership': -1})
        g.add('SpecializationAvailabilitiesJson', rows('SpecializationAvailabilitiesJson', UnitId=p)[0], {'UnitId': u, 'SpecializationId': spec})
    for tab in LINKS:
        for r in rows(tab, UnitId=p): g.add(tab, r, {'UnitId': u})
    load = {}
    for m in rows('ModificationsJson', UnitId=p):
        n = g.add('ModificationsJson', m, {'UnitId': u})
        for o in rows('OptionsJson', ModificationId=m['Id']): ok(not o.get('ReplaceUnitId'), (source, 'no unit swap')); g.add('OptionsJson', o, {'ModificationId': n}); load.setdefault(m['UIName'], {})[o['UIName']] = o['Cost']
    f = lambda r: tuple(sorted((k, repr(v)) for k, v in r.items() if k not in ('Id', 'UnitId', 'ModificationId')))
    opt = lambda x: sorted(f(o) for m in rows('ModificationsJson', UnitId=x) for o in rows('OptionsJson', ModificationId=m['Id']))
    ok(all(sorted(map(f, rows(tab, UnitId=u))) == sorted(map(f, rows(tab, UnitId=p))) for tab in (*LINKS, 'ModificationsJson')) and opt(u) == opt(p) and all(U[u][k] == v for k, v in body.items()), (name, 'every row as on', source))
    return {'unit': u, 'copy_of': f'{source} ({p})', 'cost': U[u]['Cost'], 'cards': rows('SpecializationAvailabilitiesJson', UnitId=u)[0]['MaxAvailabilityXp0'], 'model': U[u]['ModelFileName'], 'options': load}


def apply(t, g, ok, rec):
    rec['osama_mars_1228'] = clone(t, g, ok, 'M270 MLRS', 'DE MARS II', 'MARS II', 25); return rec['osama_mars_1228']
