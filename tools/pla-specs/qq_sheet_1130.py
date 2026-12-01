"""QQ bug sheet, 30 Nov 2026 (Osama 13:5x PST, thread 1573561286803980289: "can you go through the QQ bug list and address all the new ones").
- FA-120 / FA-142: helicopter and drone loadouts that mount the AKD-10 (Z-10, Z-10K, Z-19, Z-20, Z-21, Wing Loong) were still called "HJ-10" in the
  loadout name. Every option whose turrets carry the AKD-10 and whose UIName says HJ-10 now says AKD-10. Ground HJ-10 options (HJ-10 FNF / NLOS) keep
  their names: they mount the HJ-10.
- FA-138: PHL-16 salvo size (MagazineSize 12) did not match its ready rounds (10 BRE3 / 8 BRE6-BRE8). Magazine = rounds carried, both PHL-16-only rows.
  Osama 30 Nov 23:1x (thread 1567745029781454889): "PHL-16 BRE3 should be 12 rounds" - so BRE3 is fixed the other way: rounds 10 -> 12, salvo stays 12
  (2 pods x 6). BRE6/BRE8 370 mm keeps salvo 8 = its 8 rounds."""
PHL16 = {2017445: 12, 2017450: 8}   # weapon: rounds = salvo


def apply(t, g, ok, rec):
    W, O, TW = t['WeaponsJson'], t['OptionsJson'], t['TurretWeaponsJson']
    by_turret = {}
    for r in TW.values():
        if r: by_turret.setdefault(r['TurretId'], []).append(W[r['WeaponId']]['HUDName'])
    renamed = []
    for o in O.values():
        if not o or 'HJ-10' not in str(o.get('UIName')): continue
        mounts = {n for i in range(21) for n in by_turret.get(o.get(f'Turret{i}Id'), [])}
        if 'AKD-10' in mounts and not any(n.startswith('HJ-10') for n in mounts):
            g.put('OptionsJson', o['Id'], {'UIName': o['UIName'].replace('HJ-10', 'AKD-10')}); renamed.append(o['Id'])
    ok(len(renamed) >= 20, ('AKD-10 loadout names', len(renamed)))
    for w, n in PHL16.items():
        users = {r['UnitId'] for r in t['WeaponAmmunitionsJson'].values() if r and r['WeaponId'] == w}
        (wa,) = [r for r in t['WeaponAmmunitionsJson'].values() if r and r['WeaponId'] == w]
        ok(len(users) == 1 and wa['Quantity'] in (10, 8) and W[w]['MagazineSize'] == 12, ('PHL-16 row', w, users, wa['Quantity']))
        if wa['Quantity'] != n: g.put('WeaponAmmunitionsJson', wa['Id'], {'Quantity': n})
        if W[w]['MagazineSize'] != n: g.put('WeaponsJson', w, {'MagazineSize': n})
    rec['qq_sheet_1130'] = {'akd10_option_names': renamed, 'phl16_magazine': PHL16}
    print('QQ SHEET 1130', len(renamed), 'AKD-10 names; PHL-16 magazines', PHL16)
