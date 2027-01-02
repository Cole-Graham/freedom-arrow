"""Turret rows without a model file for tanks that have hull and turret in ONE prefab of their own (way A, work of 1 and 2 January 2027; Virgil V1132: "turret rows without a file for M48A5K and Type 16, dev only").
The M48A5K and the Type 16 MCV use the base game's turret rows of the M60A1 (12, 110) and the Stryker MGS (30, 108). Rows 12 and 30 name a turret file of their own, so the game would put that turret on top of ours. Each tank gets rows of its own: same numbers, same weapons, no file.
The other eight tanks stand on rows of the M1A2C already, which name no file. Dev builds only. OWN names the tanks whose own rig is in the newest native set; empty: nothing changes. Add a name in the same commit that gives the unit its new model."""
OWN = ()
TANKS = {'M48A5K': (1281, (12, 110)), 'Type 16 MCV': (1284, (30, 108))}


def apply(t, g, ok, rec, dev):
    if not dev or not OWN: return 'dev builds only' if not dev else 'no own rig in the set yet'
    import osama_looks_1230
    rows = osama_looks_1230.rows; T = t['TurretsJson']; out = {}
    for name in OWN:
        unit, want = TANKS[name]; u = t['Units'][unit]; ok(u['Name'].strip() == name, (name, 'the unit', u['Name']))
        links = rows(t, 'TurretUnitsJson', UnitId=unit); ok(sorted(r['TurretId'] for r in links) == sorted(want), (name, 'its turret rows', [r['TurretId'] for r in links]))
        ok(not any(o.get(f'Turret{n}Id') in want for m in rows(t, 'ModificationsJson', UnitId=unit) for o in rows(t, 'OptionsJson', ModificationId=m['Id']) for n in range(21)), (name, 'no option names them'))
        twin = {}
        for i in sorted(want, key=lambda i: T[i]['ParentTurretId'] is not None):      # the main turret first, the cupola stands on it
            f = {'Name': f"{name} own rig {T[i]['Name'].split()[0]}", 'ModelFileName': None}
            if T[i]['ParentTurretId'] is not None: f['ParentTurretId'] = twin[T[i]['ParentTurretId']]
            twin[i] = g.add('TurretsJson', T[i], f)
            for w in rows(t, 'TurretWeaponsJson', TurretId=i): g.add('TurretWeaponsJson', w, {'TurretId': twin[i]})
        for r in links: g.put('TurretUnitsJson', r['Id'], {'TurretId': twin[r['TurretId']]})
        ok(all(T[i]['ModelFileName'] is None for i in twin.values()), (name, 'no file')); out[name] = twin
    rec['own_rig_turrets_0102'] = out; return out
