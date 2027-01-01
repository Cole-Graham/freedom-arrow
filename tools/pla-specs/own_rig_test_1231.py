"""Two test rows for the Ajax v2 made the vanilla way (Osama 31 Dec 2026 07:43 "Can we test his unity native method on the Ajax (it has a turret)"; Virgil V627, V628): the card's numbers, armour and turrets, with models of the set UKV
(tools/native-models/Editor/BuildVehicle.cs: own skeleton, own hull and turret file, own wreck). N1 has a belt as track, N2 today's modelled links. No card, no deck, no place in the Armory: only a test map puts them down.
Dev builds only (dev-only-units.json); they wait until the newest native set has the models. The turret rows are named 'UKP <file>' and get their address in native_hook.data_step."""
import osama_mars_1228
CARD = 'TEST UK Ajax'   # it took over the v2's model and turrets on 1 Jan 2027 (uk_one_card_0101.py)
ROWS = {'UK Ajax v2 own rig': 'Ajax v2 N1', 'UK Ajax v2 own rig, modelled links': 'Ajax v2 N2'}
FILES = {'UKP ajaxv2_sight': 'UKP ajaxn_sight', 'UKP ajaxv2_rws': 'UKP ajaxn_rws'}


def apply(t, g, ok, rec, dev, have=None):
    import osama_looks_1230
    have = osama_looks_1230.native() if have is None else have
    if not dev or not set(ROWS) <= have: return 'waits for ' + ', '.join(sorted(set(ROWS) - have)) if dev else 'dev builds only'
    rows = osama_looks_1230.rows; out = {}; T = t['TurretsJson']; twin = {}
    for name, hud in ROWS.items():
        c = osama_mars_1228.clone(t, g, ok, CARD, name, hud, 0); u = c['unit']; g.put('Units', u, {'DisplayInArmory': False})
        for r in rows(t, 'SpecializationAvailabilitiesJson', UnitId=u): g.remove('SpecializationAvailabilitiesJson', r['Id'])
        links = rows(t, 'TurretUnitsJson', UnitId=u); ok(sorted(T[r['TurretId']]['Name'] for r in links) == sorted(FILES), (name, 'the two turrets of the card', [T[r['TurretId']]['Name'] for r in links]))
        for r in links:
            i = r['TurretId']
            if i not in twin:
                twin[i] = g.add('TurretsJson', T[i], {'Name': FILES[T[i]['Name']]})
                for w in rows(t, 'TurretWeaponsJson', TurretId=i): g.add('TurretWeaponsJson', w, {'TurretId': twin[i]})
            g.put('TurretUnitsJson', r['Id'], {'TurretId': twin[i]})
        for m in rows(t, 'ModificationsJson', UnitId=u):
            for o in rows(t, 'OptionsJson', ModificationId=m['Id']):
                f = {k: twin[o[k]] for k in (f'Turret{n}Id' for n in range(21)) if o.get(k) in twin}
                if f: g.put('OptionsJson', o['Id'], f)
        out[name] = u
    ok(not any(rows(t, 'SpecializationAvailabilitiesJson', UnitId=u) for u in out.values()), 'on no card'); rec['own_rig_test_1231'] = out; return out
