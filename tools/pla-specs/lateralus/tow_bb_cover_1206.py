"""TOW-BB ignore cover 25% (Lateralus 6 Dec 2026 19:0x PST, thread Lateralus: "add 25% ignore cover to TOW-BB").
Both 'Missile AT TOW BunkerBuster HE' rows (HUD TOW-BB): 2000185, the FA copy that every TOW launcher with the BB round fires (Bradley ESV
'ATGM TOW BB x2' and the TOW-2 launchers), and vanilla 458 (no weapon fires it in FA). IgnoreCover 0 -> 0.25."""
ROUNDS, IC = (2000185, 458), 0.25


def apply(t, g, ok, rec):
    A = t['AmmunitionsJson']
    ok(all(A[a]['HUDName'] == 'TOW-BB' and A[a]['Name'] == 'Missile AT TOW BunkerBuster HE' for a in ROUNDS), 'TOW-BB rows')
    before = {a: A[a].get('IgnoreCover') for a in ROUNDS}
    for a in ROUNDS: g.put('AmmunitionsJson', a, {'IgnoreCover': IC})
    ok(all(A[a]['IgnoreCover'] == IC for a in ROUNDS), 'TOW-BB ignore cover 0.25')
    rec['tow_bb_cover_1206'] = {'before': before, 'after': IC}
    return rec['tow_bb_cover_1206']
