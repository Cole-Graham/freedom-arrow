"""CM-501GA: anti-vehicle only, Javelin damage and penetration; Z-21 loadout renamed Long range anti-armor (Osama 3 Dec 2026 09:4x PST, thread
1572407822849810463 "China cosmetic work": "Change the cm 501GA loadout to Long Range Anti-armor. Cm 501ga doesn't target infantry, only vehicles
and it's damage and penetration profile is the same as Javelin").
Round 'PLA air CM-501GA' (an LMUR clone since osama_akd10_cm501_1201; only the PLA Catalogue Z-21 fires it):
- TargetType 38 (LMUR: vehicles and infantry) -> 36 (Javelin / Hellfire: vehicles only).
- Damage 20 -> 10.5, stress 600 -> 260, penetration 100 / 100 -> 140 / 140, no blast radius (was 20 / 20): the 'Missile AT Javelin' (44) values.
  Range 1000, speed 200, terminal guidance and top attack stay the LMUR's.
- Z-21 option 24645 'Multirole (8x CM-501GA, 14x FS-70A)' -> 'Long range anti-armor (8x CM-501GA)', +160 unchanged. Missiles only (Osama 3 Dec
  10:2x "The long range loadout remove the rockets", "It's missile only"): the outer pylons (Turret3/4, FS-70A x7) become the vanilla empty
  turret 160, as the Recon Z-21's 'Empty' option; the Z-21 gets a mount row for turret 160. FS-70A stays on the AKD-10 Multirole option.
Runs after osama_akd10_cm501_1201."""
JAV, OPT, EMPTY, Z21 = 44, 24645, 160, 1104
COPY = ('Damage', 'StressDamage', 'PenetrationAtMinRange', 'PenetrationAtGroundRange', 'HealthAOERadius', 'StressAOERadius', 'TargetType')


def apply(t, g, ok, rec):
    A, O, WA, U = t['AmmunitionsJson'], t['OptionsJson'], t['WeaponAmmunitionsJson'], t['Units']
    ok(A[JAV]['Name'] == 'Missile AT Javelin' and A[JAV]['TargetType'] == 36, 'Javelin round 44')
    (cm,) = [i for i, r in A.items() if r and r.get('Name') == 'PLA air CM-501GA']
    users = sorted({U[r['UnitId']]['Name'] for r in WA.values() if r and r['AmmunitionId'] == cm})
    ok(users == ['PLA Catalogue Z-21'] and A[cm]['TargetType'] == 38, ('CM-501GA users / target type', users, A[cm]['TargetType']))
    ok(O[OPT]['UIName'] == 'Multirole (8x CM-501GA, 14x FS-70A)' and O[OPT]['Cost'] == 160, ('Z-21 CM-501GA option', O[OPT]['UIName'], O[OPT]['Cost']))
    before = {k: A[cm].get(k) for k in COPY}
    g.put('AmmunitionsJson', cm, {k: A[JAV].get(k) for k in COPY})
    TU = t['TurretUnitsJson']
    ok(O[OPT]['Turret1Id'] == O[OPT]['Turret2Id'] == 2017901 and O[OPT]['Turret3Id'] == O[OPT]['Turret4Id'] == 2017194, 'CM-501GA option pylons')
    if not any(r and r['UnitId'] == Z21 and r['TurretId'] == EMPTY for r in TU.values()):
        tmpl = next(r for r in TU.values() if r and r['TurretId'] == EMPTY and r['UnitId'] == 1135)   # Recon Z-21's empty-turret mount
        with g.scope('plb'):g.add('TurretUnitsJson', tmpl, {'UnitId': Z21})
    g.put('OptionsJson', OPT, {'UIName': 'Long range anti-armor (8x CM-501GA)', 'Turret3Id': EMPTY, 'Turret4Id': EMPTY})
    ok(all(A[cm].get(k) == A[JAV].get(k) for k in COPY) and O[OPT]['UIName'] == 'Long range anti-armor (8x CM-501GA)' and O[OPT]['Turret3Id'] == O[OPT]['Turret4Id'] == EMPTY
       and any(r and r['UnitId'] == Z21 and r['TurretId'] == EMPTY for r in TU.values()), 'CM-501GA = Javelin profile, vehicles only, missiles only')
    rec['osama_cm501_javelin_1203'] = {'round': cm, 'before': before, 'after': {k: A[cm].get(k) for k in COPY}, 'option': O[OPT]['UIName']}
    print('CM-501GA javelin 1203', rec['osama_cm501_javelin_1203'])
