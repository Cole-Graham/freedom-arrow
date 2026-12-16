"""FA 1.5 timing rollback and proximity alignment. Lateralus, 16 Dec 2026."""

SMOKE = {30: (132, 136), 40: (73, 87, 192, 193, 414, 420)}
PLA_SMOKE = (2020599, 2021526, 2021528)
ROC_SMOKE = (2900012, 2900016)
BOMBS = (375, 376, 377, 379, 391, 414, 421, 422, 426, 428, 456, 457, 472, 492, 496, 709)
BOMB_COPIES = (2020204, 2020206, 2020212, 3000012)
DISPOSABLE = (212, 517, 534, 669, 757, 1005)
RELOAD = ('MagazineReloadTimeMin', 'MagazineReloadTimeMax')
AIM = ('AimTimeMin', 'AimTimeMax')
# Vanilla reference, previous FA value, 1.5 value, playable PLA copies.
PLA_PROXIMITY = (
    (220, 32, 27.5, {
        2014535: 'HQ-9A missile', 2014556: 'HQ-9B missile', 3000001: 'HQ-22 missile',
    }),
    (225, 28, 24.0, {
        2010601: 'HQ-12 / KS-1 ammunition', 2010615: 'HQ-16 ammunition',
    }),
    (89, 12, 10.5, {
        2017060: 'PL-5E', 2017067: 'PL-7', 2016548: 'PL-8', 2016975: 'PL-9',
        2016381: 'PL-10', 2016380: 'PL-12', 2016398: 'PL-15', 2017953: 'PL-16',
        2016474: 'PL-17', 2016478: 'PL-21', 2016167: 'TY-90', 2017083: 'TY-90',
    }),
)


def pair(row, fields):
    return tuple(row[k] for k in fields)


def apply(t, g, ok, rec):
    ammo, weapons = t['AmmunitionsJson'], t['WeaponsJson']
    if 1088 not in weapons:  # Earlier vanilla tables have the original shared Raiders row.
        return
    for duration, ids in SMOKE.items():
        for i in ids:
            ok(ammo[i]['SmokeDuration'] == duration, ('1.5 smoke', i))
            g.put('AmmunitionsJson', i, {'SmokeDuration': 60.0})
    for i in BOMBS:
        ok(pair(weapons[i], AIM) == (1, 1), ('1.5 bomb aim', i))
        g.put('WeaponsJson', i, dict.fromkeys(AIM, 0.0))

    # FA already sets the upper B-300 limit and all six existing disposable rows.
    ok(pair(weapons[742], RELOAD) == (5, 6), '1.5 B-300 with FA maximum')
    g.put('WeaponsJson', 742, {RELOAD[0]: 6.0})
    # Keep the new 1.5 links. Copy only the FA fallback times from the old shared row.
    ok(weapons[1088]['HUDName'] == weapons[212]['HUDName']
       and pair(weapons[1088], RELOAD) == (24, 24), '1.5 Raiders split')
    g.put('WeaponsJson', 1088, {k: weapons[212][k] for k in RELOAD})
    rec['balance_150'] = dict(smoke=sum(map(len, SMOKE.values())), bomb_loadouts=len(BOMBS),
                              reload_rows=[742, 1088])


def align_proximity(t, g, ok, rec, dev):
    # Apply after the HQ-9A source comparison and the ROC copy step.
    if 'balance_150' not in rec:
        return
    ammo = t['AmmunitionsJson']
    distance = ammo[220]['RadioFuseDistance']
    ok(ammo[220]['HUDName'] == '40N6' and distance == 27.5, '1.5 S-400 source')
    targets = {154: 'MIM-104E GEM+'}
    if dev:
        targets[2900010] = 'TK-III'
    for i, name in targets.items():
        ok(ammo[i]['HUDName'] == name and ammo[i]['RadioFuseDistance'] == 32,
           ('FA proximity before alignment', name))
        g.put('AmmunitionsJson', i, {'RadioFuseDistance': distance})
    rec['balance_150']['proximity'] = dict.fromkeys(targets.values(), distance)
    pla = {}
    for source, before, after, copies in PLA_PROXIMITY:
        ok(ammo[source]['RadioFuseDistance'] == after, ('1.5 reference', source))
        for i, name in copies.items():
            ok(ammo[i]['HUDName'] == name and ammo[i]['RadioFuseDistance'] == before
               and ammo[i]['HealthAOERadius'] == ammo[source]['HealthAOERadius'],
               ('PLA before alignment', i, name))
            g.put('AmmunitionsJson', i, {'RadioFuseDistance': after})
            pla[str(i)] = after
    rec['balance_150']['pla_proximity'] = pla


def verify(t, squad_reload, ok, dev):
    ammo, weapons = t['AmmunitionsJson'], t['WeaponsJson']
    if 1088 in weapons:
        expected = {i: after for _, _, after, copies in PLA_PROXIMITY for i in copies}
        ok(len(expected) == 17, 'PLA proximity record count')
        for i, distance in expected.items():
            ok(ammo[i]['RadioFuseDistance'] == distance, ('1.5 PLA proximity', i))
        links = [r for r in t['WeaponAmmunitionsJson'].values() if r['AmmunitionId'] in expected]
        ok({r['AmmunitionId'] for r in links} == expected.keys()
           and all(t['Units'][r['UnitId']]['CountryId'] == 4 for r in links),
           'PLA proximity records linked exclusively to China')
        for i in (154, 211, 220) + ((2900010,) if dev else ()):
            ok(ammo[i]['RadioFuseDistance'] == 27.5 and ammo[i]['HealthAOERadius'] == 40,
               ('1.5 FA proximity match', i))
    for i in SMOKE[30] + SMOKE[40] + PLA_SMOKE + (ROC_SMOKE if dev else ()):
        ok(ammo[i]['SmokeDuration'] == 60, ('FA smoke', i))
    for i in BOMBS + tuple(i for i in BOMB_COPIES if i in weapons):
        ok(pair(weapons[i], AIM) == (0, 0), ('FA bomb aim', i))
    ok(pair(weapons[742], RELOAD) == (6, 6), 'FA B-300')
    for i in DISPOSABLE:
        ok(pair(weapons[i], RELOAD) == (7, 7), ('FA disposable', i))
    raiders = 1088 if 1088 in weapons else 212
    ok(pair(weapons[raiders], RELOAD) == (7, 7), 'Raiders fallback')
    ok(squad_reload['squads'][f'70:{raiders}'] ==
       {'carriers': 8, 'rate': 24.32, 'reload': 19.737}, 'FA Marine Raiders CQC')
