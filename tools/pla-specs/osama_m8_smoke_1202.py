"""M8 smoke (Osama 2 Dec 2026 13:1x PST, thread 1567745029781454889: "Both M8 tanks should get smoke"). The M8 AGS (183) and M8 Thunderbolt (789)
get the M10 Booker's smoke exactly as the Booker carries it: ability row 2000195 'Smoke x1 NoModel' (ammo 2000194, 1 salvo, 5 s cooldown)
linked to the unit and set in Ability1 of every armour option (the Booker's options: Ability1 smoke, Ability2 empty/APS). Ability2 (empty)
is unchanged. No new ability row (ability-row reuse rule). Prices unchanged."""
M8 = {183: 'M8 AGS', 789: 'M8 Thunderbolt'}
SMOKE, BOOKER = 2000195, 453


def apply(t, g, ok, rec):
    U, UA, AB, O, M = t['Units'], t['UnitAbilitiesJson'], t['AbilitiesJson'], t['OptionsJson'], t['ModificationsJson']
    ok(AB[SMOKE]['Name'] == 'Smoke x1 NoModel' and AB[SMOKE]['IsSmoke'] and any(r and r['UnitId'] == BOOKER and r['AbilityId'] == SMOKE for r in UA.values()),
       'Booker smoke row 2000195')
    out = {}
    for u, name in M8.items():
        ok(U[u]['HUDName'].strip() == name, (u, name))
        ok(not any(r and r['UnitId'] == u and AB[r['AbilityId']].get('IsSmoke') for r in UA.values()), (name, 'has no smoke yet'))
        tpl = next(r for r in UA.values() if r and r['UnitId'] == u)
        g.add('UnitAbilitiesJson', tpl, {'UnitId': u, 'AbilityId': SMOKE})
        opts = [o for o in O.values() if o and M.get(o['ModificationId']) and M[o['ModificationId']]['UnitId'] == u and o.get('Ability2Id') == 4]
        ok(len(opts) == 3 and all(not o['Ability1Id'] for o in opts), (name, 'armour options', [(o['Id'], o['Ability1Id']) for o in opts]))
        for o in opts: g.put('OptionsJson', o['Id'], {'Ability1Id': SMOKE})
        out[name] = [o['Id'] for o in opts]
    ok(all(any(r and r['UnitId'] == u and r['AbilityId'] == SMOKE for r in UA.values()) for u in M8), 'M8 smoke rows')
    rec['osama_m8_smoke_1202'] = out
    print('M8 SMOKE 1202', out)
