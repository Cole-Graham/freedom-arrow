"""PHZ-11 for the Heavy CAB (Osama 29 Nov 2026 01:4x PST, thread 1572407822849810463 "China cosmetic work": "I added 4 new models, look at the
download folders and add the units to china for the next patch (9.9 dev builds)"; model = 703075.zip, CG模型网 PHZ-11, a 122 mm tracked MLRS).
- New unit 'PLA PHZ-11' = copy of the PHL-11 (922, 122 mm, 100 pts; out of play since 23 Nov, no card): its launcher turrets, weapons, rockets,
  loadouts, abilities and sensor (same rows), and its BM-21 Grad game body (turret points carry the launcher).
- Tracked chassis of the PLZ-07B (931, Heavy CAB family): its default armour row 2009533 (HP 14) and its tracks 2009535 (50 / 65 km/h), linked,
  not copied (Lateralus: reuse rows); PLZ-07B sound preset.
- Card: a copy of the PLZ-05's Heavy CAB card (2008169, spec 18, 3 cards), so it sits with the Heavy CAB artillery. Shown in the Armory.
- Model: work/china-new4-1129 (to_glb.py, build.sh; Arsenal 274k, battle 49.5k / 27.25k / 12.4k = vanilla MLRS role median); models.json key =
  the unit Name.
- Next patch only (next_patch.py): 0.9.9 builds and later. Not yet tested in a game."""
import next_patch
PHL11, PLZ07B, PLZ05, HEAVY = 922, 931, 907, 18
ARMOR, TRACKS = 2009533, 2009535
NAME, HUD = 'PLA PHZ-11', 'PHZ-11'


def _rows(t):
    return lambda tab, **kw: sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])


def apply(t, g, ok, rec, version):
    if not next_patch.on(version):
        rec['osama_phz11_1129'] = {'skipped': version};return
    U, AR, MO = t['Units'], t['ArmorsJson'], t['MobilityJson'];rows = _rows(t)
    ok(U[PHL11]['Name'] == 'PLA PHL-11' and U[PLZ07B]['Name'] == 'PLA PLZ-07B' and U[PLZ05]['Name'] == 'PLA PLZ-05', 'PHL-11, PLZ-07B, PLZ-05 rows')
    ok(AR[ARMOR]['IsDefault'] and [r['ArmorId'] for r in rows('UnitArmorsJson', UnitId=PLZ07B)] == [ARMOR]
       and [r['MobilityId'] for r in rows('UnitPropulsionsJson', UnitId=PLZ07B)] == [TRACKS], 'PLZ-07B armour + tracks')
    ok(len(rows('UnitArmorsJson', UnitId=PHL11)) == 1 and len(rows('UnitPropulsionsJson', UnitId=PHL11)) == 1, 'PHL-11: one armour, one mobility row')
    ok(not any(u and (u.get('Name') == NAME or u.get('HUDName') == HUD) for u in U.values()), 'name free')
    (card,) = rows('SpecializationAvailabilitiesJson', UnitId=PLZ05)
    ok(card['SpecializationId'] == HEAVY and not rows('TransportAvailabilitiesJson', SpecializationAvailabilityId=card['Id']), 'PLZ-05 Heavy CAB card, no transports')
    uid = g.add('Units', U[PHL11], {'Name': NAME, 'HUDName': HUD, 'Description': None, 'OriginalName': None, 'OriginalCost': 0,
                                    'AudioPreset': U[PLZ07B]['AudioPreset'], 'WaterDiveOffset': U[PLZ07B]['WaterDiveOffset'],
                                    'DisplayInArmory': U[PLZ05].get('DisplayInArmory', True)})
    for tab in ('UnitAbilitiesJson', 'SensorUnitsJson', 'TurretUnitsJson', 'WeaponAmmunitionsJson'):
        for r in rows(tab, UnitId=PHL11): g.add(tab, r, {'UnitId': uid})
        ok(len(rows(tab, UnitId=uid)) == len(rows(tab, UnitId=PHL11)), (HUD, tab, 'copied'))
    for m in rows('ModificationsJson', UnitId=PHL11):
        nm = g.add('ModificationsJson', m, {'UnitId': uid})
        for o in rows('OptionsJson', ModificationId=m['Id']): g.add('OptionsJson', o, {'ModificationId': nm})
    g.add('UnitArmorsJson', rows('UnitArmorsJson', UnitId=PHL11)[0], {'UnitId': uid, 'ArmorId': ARMOR})
    g.add('UnitPropulsionsJson', rows('UnitPropulsionsJson', UnitId=PHL11)[0], {'UnitId': uid, 'MobilityId': TRACKS})
    nc = g.add('SpecializationAvailabilitiesJson', card, {'UnitId': uid})
    W, A = t['WeaponsJson'], t['AmmunitionsJson']
    wa = [(W[r['WeaponId']].get('Name') if r.get('WeaponId') in W else r.get('WeaponId'), A[r['AmmunitionId']].get('Name'), r.get('Quantity')) for r in rows('WeaponAmmunitionsJson', UnitId=uid)]
    rec['osama_phz11_1129'] = {'unit': uid, 'card': nc, 'cards': t['SpecializationAvailabilitiesJson'][nc]['MaxAvailabilityXp0'], 'cost': U[uid]['Cost'],
        'body': U[uid]['ModelFileName'], 'weapons': wa, 'loadouts': [o['UIName'] for m in rows('ModificationsJson', UnitId=uid) for o in rows('OptionsJson', ModificationId=m['Id'])],
        'armour': {k: AR[ARMOR][k] for k in ('MaxHealthPoints', 'KinArmorFront', 'KinArmorSides', 'KinArmorRear', 'KinArmorTop')},
        'tracks': {k: MO[TRACKS][k] for k in ('MaxCrossCountrySpeed', 'MaxSpeedRoad', 'IsAmphibious')}, 'display': U[uid].get('DisplayInArmory')}
    print('PHZ-11 1129', rec['osama_phz11_1129'])
