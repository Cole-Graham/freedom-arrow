"""ZSD-05 and ZBD-05 seats 8 -> 12 (Osama 29 Nov 2026 02:3x PST, thread 1567745029781454889: "ZSD-05 and ZBD-05 should get 12 seats").
Units.InfantrySlots on the two transports in use: ZSD-05 (1412) and ZBD-05 (1413), 7 transport links each. The unused old catalogue ZBD-05
(1076, no card, no link) and the ZSD-05 HJ-10 (6006, no seats) are not changed. Which squads ride them is unchanged (transport rows)."""
SEATS = {1412: 'ZSD-05', 1413: 'ZBD-05'}


def apply(t, g, ok, rec):
    U, TA = t['Units'], t['TransportAvailabilitiesJson']
    for i, h in SEATS.items():
        ok(U[i]['HUDName'] == h and U[i]['InfantrySlots'] == 8 and any(r and r['UnitId'] == i for r in TA.values()), (h, i, '8 seats, used as a transport', U[i].get('InfantrySlots')))
        g.put('Units', i, {'InfantrySlots': 12})
    rec['osama_zsd05_zbd05_seats_1129'] = {i: (h, 8, 12) for i, h in SEATS.items()}
