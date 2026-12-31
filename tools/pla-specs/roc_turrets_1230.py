"""CM-11, M60A3 TTS and CM-21: turret rows of their own that name our turret files (Osama 30 Dec 2026 21:58 "Make sure ROC tanks and ifv turrets turn in battle"; Virgil V590, V596).
Same guns, same numbers. The row 'UKP <tag>' gets our turret file (parts.json) from native_hook.py once the paired Models & music has it, the base game's until then. The other Taiwan vehicles need no row: their turret is a
part of the hull file with the name of the joint."""
M60 = 'US_M60/US_M60_A1'
TAG = {'ROC CM-11': lambda x: 'cm11_us_m60_a1', 'ROC M60A3 TTS': lambda x: 'm60a3' + ('yongwu2' if 'Yongwu v2' in x['Name'] else 'yongwu' if 'Yongwu' in x['Name'] else '') + '_us_m60_a1', 'ROC CM-21': lambda x: 'cm21_' + x['ModelFileName'].split('/')[-1].lower()}
SLOTS = [f'Turret{n}Id' for n in range(21)]


def apply(t, g, ok, rec):
    T = t['TurretsJson']; rows = lambda tab, **kw: [r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())]; out = {}
    for name, tag in TAG.items():
        (uid,) = [i for i, u in t['Units'].items() if u and u.get('Name') == name]; to = {}; mine = rows('TurretUnitsJson', UnitId=uid)
        for r in mine:
            x = T[r['TurretId']]
            if not x.get('ModelFileName'): continue
            users = {q['UnitId'] for q in rows('TurretUnitsJson', TurretId=x['Id'])}; f = {'Name': 'UKP ' + tag(x)}
            if users == {uid}: g.put('TurretsJson', x['Id'], f); out.setdefault(name, []).append(f['Name'][4:]); continue
            new = to[x['Id']] = g.add('TurretsJson', x, f); out.setdefault(name, []).append(f['Name'][4:])
            for w in rows('TurretWeaponsJson', TurretId=x['Id']): g.add('TurretWeaponsJson', w, {'TurretId': new})
            g.put('TurretUnitsJson', r['Id'], {'TurretId': new})
        ok(not any(T[r['TurretId']].get('ParentTurretId') in to for r in mine), (name, 'nothing stands on a turret that got a new row'))
        for m in rows('ModificationsJson', UnitId=uid):
            for o in rows('OptionsJson', ModificationId=m['Id']):
                f = {k: to[o[k]] for k in SLOTS if o.get(k) in to}
                if f: g.put('OptionsJson', o['Id'], f)
    ok({k: sorted(v) for k, v in out.items()} == {'ROC CM-11': ['cm11_us_m60_a1'], 'ROC M60A3 TTS': ['m60a3_us_m60_a1', 'm60a3yongwu2_us_m60_a1', 'm60a3yongwu_us_m60_a1'], 'ROC CM-21': ['cm21_us_m113a3_m2', 'cm21_us_m113a3_mk19']}, ('turret files of the three', out))
    rec['roc_turrets_1230'] = out; return out
