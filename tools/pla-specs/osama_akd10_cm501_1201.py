"""AKD-10 = AGM-114L Longbow stats, CM-501GA = LMUR stats, Z-21 Multirole 8x CM-501GA +160 (Osama 1 Dec 2026 23:1x PST, thread
1572407822849810463 "China cosmetic work": "AKD-10 should be a stat clone of the Longbow AGM-114L Hellfire", "CM-501GA should be a LMUR clone,
Multirole CM-501GA loadout to +160 but 8 CM-501GA. Its firerate got fucked I don't know why.").
Why the fire rate was off: the CM-501GA and AKD-10 launchers carried long pauses between shots (TimeBetweenBursts 12-16 / 24-32 s) where the
LMUR and the Longbow Hellfire have 1.5-2 s.
- Every launcher row named '... AKD-10 ...' gets the firing fields of the AH-64D Longbow's 'ATGM Hellfire F&F x4' (647); the round 'PLA air
  AKD-10' gets every stat of 'Missile AT Hellfire Longbow' (13, AGM-114L: radar fire-and-forget, no laser). Names, HUD names and icons stay.
- Every launcher row named '... CM-501GA ...' gets every stat of 'ATGM LMUR x2' (603); the round 'PLA air CM-501GA' gets every stat of
  'Missile AT LMUR HE' (449). Names, HUD names and icons stay.
- PLA Catalogue Z-21 'Multirole' package (option 24645): 2 CM-501GA per pylon -> 4 (8 in all), +115 -> +160.
Runs after every other data module. Not yet tested in a game."""
KEEP = ('Id', 'Name', 'HUDName', 'HUDIcon')
FIRE = ('MultiTargetTracking', 'IsHighAltDirectWeapon', 'IsLowAltDirectWeapon', 'TimeBetweenBurstsMin', 'TimeBetweenBurstsMax',
        'ShotsPerBurstMax', 'ShotsPerBurstMin', 'TimeBetweenShotsInBurst')
LONGBOW_W, LONGBOW_A, LMUR_W, LMUR_A = 647, 13, 603, 449
Z21, MULTI, CM501_W = 1104, 24645, 2017902


def apply(t, g, ok, rec):
    W, A, O, WA, U = t['WeaponsJson'], t['AmmunitionsJson'], t['OptionsJson'], t['WeaponAmmunitionsJson'], t['Units']
    ok(W[LONGBOW_W]['Name'] == 'ATGM Hellfire F&F x4' and A[LONGBOW_A]['Name'] == 'Missile AT Hellfire Longbow', 'Longbow launcher + AGM-114L')
    ok(W[LMUR_W]['Name'] == 'ATGM LMUR x2' and A[LMUR_A]['Name'] == 'Missile AT LMUR HE', 'LMUR launcher + round')
    akd_w = sorted(i for i, r in W.items() if r and 'AKD-10' in (r.get('Name') or ''))
    cm_w = sorted(i for i, r in W.items() if r and 'CM-501GA' in (r.get('Name') or ''))
    akd_a = [i for i, r in A.items() if r and r.get('Name') == 'PLA air AKD-10']
    cm_a = [i for i, r in A.items() if r and r.get('Name') == 'PLA air CM-501GA']
    ok(len(akd_w) >= 8 and len(cm_w) == 3 and len(akd_a) == 1 and len(cm_a) == 1, ('AKD-10 / CM-501GA rows', akd_w, cm_w, akd_a, cm_a))
    before = {i: {k: W[i].get(k) for k in FIRE} for i in akd_w + cm_w}
    for i in akd_w: g.put('WeaponsJson', i, {k: W[LONGBOW_W][k] for k in FIRE})
    for i in cm_w: g.put('WeaponsJson', i, {k: v for k, v in W[LMUR_W].items() if k not in KEEP})
    g.put('AmmunitionsJson', akd_a[0], {k: v for k, v in A[LONGBOW_A].items() if k not in KEEP})
    g.put('AmmunitionsJson', cm_a[0], {k: v for k, v in A[LMUR_A].items() if k not in KEEP})
    same = lambda a, b: all(a.get(k) == b.get(k) for k in set(a) | set(b) if k not in KEEP)
    ok(same(A[akd_a[0]], A[LONGBOW_A]) and same(A[cm_a[0]], A[LMUR_A]) and all(same(W[i], W[LMUR_W]) for i in cm_w)
       and all(all(W[i][k] == W[LONGBOW_W][k] for k in FIRE) for i in akd_w), 'clones match')
    # Z-21 Multirole: 8 CM-501GA, +160
    o = O[MULTI]
    ok(o['UIName'] == 'Multirole (4x CM-501GA, 14x FS-70A)' and o['Cost'] == 115, ('Z-21 Multirole option', o['UIName'], o['Cost']))
    wa = [r for r in WA.values() if r and r['UnitId'] == Z21 and r['WeaponId'] == CM501_W]
    ok(len(wa) == 1 and wa[0]['Quantity'] == 2 and sum(1 for i in range(21) if t['TurretWeaponsJson'] and o.get(f'Turret{i}Id') == 2017901) == 2,
       ('Z-21 CM-501GA: 2 pylons x 2', wa))
    g.put('WeaponAmmunitionsJson', wa[0]['Id'], {'Quantity': 4})
    g.put('OptionsJson', MULTI, {'UIName': 'Multirole (8x CM-501GA, 14x FS-70A)', 'Cost': 160})
    rec['osama_akd10_cm501_1201'] = {'akd10_launchers': akd_w, 'cm501_launchers': cm_w, 'fire_before': before,
                                     'z21_multirole': {'qty_per_pylon': 4, 'cost': 160}}
    print('AKD-10/CM-501GA 1201', {i: before[i]['TimeBetweenBurstsMin'] for i in before}, '-> 1.5')
