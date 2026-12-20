"""TEST Object 195 (T-95), Russia, dev builds only (Osama 19 Dec 2026 00:0x PST, thread 1567745029781454889: "use the stats from the Dec 4
proposal and keep this unit in the dev build and only push to live with explicit clear instructions from me or Lat"). Model: the TurboSquid
T-95 bought 18 Dec, work/object195-model-1218 (Armory 86k, battle 45k/20k/7.5k, turret on turret_0), staged by model-rework-096/stage.py.

The 4 Dec proposal (balancing cheat sheet 1YzO1xrU..., Shots to kill U9:W32, thread 1573561286803980289): 14 HP, front 750 kinetic / 900 HEAT
(weaker HEAT than the class standard 1,075), 152 mm 2A83 APFSDS 14 damage, 575 penetration close / 525 at range, 10 s reload, 30 mm autocannon.
Everything the proposal does not name is the T-14 Armata's (unit 13): mobility, sensors, ability, sides/rear/top armour, aim time, the HE round
(relabelled 152 mm), round counts.
Osama 20 Dec 2026 02:1x PST (same thread, after seeing it in his game): "it should not have a GLATGM" and "its HE shell should do 14 damage":
no Sokol-V row (the T-14's 3 missiles are dropped, AP and HE counts unchanged), 152 mm HE Damage 14 (the T-14's 125 mm HE has 10.5 in FA; 13 in vanilla). Price: the proposal said only "above the T-14 (360)"; 380 is a placeholder for
Osama to set. One fixed loadout (no T-14 weapon or armour options). Turrets: copies of the T-14 main turret (2A83 + PKT coax) and cupola
(2A42 30 mm instead of the Kord). Dev only by the list tools/pla-specs/dev-only-units.json (Lateralus 20 Dec 2026: "Forget putting 'TEST' in the
names of units, we will just maintain a list of units that are dev only"): lateralus/release_content_1128.py removes the card from releases and RCs
and package.py leaves its model out of release/RC model builds. The card reads "Object 195"; the internal Name keeps its old form because the
native set's address is made from it. Spec: Guard Tank Brigade (8), 2 cards like the T-14. Runs in g.scope('uk')."""
NAME = 'TEST RU Object 195'
HUD = 'Object 195'
PARENT, SPEC, CARDS, COST = 13, 8, 2, 380
T14_TURRET, T14_CUPOLA = 11, 208
GUN, PKT, KORD, AC30 = 78, 7, 97, 306
AP, HE, HEAT, SOKOL = 48, 49, 244, 2000161
AC30_AP, AC30_HE = 209, 210


