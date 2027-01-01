"""The places of Japan's two specs and two cards that stand in both. Osama 1 Jan 2027, 02:2x: Japan's 2nd Division "shouldn't get helos", "japan need some fleshing out" (Virgil V865, V869, V897 4). Dev builds only.
- 2nd Division: the places and points of Russia's Mechanized Infantry, the only template without a helicopter place (all specs add up to 5,250 points). Its two air places get the F-2A and the F-15J (Virgil's picks).
- Special Operations Group had no support card: the Type 73 Truck and the Type 93 Kin-SAM of the 2nd Division. Only a supply truck may stand in two specs, so the truck gets a second card row here; the two jets and the Kin-SAM are copies (pacific_union_1230.MORE)."""
MECH, SOG, TEMPLATE = 112, 113, 'Mechanized Infantry'
CARDS = (('JP Type 73', SOG, 6),)   # internal name, spec, cards


def apply(t, g, ok, rec):
    S, SA, U = t['SpecializationsJson'], t['SpecializationAvailabilitiesJson'], t['Units']; i, = [i for i, s in S.items() if s and s['Name'] == TEMPLATE and s['CountryId'] == 1 and not s['HelicoptersSlots']]
    size = lambda k: {f: v for f, v in S[k].items() if f.endswith(('Slots', 'Points'))}; total = lambda k: sum(v for f, v in size(k).items() if f.endswith('Points')); ok(total(i) == total(MECH) == 5250 and not size(i)['HelicoptersPoints'] and size(i)['AirSlots'] == 2, ('the template', size(i)))
    ok(not any(r and r['SpecializationId'] == MECH and U[r['UnitId']]['CategoryType'] == 5 for r in SA.values()), 'no helicopter on the card list of the 2nd Division'); g.put('SpecializationsJson', MECH, size(i)); out = {}
    for name, spec, cards in CARDS:
        u, = [k for k, x in U.items() if x and (x['Name'] or '').strip() == name]; have = [r for r in SA.values() if r and r['UnitId'] == u]; ok(len(have) == 1 and have[0]['SpecializationId'] == MECH + SOG - spec, (name, 'one card, in the other spec', have))
        g.add('SpecializationAvailabilitiesJson', have[0], {'SpecializationId': spec, 'MaxAvailabilityXp0': cards}); out[name] = (spec, cards)
    rec['osama_pacific_places_0101'] = {'places': size(MECH), 'cards': out}; return rec['osama_pacific_places_0101']
