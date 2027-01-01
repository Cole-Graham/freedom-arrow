"""CM-34 AACV: a transport choice of the ROC AA Team and of no other squad. Osama 1 Jan 2027 03:0x, a minute after "CM-34 AACV can't carry troops": "or it can but it can only be tken with stinger team (in deck creation)" (Virgil V891).
Its own card on the support tab stays (70, 4 cards, 7 seats). The deck counts the two apart: a transport carries the squad's number (Units.OwnerInfantryID), docs/engine/transport-unit-swaps.md. The limit is one of the deck only: in a match any squad
that fits into the 7 seats can board."""
VEHICLE, SQUAD, SEATS = 'ROC CM-34 AACV', 'ROC DMS Team', 7


def apply(t, g, ok, rec):
    U, SA, TA = t['Units'], t['SpecializationAvailabilitiesJson'], t['TransportAvailabilitiesJson']; one = {u['Name']: i for i, u in U.items() if u and u.get('Name') in (VEHICLE, SQUAD)}; v, s = one[VEHICLE], one[SQUAD]
    card, = [r for r in SA.values() if r and r['UnitId'] == s]; rides = lambda: sorted(r['UnitId'] for r in TA.values() if r and r['SpecializationAvailabilityId'] == card['Id']); squads = lambda: [r['SpecializationAvailabilityId'] for r in TA.values() if r and r['UnitId'] == v]
    was = rides(); men = sum(1 for r in t['SquadMembersJson'].values() if r and r['UnitId'] == s); ok(was and not squads() and U[v]['InfantrySlots'] == SEATS and 0 < men <= SEATS, ('the AACV carries nobody yet, the team fits', was, men))
    g.add('TransportAvailabilitiesJson', next(r for r in TA.values() if r and r['SpecializationAvailabilityId'] == card['Id']), {'UnitId': v})
    ok(rides() == sorted([*was, v]) and squads() == [card['Id']], ('the AACV for the AA team only', rides()))
    rec['osama_aacv_ride_0101'] = out = {'vehicle': v, 'squad': s, 'men': men, 'rides': [U[i]['HUDName'] for i in rides()]}; return out
