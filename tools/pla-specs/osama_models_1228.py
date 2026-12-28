"""New unit cards for Osama's model downloads of 28 Dec 2026 (blue dragons thread 1573418243715113213, 00:56 PST: "add them all as units to the mod").
Each card is a copy of the closest existing unit with its options: stats, weapons and prices are placeholders until Osama gives values.
All of them are on tools/pla-specs/dev-only-units.json. Runs last in g.scope('uk'), after the Eurocorp infantry (it adds the ride options).

  FR Serval   the 4x4 truck of the Crotale NG download (its shape is a GAZ Tigr; Osama 01:19: "add it as a Serval for now"). Copy of FR Panhard GD
              (4x4, M2 or Mk 19), with 8 seats as the real Serval. The French squads that may ride a Griffon and fit in 8 seats may ride it."""
LINKS = ('UnitArmorsJson', 'UnitPropulsionsJson', 'UnitAbilitiesJson', 'SensorUnitsJson', 'TurretUnitsJson', 'WeaponAmmunitionsJson')
# Name (= models.json key): (card name, source unit Name, changed fields, rides like this unit or None)
CARDS = {'FR Serval': ('Serval', 'FR Panhard GD', {'InfantrySlots': 8}, 'TEST FR VBMR Griffon')}


def apply(t, g, ok, rec):
    U, SA = t['Units'], t['SpecializationAvailabilitiesJson']

    def rows(tab, **kw):
        return sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])

    def one(name):
        ids = [i for i, u in U.items() if u and u.get('Name') == name]
        ok(len(ids) == 1, (name, 'one unit', ids)); return ids[0]

    res = {}
    for name, (hud, source, change, like) in CARDS.items():
        src = one(source); sas = rows('SpecializationAvailabilitiesJson', UnitId=src)
        ok(sas and not any(u and name in (u.get('Name'), u.get('HUDName')) for u in U.values()), (name, 'source has a deck card, name free'))
        d = dict(U[src]); d.pop('Id'); ok(set(change) <= set(d), (name, 'fields', change))
        d.update({'Name': name, 'HUDName': hud, 'Description': None, 'OriginalName': None, 'DisplayInArmory': True, **change}); uid = g.add('Units', d)
        for tab in LINKS:
            for r in rows(tab, UnitId=src): g.add(tab, r, {'UnitId': uid})
        for m in rows('ModificationsJson', UnitId=src):
            nm = g.add('ModificationsJson', m, {'UnitId': uid})
            for o in rows('OptionsJson', ModificationId=m['Id']):
                ok(not o.get('ReplaceUnitId'), (name, 'source option swaps the unit', o['Id'])); g.add('OptionsJson', o, {'ModificationId': nm})
        for sa in sas: g.add('SpecializationAvailabilitiesJson', sa, {'UnitId': uid})
        riders = []
        if like:
            for r in rows('TransportAvailabilitiesJson', UnitId=one(like)):
                squad = SA[r['SpecializationAvailabilityId']]['UnitId']
                if len(rows('SquadMembersJson', UnitId=squad)) <= U[uid]['InfantrySlots']:
                    g.add('TransportAvailabilitiesJson', r, {'UnitId': uid}); riders.append(U[squad]['HUDName'])
            ok(riders, (name, 'carries a squad'))
        for tab in LINKS + ('ModificationsJson',): ok(len(rows(tab, UnitId=uid)) == len(rows(tab, UnitId=src)), (name, tab, 'copied'))
        res[name] = {'unit': uid, 'hud': hud, 'copy_of': f'{source} ({src})', 'cost': U[uid]['Cost'], 'changed': change, 'riders': riders}
    rec['osama_models_1228'] = res
    return res
