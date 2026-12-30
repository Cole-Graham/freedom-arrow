"""Taiwanese squads (Osama 30 Dec 2026, 03:46 to 03:54, going through the 611 Arsenal; Virgil V460 to V463). HIS STANDING RULE (03:54): "when I say to remove a weapon, I mean keep the same man counts and just give an extra
rifle": a weapon that goes never takes the man; he carries the squad's own rifle.
- apply(): Mobile AT Task Force, "remove 1 AGL": one Mk19, the second gunner carries a T91 with a rifleman's body. Five T91, one TOW-2A, one Mk19, seven men, 75 points. The second Mk19 was Tim Gery's order of 21 Dec
  ("4xT91 1xTOW-2A 2xMk19", tools/roc/tim_1221.py), which had taken the T74 man of 20 Dec.
- riflemen(): ROC Riflemen, "remove 1 T74 and give them back a rifle": one of the two T74 men carries the T-112 and keeps his Kestrel HEAT; the off-deck twin 'ROC Riflemen T112' too. Seven men, 60 points.
- The Reserver he changed in the same minutes keeps its kit (03:47, V461), only its price moved: roc.py.
Prices, cards, armour and rides stay unless named. The checks read the finished tables.
- marines(): ROC Marines, "ROC Marines 12 man" (03:48; Virgil V462): three plain riflemen more, five health points each as every man has, squad size on the ground as the ten-man Reserve Marines. Their Anti-tank kit (unit 5035,
  an option of the same card) gets the same three. The first two to die are plain riflemen (tools/roc/death_order_1213.py). Both squads fit the CM-21 (twelve seats) to the last seat.
- prices(): "ROC marines 85 pts" (03:49): 70 -> 85; the Anti-tank kit keeps its 5 more, 75 -> 90. A step of its own, so that either can go without the other.
- smaw(): "SMAW ROC team loses its mgs" (03:51): its two T74 men carry the M4A1; seven men, one SMAW, 60 points."""
FORCE, RIFLEMEN = 'ROC TOW-2A Team', ('ROC Mech. Riflemen', 'ROC Mech. Riflemen T112')


def apply(t, g, ok, rec, dev):
    if not dev: return {}   # a release build has no Taiwanese units
    U = t['Units']; rows = _rows(t); u = _unit(t, ok, FORCE); men = rows('SquadMembersJson', UnitId=u); unit_row = dict(U[u]); before = _kit(t, u); other = {k: [dict(r) for r in rows(k, UnitId=u)] for k in ('SquadWeaponsJson', 'WeaponAmmunitionsJson')}
    ok([p for p, _, _ in before] == ['T91'] * 4 + ['Mk19 AGL', 'TOW-2A', 'Mk19 AGL'], (FORCE, 'before', before))
    g.put('SquadMembersJson', men[6]['Id'], {'PrimaryWeaponId': men[2]['PrimaryWeaponId'], 'ModelFileName': men[2]['ModelFileName'], 'DeathPriority': 2}); now = _kit(t, u)
    ok(now == [('T91', None, 3)] * 2 + [('T91', None, 2)] * 2 + [('Mk19 AGL', None, 1), ('TOW-2A', None, 1), ('T91', None, 2)] and all([dict(r) for r in rows(k, UnitId=u)] == v for k, v in other.items()) and U[u] == unit_row and U[u]['Cost'] == 75, (FORCE, 'five T91, one TOW-2A, one Mk19', now))
    rec['osama_roc_squads_1230'] = {'unit': u, 'cost': U[u]['Cost'], 'men': [p for p, _, _ in now]}; return rec['osama_roc_squads_1230']


def riflemen(t, g, ok, rec, dev):
    if not dev: return {}
    U = t['Units']; rows = _rows(t); out = {}
    for n in RIFLEMEN:
        u = _unit(t, ok, n); men = rows('SquadMembersJson', UnitId=u); unit_row = dict(U[u]); before = _kit(t, u); ok([(p, s) for p, s, _ in before] == [('MGL-140', None)] + [('T-112', 'Kestrel HEAT')] * 3 + [('T112 DMR', 'Kestrel HEAT')] + [('T74', 'Kestrel HEAT')] * 2, (n, 'before', before))
        g.put('SquadMembersJson', men[6]['Id'], {'PrimaryWeaponId': men[3]['PrimaryWeaponId'], 'ModelFileName': men[3]['ModelFileName']}); now = _kit(t, u)
        ok(now == before[:6] + [('T-112', 'Kestrel HEAT', 2)] and [s for _, s, _ in now].count('Kestrel HEAT') == 6 and U[u] == unit_row and U[u]['Cost'] == 60, (n, 'four T-112, one T74', now)); out[n] = {'unit': u, 'men': [f'{p} + {s}' if s else p for p, s, _ in now]}
    rec['osama_roc_riflemen_1230'] = out; return out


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
