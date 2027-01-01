"""Testing, a nation of its own for the hidden units, dev builds only. Osama 30 Dec 2026 02:12 and 02:13 PST: "or we can make hidden units a special faction, just add like a plain white flag and that would be the
testing faction with the test unit hidden units specsi n there", "that makes more sense" (at 02:09: "can you just remove the hidden units specs even for devs").
- Country 7 'Testing', flag FA_TEST_FLAG (plain white cloth, tools/icons-src/make_test_flag.py). The three specs of test_specs_1123.py (26 China, 27 USA, 28 Russia) move there and show; their cards are the hidden units
  (docs/roster/hidden-units.md), with the card count they had.
- Not a preview: the specs have 64 slots and 100,000 points, so a developer can build a deck with them. The bots never draw them (AiDeck.DevSpecs, BotNations), the lobby does not show the flag (LobbyFlags.cs).
- The units carry the TEST tag as before (unit_status.py does not count this nation as a visible one).
In a release there is no such nation: test_specs_release_1129.py takes the three specs and their cards out."""
COUNTRY, FLAG = 7, 'FA_TEST_FLAG'
SPECS = {26: (4, 'China'), 27: (2, 'USA'), 28: (1, 'Russia')}   # spec: (nation its units come from, its name)


PARKED = {'EU UK Javelin': (80, 27), 'EU DE MELLS-Trupp': (25, 27)}   # unit: (spec it leaves, hidden-unit spec). Osama 1 Jan 2027 02:39: "remove javelin detachment from iron division" (V875); Europe has no list of its own here. 02:52: "Germany panzerbrigade remove spike" (V884): the team; the launchers on the Puma and the Boxer CRV stay


def apply(t, g, ok, rec, dev):
    if not dev: return 'not in this build'
    C, S, SA, U = (t[k] for k in ('CountriesJson', 'SpecializationsJson', 'SpecializationAvailabilitiesJson', 'Units'))
    ok(COUNTRY not in C and all(S[i]['UIName'] == 'Test: Hidden Units' and S[i]['CountryId'] == c for i, (c, _) in SPECS.items()), 'country 7 free, the three hidden-unit specs')
    for name, (spec, to) in PARKED.items():
        u, = [i for i, x in U.items() if x and x['Name'] == name]; c, = [r for r in SA.values() if r and r['UnitId'] == u]; ok(c['SpecializationId'] == spec, (name, 'its one card', c)); g.put('SpecializationAvailabilitiesJson', c['Id'], {'SpecializationId': to})
        for i in [i for i, r in t['TransportAvailabilitiesJson'].items() if r and r['SpecializationAvailabilityId'] == c['Id']]: g.remove('TransportAvailabilitiesJson', i)   # a ride would show as a card here
    g.put('CountriesJson', COUNTRY, {**{k: v for k, v in C[4].items() if k != 'Id'}, 'Name': 'Testing', 'UIName': 'Testing', 'FlagFileName': FLAG}); out = {}
    for i, (c, name) in SPECS.items():
        g.put('SpecializationsJson', i, {'CountryId': COUNTRY, 'UIName': f'Hidden units: {name}', 'Icon': C[c]['FlagFileName'], 'ShowInHangar': True, 'UIDescription': 'DEVELOPER TEST. Units taken out of the mod. Not balanced. Dev builds only.'})
        mine = [r['UnitId'] for r in SA.values() if r and r['SpecializationId'] == i]
        ok(mine and all(len([1 for r in SA.values() if r and r['UnitId'] == u]) == 1 for u in mine), (name, 'hidden units have no other card'))
        for u in mine: g.put('Units', u, {'CountryId': COUNTRY, 'DisplayInArmory': True})
        out[name] = sorted(U[u]['HUDName'] for u in mine)
    rec['testing_nation_1230'] = out
    return {k: len(v) for k, v in out.items()}
