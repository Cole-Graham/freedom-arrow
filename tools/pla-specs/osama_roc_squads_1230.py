"""Mobile AT Task Force with one Mk19 (Osama 30 Dec 2026 03:46, the 611 Arsenal; Virgil V460). The Reserver he changed in the same minute keeps its kit (03:47, V461), only its price moved: roc.py.
- Mobile AT Task Force, "remove 1 AGL": one Mk19. The second one came on Tim Gery's word of 21 Dec ("4xT91 1xTOW-2A 2xMk19", tools/roc/tim_1221.py), which took the T74 man of 20 Dec; he is back: four T91, one T74, one TOW-2A,
  one Mk19, seven men. His body, gun and rounds: the ROC Riflemen's T74 man.
Prices, cards, armour and rides stay. The checks read the finished tables.
- marines(): ROC Marines, "ROC Marines 12 man" (03:48; Virgil V462): three plain riflemen more, five health points each as every man has, squad size on the ground as the ten-man Reserve Marines. Their Anti-tank kit (unit 5035,
  an option of the same card) gets the same three. The first two to die are plain riflemen (tools/roc/death_order_1213.py). Both squads fit the CM-21 (twelve seats) to the last seat.
- prices(): "ROC marines 85 pts" (03:49): 70 -> 85; the Anti-tank kit keeps its 5 more, 75 -> 90. A step of its own, so that either can go without the other.
- smaw(): "SMAW ROC team loses its mgs" (03:51): its two T74 men carry the M4A1; seven men, one SMAW, 60 points."""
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


def _rows(t): return lambda tab, **kw: sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])
def _unit(t, ok, n): ids = [i for i, r in t['Units'].items() if r and r.get('Name') == n]; ok(len(ids) == 1, (n, 'one unit', ids)); return ids[0]
def _kit(t, u): h = lambda w: t['WeaponsJson'][w]['HUDName'].strip() if w else None; return [(h(m['PrimaryWeaponId']), h(m['SpecialWeaponId']), m['DeathPriority']) for m in _rows(t)('SquadMembersJson', UnitId=u)]
MARINES, NEW, CM21 = ('ROC Marine', 'ROC Marine AT'), 3, 'ROC CM-21'
PRICES = {'ROC Marine': (70, 85), 'ROC Marine AT': (75, 90)}


def marines(t, g, ok, rec, dev):
    if not dev: return {}
    U, A = t['Units'], t['ArmorsJson']; rows = _rows(t); out = {}; SA = t['SpecializationAvailabilitiesJson']
    for n in MARINES:
        u = _unit(t, ok, n); men = rows('SquadMembersJson', UnitId=u); before = _kit(t, u); link, = rows('UnitArmorsJson', UnitId=u); a = link['ArmorId']
        ok(len(men) == 9 and [p for p, _, _ in before] == ['M4A1'] * 6 + ['T75'] * 3 and (U[u]['Length'], U[u]['Width'], A[a]['MaxHealthPoints'], A[a]['ArmorValue']) == (4.5, 4.5, 45, 8) and {r['UnitId'] for r in rows('UnitArmorsJson', ArmorId=a)} == {u}, (n, 'nine Marines on an armour row of their own', before))
        for i in range(NEW): g.add('SquadMembersJson', {k: v for k, v in men[0].items() if k != 'Id'}, {'SpecialWeaponId': 0, 'DeathPriority': 3 if i < 2 else 2})
        for m in men: g.put('SquadMembersJson', m['Id'], {'DeathPriority': 2})
        g.put('ArmorsJson', a, {'MaxHealthPoints': 5 * (9 + NEW)}); g.put('Units', u, {'Length': 6.5, 'Width': 6.5}); now = _kit(t, u)
        ok([x[:2] for x in now] == [x[:2] for x in before] + [('M4A1', None)] * NEW and [x[2] for x in now] == [2] * 9 + [3, 3, 2] and A[a]['MaxHealthPoints'] == 60, (n, 'twelve Marines', now)); out[n] = {'unit': u, 'men': [f'{p} + {s}' if s else p for p, s, _ in now]}
    u = _unit(t, ok, MARINES[0]); cards = {r['Id'] for r in rows('SpecializationAvailabilitiesJson', UnitId=u)}; rides = {U[r['UnitId']]['HUDName'].strip(): U[r['UnitId']]['InfantrySlots'] for r in t['TransportAvailabilitiesJson'].values() if r and r['SpecializationAvailabilityId'] in cards}
    ok(rides and min(rides.values()) >= 12 and rides.get('CM-21') == 12, ('the Marines fit every vehicle they ride', rides)); out['rides, seats'] = rides; rec['osama_roc_marines_1230'] = out; return out


