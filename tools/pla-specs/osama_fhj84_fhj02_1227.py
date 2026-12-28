"""FHJ-84 for Thunder Gods, FHJ-02 Team for the Rocket Force (Osama 27 Dec 2026 19:11-19:14 PST, Virgil's channel: "we keep it as the FHJ-84 as a copy of the
flash", "The rocket force I want to turn into a FHJ-02 team", "Thunder Gods should get 12 ammo then"; to Lateralus: "I can rework the rocket force unit into a
more fire support With the FHJ-02"; 19:1x: "the FHJ-02 I want you to think of something interesting since it's sort of a rocket pod fire support infantry").
Until now one row stood for both launchers: the M202 Flash with a magazine of 7, 6 rockets a squad.
- FHJ-84 (new weapon and round): the shoulder launcher, an exact copy of the M202 Flash (698 / 550): 4 loaded, bursts of 4, reload 6 s. Thunder Gods (1143) carry it
  in place of the FHJ-02, 12 rockets as the Flash squads (6 before). 80 points unchanged.
- FHJ-02 (2013057 / 2013058): the seven-tube cluster launcher. Real one: 62 mm, 7 tubes, 21 kg empty, crew of 3, "7 rockets in 3.5 seconds", 800 m (ARMSNET). Here
  all 7 in one burst, 0.5 s apart, reload 20 s, aim 2-3 s, not on the move (as the QLZ-87 on its tripod), 700 m on the card (Osama 19:22: "Decently long range. Maybe 700?"): past the rifles (500) and light machine guns (600), short of the tripod QJZ-89 and QLZ-87 (800). The
  fire of each rocket is unchanged (damage 5 over 10 s, 40 m radius on the card).
  The idea: a WALL OF FIRE. The salvo spreads sideways, 80 m to each side at full range (40 m at half range), instead of landing on one spot: up to 240 m of
  front burns for 10 s (each fire reaches 40 m to every side). The up / down
  spread stays the Flash's 2: a flat rocket that starts low would burn the ground in front of its own team.
  Rocket speed 350 -> 200, that of the infantry grenade launchers (Osama 19:32: "What's the dispersion, at max range it'll miss?"). The spread is an angle and the
  game's gravity for direct fire is 70 (BattleSystemSettings.G): at 350 the rockets beside the target flew past it and came down up to 50 m (card) behind, no line. At
  200 they fall at 19 degrees at full range and land within about 10 m of the line, 1.9 s flight. Simulated on flat ground, fires that reach a squad in the middle, of 7:
  700 m 2.8 -> 3.8, 350 m 3.1 -> 7.0 (a Flash burst at 400 m: 3.7 of 4). Fire ordered on a spot of ground adds the game's own scatter, not simulated.
- Thermobaric Team (1177) -> FHJ-02 Team: it never had a thermobaric round. 12 men -> 6, armor 6 -> 8, as the QJZ-89 and QLZ-87 Teams of the same specialization; the
  machine gun goes; 28 rockets (Osama 19:22: "total ammo 28 (4 packs)"; 6 before); ZBD-86G as a second ride, as those teams. 60 -> 50 points (Osama 19:25: "I'm making it 6 man so if
  anything it should be cheaper"): between the PF-98 Team (45) and the QLZ-87 Team (55).
New rows from the 'plb' block, after every other row of it, so no number moves. Numbers from the data, not fired in a game."""
FLASH, FLASH_ROUND, FHJ02, FHJ02_ROUND = 698, 550, 2013057, 2013058
GODS, TEAM, LIKE = 1143, 1177, 1171          # Thunder Gods, the Rocket Force team, QLZ-87 Team
QBZ, QBB, MEN = 2012205, 2012207, 6
ICON84, ICON02 = 'FA_PLA_WP_FHJ84', 'FA_PLA_WP_FHJ02'
NAMES = ('Id', 'Name', 'HUDName', 'HUDIcon')


