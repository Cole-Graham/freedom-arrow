"""Godswords rate of fire +11% (Osama 29 Nov 2026 00:4x PST, thread 1567745029781454889: "what are things we can do to increase the godswords
rate of fire by about 10%", then "between bursts min and max?", "lets set it to 3.6 next patch"). Both QTS-11 weapons fire 1-round bursts, so the
pause between bursts is the pause between shots: TimeBetweenBurstsMin/Max 4.0 -> 3.6 s on the QTS-11 rifle (2004004) and the QTS-11 grenade
launcher (2019270). Reload, damage and magazines unchanged. 00:5x: "the dispersion height is wrong, it should be 5m height ... for the QTS-11
grenade launcher": its round 2019271 DispersionVerticalRadius 2 -> 5 (the vanilla 40mm grenades row 118 has 5; horizontal radius stays 10). The weapon rows are shared (no per-squad copy, Lateralus 26 Nov), so every carrier
gets it: on 29 Nov these were Godswords 1181 (the only card outside the test specs), QTS-11 Digital Scouts 1014 and Falcon 1188 (no card) and
26 PLA Test spec units (no card in a release / RC). The check fails if another unit gets a card with either weapon."""
QTS, GL = 2004004, 2019270
GL_AMMO = 2019271


def apply(t, g, ok, rec):
    W, U, SM = t['WeaponsJson'], t['Units'], t['SquadMembersJson']
    users = sorted({(m['UnitId'], U[m['UnitId']]['HUDName']) for m in SM.values()
                    if m and m['UnitId'] in U and (m['PrimaryWeaponId'] in (QTS, GL) or m['SpecialWeaponId'] in (QTS, GL))})
    S, SA = t['SpecializationsJson'], t['SpecializationAvailabilitiesJson']
    cards = sorted({(u, n, S[r['SpecializationId']]['Name']) for u, n in users for r in SA.values() if r and r['UnitId'] == u})
    rec['osama_godswords_rof_1129_cards'] = cards
    ok([(u, sp) for u, n, sp in cards if 'Test' not in sp] == [(1181, 'PLA PLAGF Light')] and U[1181]['HUDName'].startswith('Godswords'),
       ('outside the test specs only Godswords has a card with a QTS-11', cards))
    for w in (QTS, GL):
        ok((W[w]['TimeBetweenBurstsMin'], W[w]['TimeBetweenBurstsMax'], W[w]['ShotsPerBurstMin'], W[w]['ShotsPerBurstMax']) == (4.0, 4.0, 1, 1),
           ('QTS-11 weapon %d 4 s, 1-round bursts' % w, W[w]['HUDName'], W[w]['TimeBetweenBurstsMin'], W[w]['TimeBetweenBurstsMax']))
        g.put('WeaponsJson', w, {'TimeBetweenBurstsMin': 3.6, 'TimeBetweenBurstsMax': 3.6})
    A = t['AmmunitionsJson']
    ok({r['AmmunitionId'] for r in t['WeaponAmmunitionsJson'].values() if r and r['WeaponId'] == GL} == {GL_AMMO}, 'QTS-11 GL fires round 2019271 only')
    ok((A[GL_AMMO]['DispersionHorizontalRadius'], A[GL_AMMO]['DispersionVerticalRadius'], A[118]['DispersionVerticalRadius']) == (10.0, 2.0, 5.0),
       ('QTS-11 GL dispersion 10 x 2, vanilla 40mm height 5', A[GL_AMMO]['DispersionHorizontalRadius'], A[GL_AMMO]['DispersionVerticalRadius']))
    g.put('AmmunitionsJson', GL_AMMO, {'DispersionVerticalRadius': 5.0})
    rec['osama_godswords_rof_1129'] = {'users': users, 'weapons': [W[w]['HUDName'] for w in (QTS, GL)]}
