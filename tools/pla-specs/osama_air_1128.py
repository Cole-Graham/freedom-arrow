"""Osama 28 Nov 2026 22:5x PST (China cosmetic work thread):
- "F-35C remove the MAKO options": its two 1x MAKO bay options (31193 left, 31194 right; mako_f35_1123 + air_hypersonic_600_1124), the MAKO mount
  link (TurretUnits, mount 2002026) and the MAKO ammunition row (WeaponAmmunitions, weapon 2002025) are removed. F-35A and F-22 keep theirs.
- "B-1B and B-52 swap specs. So B1 is in stryker and B52 is in air naval": the two availability rows swap SpecializationId (B-1B card 793:
  Air Naval 5 -> Stryker 6; B-52H card 786: Stryker 6 -> Air Naval 5). Card counts stay with each plane.
- 23:1x "B-21 remove the ARRW": the B-21's "2x AGM-183A ARRW" loadout (option 20203), its mount link (turret 2001665) and its ARRW
  ammunition row are removed. The B-52H keeps its ARRW options."""
F35C, MAKO_OPTS, MAKO_MOUNT, MAKO_WEAPON = 741, (31193, 31194), 2002026, 2002025
B1B, B52, AIR_NAVAL, STRYKER = 293, 300, 5, 6
B21, B21_ARRW_OPT, B21_ARRW_MOUNT, ARRW_WEAPON = 965, 20203, 2001665, 2001365


def apply(t, g, ok, rec):
    U, O, SA = t['Units'], t['OptionsJson'], t['SpecializationAvailabilitiesJson']
    rows = lambda tab, **kw: sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])
    ok(U[F35C]['HUDName'] == 'F-35C' and all(O[o]['UIName'] == '1x MAKO' and O[o]['Name'].endswith('1xMAKO') for o in MAKO_OPTS), 'F-35C MAKO options')
    tu, wa = rows('TurretUnitsJson', UnitId=F35C, TurretId=MAKO_MOUNT), rows('WeaponAmmunitionsJson', UnitId=F35C, WeaponId=MAKO_WEAPON)
    ok(len(tu) == 1 and len(wa) == 1, ('F-35C MAKO links', len(tu), len(wa)))
    for o in MAKO_OPTS: g.remove('OptionsJson', o)
    g.remove('TurretUnitsJson', tu[0]['Id']); g.remove('WeaponAmmunitionsJson', wa[0]['Id'])
    ok(not any(o and 'MAKO' in (o.get('Name') or '').upper() and o.get('ModificationId') in {m['Id'] for m in rows('ModificationsJson', UnitId=F35C)} for o in O.values()), 'F-35C has no MAKO option')
    b1, b52 = rows('SpecializationAvailabilitiesJson', UnitId=B1B), rows('SpecializationAvailabilitiesJson', UnitId=B52)
    ok(U[B1B]['HUDName'].startswith('B-1B') and U[B52]['HUDName'].startswith('B-52') and [r['SpecializationId'] for r in b1] == [AIR_NAVAL] and [r['SpecializationId'] for r in b52] == [STRYKER],
       ('B-1B / B-52 cards before', [(r['Id'], r['SpecializationId']) for r in b1 + b52]))
    g.put('SpecializationAvailabilitiesJson', b1[0]['Id'], {'SpecializationId': STRYKER})
    g.put('SpecializationAvailabilitiesJson', b52[0]['Id'], {'SpecializationId': AIR_NAVAL})
    ok(U[B21]['HUDName'].startswith('B-21') and O[B21_ARRW_OPT]['UIName'] == '2x AGM-183A ARRW' and O[B21_ARRW_OPT].get('Turret0Id') == B21_ARRW_MOUNT, 'B-21 ARRW option')
    tu21, wa21 = rows('TurretUnitsJson', UnitId=B21, TurretId=B21_ARRW_MOUNT), rows('WeaponAmmunitionsJson', UnitId=B21, WeaponId=ARRW_WEAPON)
    ok(len(tu21) == 1 and len(wa21) == 1, ('B-21 ARRW links', len(tu21), len(wa21)))
    g.remove('OptionsJson', B21_ARRW_OPT); g.remove('TurretUnitsJson', tu21[0]['Id']); g.remove('WeaponAmmunitionsJson', wa21[0]['Id'])
    ok(not any(o and o.get('Turret0Id') == B21_ARRW_MOUNT for o in O.values()), 'no option uses the B-21 ARRW mount')
    rec['osama_air_1128'] = {'f35c_mako_removed': list(MAKO_OPTS), 'b1b': [AIR_NAVAL, STRYKER], 'b52': [STRYKER, AIR_NAVAL], 'b21_arrw_removed': B21_ARRW_OPT}
    print('OSAMA AIR 1128', rec['osama_air_1128'])
