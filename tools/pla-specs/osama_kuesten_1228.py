"""Küsteneinsatzkräfte, Osama 28 Dec 2026, 22:16 PST: "kusteneinsatzkrafte remove the RGW-90 and give them total 6 PZF3 rounds, add 1 more MG4A3" (V268). Eight men: one AG36, one Panzerfaust 3 (six rounds instead of four),
three MG4A3 instead of two, three rifles; no RGW 90. Price 55 stays: two RGW 90 leave (-10), two rounds and a machine gun come (+10)."""
UNIT, RGW, PZF, MG, COST, ROUNDS = 'EU DE Kuesteneinsatz', 'EU RGW 90', 'EU Panzerfaust 3-IT', 'EU MG4A3', 55, 6


def apply(t, g, ok, rec):
    U, W = t['Units'], t['WeaponsJson']; rows = lambda tab, **kw: sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])
    one = lambda n: [i for i, r in W.items() if r and (r.get('Name') or '').strip() == n][0]; u, = [i for i, r in U.items() if r and r.get('Name') == UNIT]; rgw, pzf, mg = one(RGW), one(PZF), one(MG); men = rows('SquadMembersJson', UnitId=u); two = [m for m in men if m['SpecialWeaponId'] == rgw]; wa, = rows('WeaponAmmunitionsJson', UnitId=u, WeaponId=pzf)
    ok(len(men) == 8 and len(two) == 2 and sum(m['PrimaryWeaponId'] == mg for m in men) == 2 and sum(m['SpecialWeaponId'] == pzf for m in men) == 1 and wa['Quantity'] == 4 and U[u]['Cost'] == COST, 'the squad as in dev.11')
    g.put('SquadMembersJson', two[0]['Id'], {'PrimaryWeaponId': mg, 'SpecialWeaponId': 0, 'DeathPriority': 2}); g.put('SquadMembersJson', two[1]['Id'], {'SpecialWeaponId': 0, 'DeathPriority': 4}); g.put('WeaponAmmunitionsJson', wa['Id'], {'Quantity': ROUNDS})
    for tab in ('SquadWeaponsJson', 'WeaponAmmunitionsJson'):
        for r in rows(tab, UnitId=u, WeaponId=rgw): g.remove(tab, r['Id'])
    for n, r in enumerate(sorted(rows('SquadWeaponsJson', UnitId=u), key=lambda r: r['Order'])):
        if r['Order'] != n: g.put('SquadWeaponsJson', r['Id'], {'Order': n})
    rec['osama_kuesten_1228'] = {'unit': u, 'cost': COST, 'rounds': ROUNDS, 'men': [[W[m['PrimaryWeaponId']]['HUDName'], W[m['SpecialWeaponId']]['HUDName'] if m['SpecialWeaponId'] else None, m['DeathPriority']] for m in rows('SquadMembersJson', UnitId=u)]}; return rec['osama_kuesten_1228']
