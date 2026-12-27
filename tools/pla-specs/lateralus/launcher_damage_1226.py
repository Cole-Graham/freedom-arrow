"""Infantry launchers: separate damage against infantry and vehicles (Lateralus 26 Dec 2026, thread 1568104480459722894). 15:10: "I want to bring that
back JUST for infantry launchers and set the M72A7 base damage vs. infantry to 4"; 20:55: "go and include my values for damage vs vehicles on the
spreadsheet". Values: his yellow columns, tab "Launcher damage", sheet 1sZBtoXzO7sL27HBw4ruFi2Nf08AeTL8SZSep7H0lwIU, read 26 Dec 20:58. The other 24
rounds on that tab keep one damage for both.
- Ammunitions.Damage is the damage against vehicles (SRAW MPV 9 -> 15). The damage against infantry goes to UserData/FreedomArrow/infantry-damage.json;
  InfantryDamage.cs applies it to infantry targets and shows it on the detailed ammo card.
- PG-9V: the UAZ Kozlik fires the squads' round. Only infantry launchers change, so the Kozlik gets its own copy with the old damage for all targets,
  also in the HEAT crit list (crit_heat_1130.py), as the original.
- Kestrel HESH (ROC, dev builds): suppression 132 -> 33 like the M72A7 (Lateralus 20:55 "Yes")."""
# round: (card name, damage before, against infantry, against vehicles)
ROUNDS = {2001500: ('66mm HEDP', 6.5, 4.0, 6.5), 593: ('90mm dual purpose', 9.0, 6.0, 9.0), 392: ('140mm blast-frag', 9.0, 9.0, 15.0), 105: ('PG-9V', 7.0, 4.0, 7.0)}
KOZLIK, PG9V, KESTREL = 455, 105, 2900002


def apply(t, g, ok, rec, crit_heat):
    U, A, WA = t['Units'], t['AmmunitionsJson'], t['WeaponAmmunitionsJson']
    rows = [r for r in WA.values() if r and r['UnitId'] == KOZLIK and r['AmmunitionId'] == PG9V]
    ok(U[KOZLIK]['HUDName'].strip() == 'UAZ Kozlik' and len(rows) == 1, ('UAZ Kozlik PG-9V row', rows))
    with g.scope('plb'):   # reserved block of the live China and later rows: no other row number moves
        copy = g.add('AmmunitionsJson', A[PG9V], {'Name': A[PG9V]['Name'].strip() + ' UAZ Kozlik'})
    g.put('WeaponAmmunitionsJson', rows[0]['Id'], {'AmmunitionId': copy})
    ok(PG9V in crit_heat['ammo'] and copy not in crit_heat['ammo'], 'PG-9V in the HEAT crit list')
    crit_heat['ammo'] = sorted(crit_heat['ammo'] + [copy])
    out = {}
    for i, (name, before, infantry, vehicles) in ROUNDS.items():
        a = A[i]
        ok(a['HUDName'].strip() == name and a['Damage'] == before and a['TargetType'] & 2 and a['TargetType'] & 4, ('launcher round', i, a['HUDName'], a['Damage'], a['TargetType']))
        users = {r['UnitId'] for r in WA.values() if r and r['AmmunitionId'] == i and r['UnitId'] in U}
        ok(users and all(U[u]['Type'] == 2 for u in users), ('only infantry fires', name, sorted(users)))
        if vehicles != before:g.put('AmmunitionsJson', i, {'Damage': vehicles})
        ok(infantry != A[i]['Damage'] == vehicles, ('two different values', name))
        out[str(i)] = {'name': name, 'damage': infantry}
    if KESTREL in A:
        k = A[KESTREL]
        ok(k['HUDName'].startswith('66mm HESH') and k['StressDamage'] == 132.0, ('Kestrel HESH round at 132', k['HUDName'], k['StressDamage']))
        g.put('AmmunitionsJson', KESTREL, {'StressDamage': 33.0})
    rec['launcher_damage_1226'] = {'rounds': {k: [v['name'], 'infantry', v['damage'], 'vehicles', A[int(k)]['Damage']] for k, v in out.items()}, 'kozlik_round': copy, 'kestrel_stress_33': KESTREL in A}
    return {'note': 'Damage of infantry launcher rounds against infantry; Ammunitions.Damage is the damage against everything else. Read by InfantryDamage.cs. Built by tools/pla-specs/lateralus/launcher_damage_1226.py.', 'rounds': out}
