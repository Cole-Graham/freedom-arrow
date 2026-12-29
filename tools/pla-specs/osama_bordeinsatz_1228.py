"""Bordeinsatzkräfte, Osama 28 Dec 2026, 22:12 PST: "bordeinsatzkrafte should get 6 RGW-90" (V265). The squad has six men and four RGW 90: the rifleman with the AG36 changes it for one, the machine gunner gets one too.
Price 50 -> 55: the Panzerpioniere, seven men with the same six and an MG5, cost 60."""
UNIT, RGW, COST = 'EU DE Bordeinsatz', 'EU RGW 90', (50, 55)


def apply(t, g, ok, rec):
    U, W = t['Units'], t['WeaponsJson']; rows = lambda tab, **kw: sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])
    u, = [i for i, r in U.items() if r and r.get('Name') == UNIT]; w, = [i for i, r in W.items() if r and r.get('Name') == RGW]; men = rows('SquadMembersJson', UnitId=u); other, = {m['SpecialWeaponId'] for m in men} - {0, w}
    ok(len(men) == 6 and sum(m['SpecialWeaponId'] == w for m in men) == 4 and W[other]['HUDName'] == 'AG36' and U[u]['Cost'] == COST[0], 'the squad as in dev.11')
    for m in men:
        if m['SpecialWeaponId'] != w: g.put('SquadMembersJson', m['Id'], {'SpecialWeaponId': w, 'DeathPriority': min(3, m['DeathPriority'])})
    for tab in ('SquadWeaponsJson', 'WeaponAmmunitionsJson'):
        for r in rows(tab, UnitId=u, WeaponId=other): g.remove(tab, r['Id'])
    for n, r in enumerate(sorted(rows('SquadWeaponsJson', UnitId=u), key=lambda r: r['Order'])):
        if r['Order'] != n: g.put('SquadWeaponsJson', r['Id'], {'Order': n})
    g.put('Units', u, {'Cost': COST[1]}); rec['osama_bordeinsatz_1228'] = {'unit': u, 'cost': COST[1], 'men': [[W[m['PrimaryWeaponId']]['HUDName'], W[m['SpecialWeaponId']]['HUDName'], m['DeathPriority']] for m in rows('SquadMembersJson', UnitId=u)], 'weapons': [W[r['WeaponId']]['HUDName'] for r in rows('SquadWeaponsJson', UnitId=u)]}; return rec['osama_bordeinsatz_1228']