def prices(t, g, ok, rec, dev):
    if not dev: return {}
    U = t['Units']; out = {}
    for n, (a, b) in PRICES.items(): u = _unit(t, ok, n); ok(U[u]['Cost'] == a, (n, 'price before', U[u]['Cost'])); g.put('Units', u, {'Cost': b}); out[n] = [a, b]
    u, v = (_unit(t, ok, n) for n in MARINES); o, = [o for o in t['OptionsJson'].values() if o and o.get('ReplaceUnitId') == v]; ok(U[u]['Cost'] + o['Cost'] == U[v]['Cost'], ('the kit costs the card and its option', U[u]['Cost'], o['Cost'], U[v]['Cost'])); rec['osama_roc_prices_1230'] = out; return out


def smaw(t, g, ok, rec, dev):
    if not dev: return {}
    U, W = t['Units'], t['WeaponsJson']; rows = _rows(t); u = _unit(t, ok, 'ROC SMAW Team'); hud = lambda w: W[w]['HUDName'].strip(); before = _kit(t, u); unit_row = dict(U[u]); rounds = {(hud(r['WeaponId']), r['AmmunitionId']): r['Quantity'] for r in rows('WeaponAmmunitionsJson', UnitId=u)}
    rifle = next(m['PrimaryWeaponId'] for m in rows('SquadMembersJson', UnitId=u) if hud(m['PrimaryWeaponId']) == 'M4A1'); ok([p for p, _, _ in before] == ['M4A1'] * 5 + ['T74'] * 2, ('SMAW Team before', before))
    for m in rows('SquadMembersJson', UnitId=u):
        if hud(m['PrimaryWeaponId']) == 'T74': g.put('SquadMembersJson', m['Id'], {'PrimaryWeaponId': rifle})
    for tab in ('SquadWeaponsJson', 'WeaponAmmunitionsJson'):
        for r in rows(tab, UnitId=u):
            if hud(r['WeaponId']) == 'T74': g.remove(tab, r['Id'])
    for i, r in enumerate(sorted(rows('SquadWeaponsJson', UnitId=u), key=lambda r: r['Order'])):
        if r['Order'] != i: g.put('SquadWeaponsJson', r['Id'], {'Order': i})
    now = _kit(t, u); left = {(hud(r['WeaponId']), r['AmmunitionId']): r['Quantity'] for r in rows('WeaponAmmunitionsJson', UnitId=u)}
    ok(now == [('M4A1', s, d) for _, s, d in before] and [s for _, s, _ in now].count('SMAW') == 1 and left == {k: v for k, v in rounds.items() if k[0] != 'T74'} and [hud(r['WeaponId']) for r in sorted(rows('SquadWeaponsJson', UnitId=u), key=lambda r: r['Order'])] == ['M4A1', 'SMAW'] and U[u] == unit_row and U[u]['Cost'] == 60, ('SMAW Team: seven M4A1, one SMAW, no machine gun', now, left))
    rec['osama_roc_smaw_1230'] = {'unit': u, 'men': [f'{p} + {s}' if s else p for p, s, _ in now]}; return rec['osama_roc_smaw_1230']
