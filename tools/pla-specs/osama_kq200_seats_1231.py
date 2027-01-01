"""KQ-200: 125 seats, as the Y-20 (928) and the base game's IL-76MD (281), whose cargo plane it is a copy of; it had 0 since the Chinese catalogue was made. Osama 31 Dec 2026, 16:52: "KQ-200 needs 125 seats" (Virgil V719)."""
CARD, LIKE, SEATS = 'PLA Catalogue KQ-200', 'PLA Y-20', 125


def apply(t, g, ok, rec):
    U = t['Units']; (k,), (y,) = ([i for i, u in U.items() if u and u.get('Name') == n] for n in (CARD, LIKE))
    ok((U[k]['InfantrySlots'], U[y]['InfantrySlots']) == (0, SEATS) and all(U[k][f] == U[y][f] for f in ('Type', 'CategoryType', 'Role', 'Weight', 'Cost')), (CARD, 'no seats yet, else the plane of', LIKE))
    was = dict(U[k]); g.put('Units', k, {'InfantrySlots': SEATS})
    ok([f for f in U[k] if U[k][f] != was[f]] == ['InfantrySlots'], (CARD, 'only the seats changed'))
    rec['osama_kq200_seats_1231'] = out = {'unit': k, 'seats': [0, SEATS]}
    return out
