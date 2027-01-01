"""Our vehicles keep their own name with every engine. BA Codex 31 Dec 2026, seen in the speed tests of dev.8 (Virgil C537): the Stormer HVM v2 was called "M6" on the battlefield. The engine options were copied from
the M2A3 Bradley and the M6 Linebacker with their ReplaceUnitName ("M2A4 Bradley", "M6", "M6A4"), so an Ajax or a Puma with the upgraded engine carried an American name. Only this field is emptied: engine, price, order and options stay."""
WRONG = {'M2A4 Bradley', 'M6', 'M6A4'}
UNITS = {'SG Hunter', 'SG Bionix II', 'DE Puma', 'K21 KNIFV', 'TEST UK Ajax', 'TEST UK Stormer HVM', 'TEST KR AS21 Redback', 'UK Ajax Recce', 'UK Ajax v2', 'UK Stormer HVM v2', 'UK Ares', 'UK Ares Recce'}


def apply(t, g, ok):
    U, M, O = t['Units'], t['ModificationsJson'], t['OptionsJson']; own = {i for i, u in U.items() if u and i >= 900}; done = {}
    for i, o in O.items():
        m = M.get(o['ModificationId']) if o else None
        if m and m['UnitId'] in own and o.get('ReplaceUnitName') in WRONG and U[m['UnitId']]['HUDName'].strip() not in WRONG:
            ok(m['Type'] == 2, (i, 'an engine option')); done.setdefault(U[m['UnitId']]['Name'], []).append(o['ReplaceUnitName']); g.put('OptionsJson', i, {'ReplaceUnitName': None})
    ok(set(done) <= UNITS, ('only these take a name of the Bradley or the Linebacker', sorted(set(done) - UNITS)))
    return done