def apply(t, g, ok, rec):
    U, W, A, SM, SW, WA, AR = (t[k] for k in ('Units', 'WeaponsJson', 'AmmunitionsJson', 'SquadMembersJson', 'SquadWeaponsJson', 'WeaponAmmunitionsJson', 'ArmorsJson'))
    rows = lambda tab, **kw: sorted((r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())), key=lambda r: r['Id'])
    one = lambda tab, **kw: (lambda r: r[0] if len(r) == 1 else ok(False, (tab, kw, len(r))))(rows(tab, **kw))
    same = lambda x, y, skip: all(x.get(k) == y.get(k) or (not x.get(k) and not y.get(k)) for k in set(x) | set(y) if k not in skip)
    ok((W[FLASH]['HUDName'], W[FHJ02]['HUDName'], U[GODS]['HUDName'][:12], U[TEAM]['HUDName'], U[LIKE]['HUDName']) ==
       ('M202 Flash', 'FHJ-02', 'Thunder Gods', 'Thermobaric Team', 'QLZ-87 Team'), 'Flash, FHJ-02, Thunder Gods, Thermobaric Team, QLZ-87 Team')
    ok(same(A[FLASH_ROUND], A[FHJ02_ROUND], NAMES) and same(W[FLASH], W[FHJ02], NAMES + ('MagazineSize',)) and (W[FLASH]['MagazineSize'], W[FHJ02]['MagazineSize']) == (4, 7),
       'before: the FHJ-02 is the Flash with a magazine of 7')
    ok({r['UnitId'] for r in rows('WeaponAmmunitionsJson', WeaponId=FHJ02) if rows('SpecializationAvailabilitiesJson', UnitId=r['UnitId'])} == {GODS, TEAM},
       'only Thunder Gods and the Rocket Force team field it')
    ok(not any(r and 'FHJ-84' in str(r.get('HUDName')) for tab in (A, W) for r in tab.values()), 'no FHJ-84 row yet')
    # FHJ-84 = the Flash
    with g.scope('plb'):   # reserved block of the live China and later rows: no other row number moves
        round84 = g.add('AmmunitionsJson', A[FLASH_ROUND], {'Name': 'PLA infantry FHJ-84 0', 'HUDName': 'FHJ-84 incendiary rocket', 'HUDIcon': A[FHJ02_ROUND]['HUDIcon']})
        w84 = g.add('WeaponsJson', W[FLASH], {'Name': 'PLA infantry FHJ-84', 'HUDName': 'FHJ-84', 'HUDIcon': ICON84})
        card = one('SpecializationAvailabilitiesJson', UnitId=TEAM)['Id']
        like = {r['UnitId']: r for r in rows('TransportAvailabilitiesJson', SpecializationAvailabilityId=one('SpecializationAvailabilitiesJson', UnitId=LIKE)['Id'])}
        have = {r['UnitId'] for r in rows('TransportAvailabilitiesJson', SpecializationAvailabilityId=card)}
        ok(have < set(like) and all(U[i]['InfantrySlots'] >= MEN for i in like), ('rides', sorted(have), sorted(like)))
        for i in sorted(set(like) - have): g.add('TransportAvailabilitiesJson', like[i], {'SpecializationAvailabilityId': card})
    man = one('SquadMembersJson', UnitId=GODS, SpecialWeaponId=FHJ02)
    g.put('SquadMembersJson', man['Id'], {'SpecialWeaponId': w84})
    g.put('SquadWeaponsJson', one('SquadWeaponsJson', UnitId=GODS, WeaponId=FHJ02)['Id'], {'WeaponId': w84})
    r = one('WeaponAmmunitionsJson', UnitId=GODS, WeaponId=FHJ02); ok(r['Quantity'] == 6, 'Thunder Gods had 6 rockets')
    flash_load = {x['Quantity'] for x in rows('WeaponAmmunitionsJson', WeaponId=FLASH)}; ok(flash_load == {12}, ('Flash squads carry 12', flash_load))
    g.put('WeaponAmmunitionsJson', r['Id'], {'WeaponId': w84, 'AmmunitionId': round84, 'Quantity': 12})
    # FHJ-02 = the seven-tube launcher
    g.put('WeaponsJson', FHJ02, {'HUDIcon': ICON02, 'ShotsPerBurstMin': 7, 'ShotsPerBurstMax': 7, 'TimeBetweenShotsInBurst': 0.5, 'MagazineReloadTimeMin': 20.0,
                                 'MagazineReloadTimeMax': 20.0, 'AimTimeMin': 2.0, 'AimTimeMax': 3.0, 'CanShootOnTheMove': False})
    g.put('AmmunitionsJson', FHJ02_ROUND, {'GroundRange': 350.0, 'DispersionHorizontalRadius': 40.0, 'MuzzleVelocity': 200.0})
    # the team
    men = rows('SquadMembersJson', UnitId=TEAM); gunner = [m for m in men if m['SpecialWeaponId'] == FHJ02]
    plain = [m for m in men if m['PrimaryWeaponId'] == QBZ and not m['SpecialWeaponId']]
    ok(len(men) == 12 and len(gunner) == 1 and len(plain) == 10 and U[TEAM]['Cost'] == 60, ('the team before', len(men), len(gunner), len(plain), U[TEAM]['Cost']))
    keep = {m['Id'] for m in gunner + plain[:MEN - 1]}
    for m in men:
        if m['Id'] not in keep: g.remove('SquadMembersJson', m['Id'])
        elif not m['SpecialWeaponId']: g.put('SquadMembersJson', m['Id'], {'DeathPriority': 2})
    for tab in ('SquadWeaponsJson', 'WeaponAmmunitionsJson'): g.remove(tab, one(tab, UnitId=TEAM, WeaponId=QBB)['Id'])
    g.put('SquadWeaponsJson', one('SquadWeaponsJson', UnitId=TEAM, WeaponId=FHJ02)['Id'], {'Order': 2})
    g.put('WeaponAmmunitionsJson', one('WeaponAmmunitionsJson', UnitId=TEAM, WeaponId=FHJ02)['Id'], {'Quantity': 28})
    armor, like_armor = (AR[one('UnitArmorsJson', UnitId=i)['ArmorId']] for i in (TEAM, LIKE))
    ok(len(rows('UnitArmorsJson', ArmorId=armor['Id'])) == 1 and (armor['ArmorValue'], armor['MaxHealthPoints']) == (6, 60), 'the team has its own armor row')
    ok((like_armor['ArmorValue'], like_armor['MaxHealthPoints'], len(rows('SquadMembersJson', UnitId=LIKE))) == (8, 5 * MEN, MEN), 'QLZ-87 Team: 6 men, armor 8, 5 health a man')
    g.put('ArmorsJson', armor['Id'], {'ArmorValue': 8, 'MaxHealthPoints': 5 * MEN})
    g.put('Units', TEAM, {'HUDName': 'FHJ-02 Team', 'Cost': 50, 'ThumbnailFileName': 'FA_PLA_INF_WPN_FHJ02'})   # own unit icon (Lateralus 28 Dec 2026)
    # after
    ok(same(W[w84], W[FLASH], NAMES) and same(A[round84], A[FLASH_ROUND], NAMES), 'FHJ-84 = M202 Flash')
    for uid, weapon, n, size in ((GODS, w84, 12, 9), (TEAM, FHJ02, 28, MEN)):
        now = rows('SquadMembersJson', UnitId=uid); carried = {w for m in now for w in (m['PrimaryWeaponId'], m['SpecialWeaponId']) if w}
        ok(len(now) == size and carried == {r['WeaponId'] for r in rows('SquadWeaponsJson', UnitId=uid)} == {r['WeaponId'] for r in rows('WeaponAmmunitionsJson', UnitId=uid)},
           (uid, 'card + ammunition = carried weapons'))
        ok([m['DeathPriority'] for m in now if m['SpecialWeaponId'] == weapon] == [1] and one('WeaponAmmunitionsJson', UnitId=uid, WeaponId=weapon)['Quantity'] == n, (uid, 'one launcher', n))
    ok((A[FHJ02_ROUND]['DispersionHorizontalRadius'], A[FHJ02_ROUND]['DispersionVerticalRadius'], A[FHJ02_ROUND]['HealthAOERadius']) == (40.0, 2.0, 20.0), 'wall of fire: wide, not deep')
    ok(A[FHJ02_ROUND]['MuzzleVelocity'] ** 2 / 70.0 > 1.5 * A[FHJ02_ROUND]['GroundRange'], 'the slower rocket still reaches its range (gravity 70)')
    ok(28 // W[FHJ02]['MagazineSize'] == 4 and 28 % W[FHJ02]['MagazineSize'] == 0 and 12 % W[w84]['MagazineSize'] == 0, 'whole loads only')
    rec['osama_fhj84_fhj02_1227'] = {'FHJ-84': {'weapon': w84, 'round': round84, 'unit': GODS, 'rockets': [6, 12]},
                                     'FHJ-02 Team': {'unit': TEAM, 'men': [12, MEN], 'armor': [6, 8], 'rockets': [6, 28], 'burst': [4, 7], 'range_card': [400, 700], 'spread_card': [4, 80], 'cost': [60, 50]}}
    return rec['osama_fhj84_fhj02_1227']
