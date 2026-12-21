"""China transport options, Ambush Team price (Lateralus 20 Dec 2026 20:48 PST, thread Lateralus, Discord 1584432375067181069):
"-some infantry in China have transport options that don't have enough seats for them, that should never happen
 -Ambush Team: Price 40 -> 50 points
 -Sky Wolf Commandos: Remove ZSL-92 as transport option"

apply():
- Seats: every China transport option (TransportAvailabilities row) whose vehicle has fewer seats (Units.InfantrySlots) than the squad has
  men (SquadMembers rows) in every one of its loadouts is removed (the smallest loadout variant of the squad against the smallest loadout
  variant of the vehicle; Lateralus 21:50: an option that one loadout fits is allowed). In
  0.9.15-dev.25 that is the Godswords (12 men, PLAGF Light) in the CSK-131 (9 seats) and the ZSL-92 (8 seats); they keep the Z-20J (13) and
  the CSZ-181 (12). The rows are found by rule, not by id, and the found set is checked against EXPECTED so a new case is seen, not removed
  silently.
- Sky Wolf Commandos (PLAGF Light): the ZSL-92 option is removed; Z-20J, CSZ-181 and CSK-131 stay.
- Ambush Team (PLARF Rocket Conscript Force): Cost 40 -> 50.

check(): run by batch_0_9_5b.py on the final tables, every country. A transport option that no loadout of the squad fits stops the build.
Lateralus 20 Dec 21:50 PST: "This build check should not block a build if one of the loadouts of an infantry can fit". So these pass and are
only printed: Ognemetchiki in the BMO-1 (4 seats; RPO-A loadout 4 men, Incendiary 7) and Spetsnaz Alpha in the ZIL Karatel Punisher (10
seats; Close Quarters 10 men, Standoff 14). The game refuses the too-big loadout at the buy menu in battle (OrderValidator.NoSquadSlots)."""
from collections import Counter, defaultdict

CHINA = 4
EXPECTED = {('Godswords 东方神剑', 'CSK-131'), ('Godswords 东方神剑', 'ZSL-92')}


def short(t, every=True):
    """[(transport row, squad unit, vehicle unit, men, seats)] for the transport options with fewer seats than men: every=True, no loadout of
    the squad fits (men = its smallest loadout); every=False, at least one loadout does not fit (men = its biggest loadout)."""
    U, SA, TA = t['Units'], t['SpecializationAvailabilitiesJson'], t['TransportAvailabilitiesJson']
    men = Counter(r['UnitId'] for r in t['SquadMembersJson'].values() if r)
    swaps = defaultdict(set)   # unit -> the units its loadout options swap it for
    for o in t['OptionsJson'].values():
        m = t['ModificationsJson'].get(o['ModificationId']) if o and o.get('ReplaceUnitId') else None
        if m and U.get(o['ReplaceUnitId']) and o['ReplaceUnitId'] != m['UnitId']: swaps[m['UnitId']].add(o['ReplaceUnitId'])

    def family(u):
        seen, todo = {u}, [u]
        while todo:
            for v in swaps[todo.pop()] - seen: seen.add(v); todo.append(v)
        return seen
    out = []
    for r in sorted((r for r in TA.values() if r), key=lambda r: r['Id']):
        sa = SA.get(r['SpecializationAvailabilityId'])
        if not sa or not U.get(sa['UnitId']) or not U.get(r['UnitId']): continue
        need = (min if every else max)(men[v] for v in family(sa['UnitId'])); seats = min(U[v].get('InfantrySlots') or 0 for v in family(r['UnitId']))
        if seats < need: out.append((r, U[sa['UnitId']], U[r['UnitId']], need, seats))
    return out


def apply(t, g, ok, rec):
    U, S, SA, TA = t['Units'], t['SpecializationsJson'], t['SpecializationAvailabilitiesJson'], t['TransportAvailabilitiesJson']
    out = {'removed': []}

    def card(hud, spec):
        us = [u for u in U.values() if u and u.get('HUDName') == hud and u.get('DisplayInArmory') and not u.get('IsUnitModification')]
        ok(len(us) == 1 and us[0]['CountryId'] == CHINA, (hud, 'one China card', len(us)))
        sa = [r for r in SA.values() if r and r['UnitId'] == us[0]['Id']]
        ok(len(sa) == 1 and S[sa[0]['SpecializationId']]['Name'] == spec, (hud, 'in', spec, [S[r['SpecializationId']]['Name'] for r in sa]))
        return us[0], sa[0]

    def options(sa): return sorted(U[r['UnitId']]['HUDName'] for r in TA.values() if r and r['SpecializationAvailabilityId'] == sa['Id'])

    # seats
    bad = [x for x in short(t) if x[1]['CountryId'] == CHINA]
    ok({(s['HUDName'], v['HUDName']) for _, s, v, _, _ in bad} == EXPECTED, ('China transport options short of seats', [(s['HUDName'], v['HUDName'], n, k) for _, s, v, n, k in bad]))
    for r, s, v, need, seats in bad:
        g.remove('TransportAvailabilitiesJson', r['Id'])
        out['removed'].append({'squad': s['HUDName'], 'men': need, 'transport': v['HUDName'], 'seats': seats, 'row': r['Id'], 'why': 'seats'})
    gods, gsa = card('Godswords 东方神剑', 'PLA PLAGF Light')
    ok(options(gsa) == ['CSZ-181', 'Z-20J'], ('Godswords keep the Z-20J and the CSZ-181', options(gsa)))

    # Sky Wolf Commandos: no ZSL-92
    wolf, wsa = card('Sky Wolf Commandos 天狼突击队', 'PLA PLAGF Light')
    ok(options(wsa) == ['CSK-131', 'CSZ-181', 'Z-20J', 'ZSL-92'], ('Sky Wolf transports before', options(wsa)))
    row, = [r for r in TA.values() if r and r['SpecializationAvailabilityId'] == wsa['Id'] and U[r['UnitId']]['HUDName'] == 'ZSL-92']
    g.remove('TransportAvailabilitiesJson', row['Id'])
    out['removed'].append({'squad': wolf['HUDName'], 'transport': 'ZSL-92', 'row': row['Id'], 'why': 'Lateralus'})
    ok(options(wsa) == ['CSK-131', 'CSZ-181', 'Z-20J'], ('Sky Wolf transports after', options(wsa)))
    ok(not [x for x in short(t) if x[1]['CountryId'] == CHINA], 'no China transport option short of seats')

    # Ambush Team 40 -> 50
    amb, asa = card('Ambush Team 伏击组', 'PLA PLARF Rocket Conscript Force')
    ok(amb['Cost'] == 40 and not amb.get('OriginalCost') and not [m for m in t['ModificationsJson'].values() if m and m['UnitId'] == amb['Id']], ('Ambush Team before: 40, no loadout slot', amb['Cost']))
    g.put('Units', amb['Id'], {'Cost': 50})
    ok(amb['Cost'] == 50, 'Ambush Team 50')
    out['ambush_team'] = {'unit': amb['Id'], 'cost': [40, 50]}
    out['godswords'] = {'unit': gods['Id'], 'transports': options(gsa)}; out['sky_wolf'] = {'unit': wolf['Id'], 'transports': options(wsa)}
    rec['transport_seats_1220'] = out
    return out


def check(t, ok):
    bad = sorted({(s['HUDName'], v['HUDName']) for _, s, v, _, _ in short(t)})
    ok(not bad, ('transport options that no loadout of the squad fits', bad))
    return {'only some loadouts fit': sorted({(s['HUDName'], v['HUDName'], need, seats) for _, s, v, need, seats in short(t, every=False)})}