def apply(t, g, ok, rec):
    U, W, A, T, AR = t['Units'], t['WeaponsJson'], t['AmmunitionsJson'], t['TurretsJson'], t['ArmorsJson']

    def rows(tab, **kw):
        return sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])

    ok(U[PARENT]['HUDName'] == 'T-14 Armata' and U[PARENT]['CountryId'] == 1, 'parent T-14 Armata')
    ok(not any(u and NAME in (u.get('Name'), u.get('HUDName')) for u in U.values()), NAME + ' name free')
    ok(W[GUN]['Name'] == 'MainGun 125 T14 2A82' and W[AC30]['Name'] == 'Autocannon 30 2A42 T3' and W[PKT]['HUDName'] == 'PKT', 'source weapons')
    ok(A[AP]['HUDName'] == '125mm AP Vakuum' and A[HE]['HUDName'] == '125mm HE Telnik' and A[SOKOL]['HUDName'] == 'Sokol-V', 'source rounds')
    ok([(r['WeaponId'], r['Order']) for r in rows('TurretWeaponsJson', TurretId=T14_TURRET)] == [(GUN, 0), (PKT, 0)], 'T-14 main turret weapons')
    ok([r['WeaponId'] for r in rows('TurretWeaponsJson', TurretId=T14_CUPOLA)] == [KORD], 'T-14 cupola = Kord')
    ok(t['SpecializationsJson'][SPEC]['Name'] == 'Guard Tank Brigade', 'spec 8 Guard Tank Brigade')

    # Unit row: the T-14 with its own name and price (Cost = card price, OriginalCost 0 as vanilla).
    d = dict(U[PARENT]); d.pop('Id')
    d.update({'Name': NAME, 'HUDName': HUD, 'Cost': COST, 'OriginalCost': 0, 'Description': None, 'OriginalName': None, 'DisplayInArmory': True})
    uid = g.add('Units', d)
    # Armour: the T-14 base row with the proposal's front values.
    base = next(t['ArmorsJson'][r['ArmorId']] for r in rows('UnitArmorsJson', UnitId=PARENT) if t['ArmorsJson'][r['ArmorId']].get('IsDefault'))
    arm = g.add('ArmorsJson', base, {'Name': 'Armor Object 195', 'MaxHealthPoints': 14, 'KinArmorFront': 750, 'HeatArmorFront': 900})
    g.add('UnitArmorsJson', rows('UnitArmorsJson', UnitId=PARENT)[0], {'UnitId': uid, 'ArmorId': arm})
    for tab in ('UnitPropulsionsJson', 'SensorUnitsJson', 'UnitAbilitiesJson'):
        for r in rows(tab, UnitId=PARENT): g.add(tab, r, {'UnitId': uid})
    # 152 mm gun: the 2A82 with a 10 s reload; APFSDS 14 damage, 575 / 525; HE 14 damage (Osama 20 Dec), its other values the T-14's.
    gun = g.add('WeaponsJson', W[GUN], {'Name': 'MainGun 152 Object195 2A83', 'HUDName': '2A83 152mm', 'MagazineReloadTimeMin': 10.0, 'MagazineReloadTimeMax': 10.0})
    ap = g.add('AmmunitionsJson', A[AP], {'Name': 'Round 152 2A83 AP Object195', 'HUDName': '152mm APFSDS', 'Damage': 14.0,
                                         'PenetrationAtMinRange': 575.0, 'PenetrationAtGroundRange': 525.0})
    he = g.add('AmmunitionsJson', A[HE], {'Name': 'Round 152 2A83 HE Object195', 'HUDName': '152mm HE', 'Damage': 14.0})
    # Turrets: main (2A83 + PKT coax), cupola under it (2A42 30 mm).
    tur = g.add('TurretsJson', T[T14_TURRET], {'Name': 'MainTurret Object195', 'IsDefault': True})
    cup = g.add('TurretsJson', T[T14_CUPOLA], {'Name': 'CupolaTurret Object195 2A42', 'ParentTurretId': tur})
    for r in rows('TurretWeaponsJson', TurretId=T14_TURRET):
        g.add('TurretWeaponsJson', r, {'TurretId': tur, 'WeaponId': gun if r['WeaponId'] == GUN else r['WeaponId']})
    g.add('TurretWeaponsJson', rows('TurretWeaponsJson', TurretId=T14_CUPOLA)[0], {'TurretId': cup, 'WeaponId': AC30})
    tu = rows('TurretUnitsJson', UnitId=PARENT)[0]
    for x in (tur, cup): g.add('TurretUnitsJson', tu, {'UnitId': uid, 'TurretId': x})
    # Rounds: the T-14's base loadout (weapon 78 rows + PKT), the Kord's place taken by the T-15's 2A42 rows (40 AP / 85 HE).
    src = {r['AmmunitionId']: r for r in rows('WeaponAmmunitionsJson', UnitId=PARENT) if r['WeaponId'] == GUN}
    for am, new in ((AP, ap), (HE, he)):   # no gun-launched missile (Osama 20 Dec)
        g.add('WeaponAmmunitionsJson', src[am], {'UnitId': uid, 'WeaponId': gun, 'AmmunitionId': new})
    for r in rows('WeaponAmmunitionsJson', UnitId=PARENT, WeaponId=PKT): g.add('WeaponAmmunitionsJson', r, {'UnitId': uid})
    for r in rows('WeaponAmmunitionsJson', UnitId=255, WeaponId=AC30): g.add('WeaponAmmunitionsJson', r, {'UnitId': uid})
    tpl = rows('SpecializationAvailabilitiesJson', UnitId=PARENT, SpecializationId=SPEC)[0]
    g.add('SpecializationAvailabilitiesJson', tpl, {'UnitId': uid, 'MaxAvailabilityXp0': CARDS})

    wa = rows('WeaponAmmunitionsJson', UnitId=uid)
    ok(sorted((r['WeaponId'], r['AmmunitionId']) for r in wa) == sorted([(gun, ap), (gun, he), (PKT, 9), (AC30, AC30_AP), (AC30, AC30_HE)]), ('rounds', wa))
    ok(A[he]['Damage'] == 14.0 and not any(A[r['AmmunitionId']].get('HUDName') == 'Sokol-V' for r in wa), 'HE 14 damage, no gun-launched missile')
    ok(A[ap]['Damage'] == 14.0 and A[ap]['PenetrationAtMinRange'] == 575.0 and A[ap]['PenetrationAtGroundRange'] == 525.0, 'APFSDS 14 / 575 / 525')
    ok(W[gun]['MagazineReloadTimeMin'] == W[gun]['MagazineReloadTimeMax'] == 10.0, 'reload 10 s')
    ok(AR[arm]['KinArmorFront'] == 750 and AR[arm]['HeatArmorFront'] == 900 and AR[arm]['MaxHealthPoints'] == 14, 'front 750 / 900, 14 HP')
    ok(not rows('ModificationsJson', UnitId=uid), 'one fixed loadout')
    rec['osama_object195_1219'] = {'unit': uid, 'hud': HUD, 'spec': SPEC, 'cards': CARDS, 'cost': COST, 'gun': gun, 'ap': ap, 'he': he,
                                   'armor': arm, 'turrets': [tur, cup]}
    print('OBJECT 195', rec['osama_object195_1219'])
