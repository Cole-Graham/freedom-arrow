"""Mobile AT Task Force with one Mk19 (Osama 30 Dec 2026 03:46, the 611 Arsenal; Virgil V460). The Reserver he changed in the same minute keeps its kit (03:47, V461), only its price moved: roc.py.
- Mobile AT Task Force, "remove 1 AGL": one Mk19. The second one came on Tim Gery's word of 21 Dec ("4xT91 1xTOW-2A 2xMk19", tools/roc/tim_1221.py), which took the T74 man of 20 Dec; he is back: four T91, one T74, one TOW-2A,
  one Mk19, seven men. His body, gun and rounds: the ROC Riflemen's T74 man.
Prices, cards, armour and rides stay. The checks read the finished tables."""
FORCE, RIFLEMEN = 'ROC TOW-2A Team', 'ROC Mech. Riflemen T112'


def apply(t, g, ok, rec, dev):
    if not dev: return {}   # a release build has no Taiwanese units
    U, W, A = t['Units'], t['WeaponsJson'], t['AmmunitionsJson']; rows = lambda tab, **kw: sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])
    def unit(n): ids = [i for i, r in U.items() if r and r.get('Name') == n]; ok(len(ids) == 1, (n, 'one unit', ids)); return ids[0]
    hud = lambda w: W[w]['HUDName'].strip() if w else None; kit = lambda x: [(hud(m['PrimaryWeaponId']), hud(m['SpecialWeaponId']), m['DeathPriority']) for m in rows('SquadMembersJson', UnitId=x)]; carried = lambda x: {hud(r['WeaponId']): r['Quantity'] for r in rows('WeaponAmmunitionsJson', UnitId=x)}
    order = lambda x: [hud(r['WeaponId']) for r in sorted(rows('SquadWeaponsJson', UnitId=x), key=lambda r: r['Order'])]; out = {}; say = lambda x: {'unit': x, 'cost': U[x]['Cost'], 'men': [f'{p} + {s}' if s else p for p, s, _ in kit(x)], 'rounds a man': carried(x)}
    u, r = unit(FORCE), unit(RIFLEMEN); men = rows('SquadMembersJson', UnitId=u); unit_row = dict(U[u]); had = carried(u); gunner = [m for m in rows('SquadMembersJson', UnitId=r) if hud(m['PrimaryWeaponId']) == 'T74'][0]; w = gunner['PrimaryWeaponId']
    ok([p for p, _, _ in kit(u)] == ['T91'] * 4 + ['Mk19 AGL', 'TOW-2A', 'Mk19 AGL'] and 'T74' not in had, (FORCE, 'before', kit(u)))
    g.put('SquadMembersJson', men[6]['Id'], {'PrimaryWeaponId': w, 'ModelFileName': gunner['ModelFileName'], 'DeathPriority': 2})
    sw = {hud(x['WeaponId']): x for x in rows('SquadWeaponsJson', UnitId=u)}; g.add('SquadWeaponsJson', sw['T91'], {'WeaponId': w, 'Order': 1}); g.put('SquadWeaponsJson', sw['TOW-2A']['Id'], {'Order': 2}); g.put('SquadWeaponsJson', sw['Mk19 AGL']['Id'], {'Order': 3})
    for x in rows('WeaponAmmunitionsJson', UnitId=r, WeaponId=w): g.add('WeaponAmmunitionsJson', x, {'UnitId': u})
    a = A[rows('WeaponAmmunitionsJson', UnitId=u, WeaponId=w)[0]['AmmunitionId']]; now = carried(u)
    ok(kit(u) == [('T91', None, 3)] * 2 + [('T91', None, 2)] * 2 + [('Mk19 AGL', None, 1), ('TOW-2A', None, 1), ('T74', None, 2)] and now == {**had, 'T74': carried(r)['T74']} and now['T74'] * (a.get('HUDMultiplier') or 1) == 1200 and (now['TOW-2A'], now['Mk19 AGL']) == (6, 192)
       and order(u) == ['T91', 'T74', 'TOW-2A', 'Mk19 AGL'] and U[u] == unit_row and U[u]['Cost'] == 75, (FORCE, 'four T91, one T74, one TOW-2A, one Mk19', kit(u), now, order(u))); out[FORCE] = say(u)
    rec['osama_roc_squads_1230'] = out; return out
