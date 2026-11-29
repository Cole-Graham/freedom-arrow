"""US Marines / Reserve Marines split into two cards (Osama 28 Nov 2026 22:0x PST, thread 1567745029781454889: "US marines and reserve marines
split into 2 cards").
Before (as vanilla): one USMC card, Reserve Marines (407, 70 pts, card 751, 6 cards, 2 transport rows), with a squad loadout slot (514):
'Reserve Marines' (1841, +0, 407) and 'Standard' (1842, +15, default) which swaps the card to unit 59 'Marines' (85 pts, a loadout row with no card).
After:
- Marines (59) has its own USMC card: a copy of card 751 (same spec, transports copied from 751's transport rows), shown as a card
  (IsUnitModification false), 85 pts. Reserve Marines (407) keeps card 751 at 70 pts.
- The loadout slot 514 and its options 1841 / 1842 are removed, so each card is one squad.
- Cards: the shared 6 are split 3 + 3 (total unchanged; Osama did not give counts).
apply() runs in the plb scope (adds the card and transport rows); finish() runs at the end, after lateralus/marines_prices_1126 and every other
section that reads option 1842."""
RES, MAR, CARD, SLOT, OPTS = 407, 59, 751, 514, (1841, 1842)


def _rows(t):
    return lambda tab, **kw: sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])


def apply(t, g, ok, rec):
    U, SA, TA = t['Units'], t['SpecializationAvailabilitiesJson'], t['TransportAvailabilitiesJson'];rows = _rows(t)
    ok(U[RES]['HUDName'] == 'Reserve Marines' and U[MAR]['HUDName'] == 'Marines' and U[MAR].get('IsUnitModification') and not rows('SpecializationAvailabilitiesJson', UnitId=MAR), 'Reserve Marines 407 card, Marines 59 loadout row')
    ok([r['Id'] for r in rows('SpecializationAvailabilitiesJson', UnitId=RES)] == [CARD], 'Reserve Marines one card 751')
    nc = g.add('SpecializationAvailabilitiesJson', SA[CARD], {'UnitId': MAR})
    trs = [g.add('TransportAvailabilitiesJson', r, {'SpecializationAvailabilityId': nc}) for r in rows('TransportAvailabilitiesJson', SpecializationAvailabilityId=CARD)]
    ok(len(trs) == 2, ('two transport rows copied', trs))
    rec['osama_marines_split_1128'] = {'marines_card': nc, 'transport_rows': trs}


def finish(t, g, ok, rec):
    U, SA, O, M, TA = t['Units'], t['SpecializationAvailabilitiesJson'], t['OptionsJson'], t['ModificationsJson'], t['TransportAvailabilitiesJson'];rows = _rows(t)
    r = rec['osama_marines_split_1128'];nc = r['marines_card']
    ok(M[SLOT]['UnitId'] == RES and [o['Id'] for o in rows('OptionsJson', ModificationId=SLOT)] == list(OPTS) and O[1842]['ReplaceUnitId'] == MAR, 'slot 514: options 1841 / 1842')
    ok(U[RES]['Cost'] == 70 and U[MAR]['Cost'] == 85 and U[RES]['Cost'] + O[1842]['Cost'] == U[MAR]['Cost'], ('70 / 85, Marines = Reserve + Standard', U[RES]['Cost'], O[1842]['Cost'], U[MAR]['Cost']))
    ok(not [o for o in O.values() if o and o.get('ReplaceUnitId') in (RES, MAR) and o['Id'] not in OPTS], 'no other option swaps to 407 / 59')
    ok(SA[CARD]['MaxAvailabilityXp0'] == 6 and SA[nc]['SpecializationId'] == SA[CARD]['SpecializationId'], 'card 751: 6 cards, same spec')
    for o in OPTS: g.remove('OptionsJson', o)
    g.remove('ModificationsJson', SLOT)
    g.put('Units', MAR, {'IsUnitModification': False, 'DisplayInArmory': True})
    g.put('SpecializationAvailabilitiesJson', CARD, {'MaxAvailabilityXp0': 3});g.put('SpecializationAvailabilitiesJson', nc, {'MaxAvailabilityXp0': 3})
    ok(not rows('ModificationsJson', UnitId=RES) and not rows('ModificationsJson', UnitId=MAR), 'no loadout slots left on either')
    tr = lambda c: sorted((x['UnitId'],) for x in rows('TransportAvailabilitiesJson', SpecializationAvailabilityId=c))
    ok(tr(CARD) == tr(nc) and len(tr(nc)) == 2, ('same transports', tr(CARD), tr(nc)))
    r.update(cards={'Reserve Marines': [CARD, 3, U[RES]['Cost']], 'Marines': [nc, 3, U[MAR]['Cost']]}, removed={'slot': SLOT, 'options': list(OPTS)})
    print('MARINES SPLIT', r)
