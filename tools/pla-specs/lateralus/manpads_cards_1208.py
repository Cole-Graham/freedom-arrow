"""MANPADS squads in the infantry tab: 4 -> 6 cards (Lateralus 8 Dec 2026 07:3x PST, thread 1568104480459722894: "All infantry that carry manpads in
the infantry tab increase from 4 -> 6 cards, unless they are elite units like Rangers Stinger, Sky Wolf Commandos, etc.").
Infantry (Units.Type 2) in the infantry tab (CategoryType 1) with a MANPADS weapon (WeaponsJson.Type 85) and 4 cards in a deck. Left out:
Rangers Stinger and Sky Wolf Commandos (elite; Sky Wolf already 3), recon-tab teams (Spetsnaz GRU, STT, Air Defense Scouts) and cards in no deck.
ROC AA Team (5034) exists only in dev builds. Every value is checked first."""
UNITS = {69: 'Stinger team', 109: 'VDV Igla', 120: 'PZRK Igla', 134: 'PZRK Verba', 371: 'Mech. Riflemen AA', 404: 'Motostrelki Igla',
         413: 'Troopers AA', 522: 'Piorun', 613: 'BARS Igla', 1145: 'QW-12 Patrol', 1153: 'QW-2 Team', 1169: 'FN-6 Team',
         1194: 'Marine QW-2 Team', 1197: 'AA Troopers', 5034: 'ROC AA Team'}
# Tim Gery 9 Dec 14:3x (#roc): one FIM-92F added to the ROC SMAW Team ('Combined Arms Team', infantry tab, 4 cards), so this rule covered it
# (5059, dev only). Osama 20 Dec 03:5x (blue dragons thread): "Combine Arms Team remove stingers" (tools/roc/osama_infantry_1220.py): it
# carries no MANPADS any more, so it left this list and keeps its 4 cards.
ELITE = {73: 'Rangers Stinger', 6001: 'Sky Wolf Commandos'}


def apply(t, g, ok, rec):
    U, W, SW, SM, SA = (t[k] for k in ('Units', 'WeaponsJson', 'SquadWeaponsJson', 'SquadMembersJson', 'SpecializationAvailabilitiesJson'))
    manpads = set()
    for r in list(SW.values()) + list(SM.values()):
        if r and r['UnitId'] in U:
            for k in ('WeaponId', 'PrimaryWeaponId', 'SpecialWeaponId'):
                w = W.get(r.get(k) or 0)
                if w and w['Type'] == 85: manpads.add(r['UnitId'])
    decked = {r['UnitId'] for r in SA.values() if r}
    # every non-elite infantry-tab MANPADS squad with 4 cards is on the list (catches new cards added later)
    found = {u for u in manpads if U[u]['Type'] == 2 and U[u]['CategoryType'] == 1 and u in decked and u not in ELITE
             and any(r and r['UnitId'] == u and r['MaxAvailabilityXp0'] == 4 for r in SA.values())}
    want = {u for u in UNITS if u in U}
    ok(found == want, ('MANPADS infantry-tab squads with 4 cards', sorted(found ^ want)))
    done = {}
    for u in sorted(want):
        ok(U[u]['HUDName'].startswith(UNITS[u]) or UNITS[u] in U[u]['HUDName'], (u, U[u]['HUDName']))
        rows = [r for r in SA.values() if r and r['UnitId'] == u]
        ok(rows and all(r['MaxAvailabilityXp0'] == 4 for r in rows), (u, UNITS[u], [(r['Id'], r['MaxAvailabilityXp0']) for r in rows]))
        for r in rows: g.put('SpecializationAvailabilitiesJson', r['Id'], {'MaxAvailabilityXp0': 6})
        done[UNITS[u]] = len(rows)
    for u in ELITE:
        ok(all(r['MaxAvailabilityXp0'] != 6 for r in SA.values() if r and r['UnitId'] == u), ('elite unchanged', ELITE[u]))
    rec['manpads_cards_1208'] = {'cards': [4, 6], 'squads': done}
    print('MANPADS CARDS 1208', rec['manpads_cards_1208'])
