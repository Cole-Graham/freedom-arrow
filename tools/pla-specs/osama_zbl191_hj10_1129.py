"""ZBL-191 HJ-10 for the Medium CAB, and the ZSD-05 HJ-10 at 120 pts (Osama 29 Nov 2026 01:3x PST, thread 1572407822849810463 "China cosmetic
work": "add it to the game as a HJ-10 clone but on a ZBL-191 chasis." / "for Medium CAB" / "ZSD-05 HJ-10 should have been 120 points.... I guess
thats for next patch").
- New unit 'PLA ZBL-191 HJ-10' = copy of the Heavy CAB HJ-10 (936), the same method as the ZSD-05 HJ-10 (pla_light_brigade_zsd05hj10_1126.py):
  its launcher turrets, weapons, rounds, FNF / NLOS loadouts, abilities and sensor (same rows, so the cruise and laser_hold rules apply unchanged),
  and its card, moved to the Medium CAB (spec 21).
- ZBL-191 chassis (979): its default armour row 2010315 (HP 12; KE 80/60/30/20, HEAT 450/300/130/20) and its wheels 2010317 (50 / 100 km/h,
  amphibious, 20 km/h on water), linked, not copied (Lateralus: reuse rows); WaterDiveOffset and sound preset of the ZBL-191.
  The game body stays US_M6_Linebacker, the HJ-10's, because its turret points carry the HJ-10 launcher turrets.
- Model: work/zbl191-hj10-1129 (build.py, build_battle.py): the ZBL-191 without its 30 mm turret, the ZSD-05 HJ-10 launcher on the turret ring,
  launcher re-coloured to the ZBL-191 camo. Arsenal + 3 battle levels; models.json key = the unit Name.
- apply() runs in the plb scope (it adds rows). finish() runs after every later section that edits the HJ-10 (osama_tanks_1127: 120 pts, NLOS +60;
  osama_hj10_1127: 4 cards, NLOS label 1800 m): it gives the copy the HJ-10's final price, card count and loadout prices / names, then sets the
  ZSD-05 HJ-10 (6006) 140 -> 120, the HJ-10's price.
- Next patch only (next_patch.py): loads in 0.9.9 builds and later, never in a 0.9.8 build or RC.
- Not yet tested in a game."""
import os
import next_patch
HJ10, ZBL191, ZSDHJ, MEDIUM = 936, 979, 6006, 21
ZBL_ARMOR, ZBL_WHEELS = 2010315, 2010317
NAME, HUD = 'PLA ZBL-191 HJ-10', 'ZBL-191 HJ-10'
ICON = 'FA_PLA_VEH_ZBL191HJ10'
ICONS = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'mod', 'source', 'runtime-qa', 'icons')


def _rows(t):
    return lambda tab, **kw: sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])


def _opts(t, u):
    rows = _rows(t)
    return [o for m in rows('ModificationsJson', UnitId=u) for o in rows('OptionsJson', ModificationId=m['Id'])]


def apply(t, g, ok, rec, version):
    if not next_patch.on(version):
        rec['osama_zbl191_hj10_1129'] = {'skipped': version};return
    U, AR, MO = t['Units'], t['ArmorsJson'], t['MobilityJson'];rows = _rows(t)
    (card,) = rows('SpecializationAvailabilitiesJson', UnitId=HJ10)
    ok(U[HJ10]['Name'] == 'PLA HJ-10' and U[ZBL191]['Name'] == 'PLA ZBL-191' and card['SpecializationId'] == 18, 'HJ-10 in Heavy CAB; ZBL-191 row')
    ok(AR[ZBL_ARMOR]['IsDefault'] and ZBL_ARMOR in {r['ArmorId'] for r in rows('UnitArmorsJson', UnitId=ZBL191)}
       and [r['MobilityId'] for r in rows('UnitPropulsionsJson', UnitId=ZBL191)] == [ZBL_WHEELS] and MO[ZBL_WHEELS]['IsAmphibious'], 'ZBL-191 default armour + amphibious wheels')
    ok(len(rows('UnitArmorsJson', UnitId=HJ10)) == 1 and len(rows('UnitPropulsionsJson', UnitId=HJ10)) == 1, 'HJ-10: one armour, one mobility row')
    ok(not any(u and (NAME in (u.get('Name'), u.get('HUDName')) or u.get('HUDName') == HUD) for u in U.values()), 'name free')
    uid = g.add('Units', U[HJ10], {'Name': NAME, 'HUDName': HUD, 'Description': None, 'OriginalName': None, 'OriginalCost': 0,
                                   'AudioPreset': U[ZBL191]['AudioPreset'], 'WaterDiveOffset': U[ZBL191]['WaterDiveOffset']})
    for tab in ('UnitAbilitiesJson', 'SensorUnitsJson', 'TurretUnitsJson', 'WeaponAmmunitionsJson'):
        for r in rows(tab, UnitId=HJ10): g.add(tab, r, {'UnitId': uid})
        ok(len(rows(tab, UnitId=uid)) == len(rows(tab, UnitId=HJ10)), (HUD, tab, 'copied'))
    for m in rows('ModificationsJson', UnitId=HJ10):
        nm = g.add('ModificationsJson', m, {'UnitId': uid})
        for o in rows('OptionsJson', ModificationId=m['Id']): g.add('OptionsJson', o, {'ModificationId': nm})
    g.add('UnitArmorsJson', rows('UnitArmorsJson', UnitId=HJ10)[0], {'UnitId': uid, 'ArmorId': ZBL_ARMOR})
    g.add('UnitPropulsionsJson', rows('UnitPropulsionsJson', UnitId=HJ10)[0], {'UnitId': uid, 'MobilityId': ZBL_WHEELS})
    nc = g.add('SpecializationAvailabilitiesJson', card, {'UnitId': uid, 'SpecializationId': MEDIUM})
    key = lambda u: [(o['UIName'], o.get('Cost', 0), o['Turret0Id']) for o in _opts(t, u)]
    ok(key(uid) == key(HJ10) and len(key(uid)) == 2, ('loadouts copied', key(uid)))
    rec['osama_zbl191_hj10_1129'] = {'unit': uid, 'card': nc}


def finish(t, g, ok, rec, version):
    if not next_patch.on(version):
        return
    U, SA, AR, MO = t['Units'], t['SpecializationAvailabilitiesJson'], t['ArmorsJson'], t['MobilityJson'];rows = _rows(t)
    r = rec['osama_zbl191_hj10_1129'];uid, nc = r['unit'], r['card']
    (card,) = rows('SpecializationAvailabilitiesJson', UnitId=HJ10)
    # its own white icon, from its own model: eight wheels, not the tracked HJ-10 (Osama 29 Dec 2026 21:14: "unit card should reflect the new unit")
    ok(all(os.path.isfile(os.path.join(ICONS, ICON + e)) for e in ('.png', '_OUTLINE.png')), (ICON, 'in runtime-qa/icons'))
    g.put('Units', uid, {'Cost': U[HJ10]['Cost'], 'ThumbnailFileName': ICON})
    g.put('SpecializationAvailabilitiesJson', nc, {'MaxAvailabilityXp0': card['MaxAvailabilityXp0']})
    mine, theirs = _opts(t, uid), _opts(t, HJ10)
    ok(len(mine) == len(theirs) == 2 and [o['Turret0Id'] for o in mine] == [o['Turret0Id'] for o in theirs], 'loadout rows line up with the HJ-10')
    for a, b in zip(mine, theirs): g.put('OptionsJson', a['Id'], {'UIName': b['UIName'], 'Cost': b.get('Cost', 0)})
    ok(U[ZSDHJ]['HUDName'] == 'ZSD-05 HJ-10' and U[ZSDHJ]['Cost'] == 140 and U[HJ10]['Cost'] == 120, ('ZSD-05 HJ-10 140, HJ-10 120', U[ZSDHJ]['Cost'], U[HJ10]['Cost']))
    g.put('Units', ZSDHJ, {'Cost': U[HJ10]['Cost']})
    same = lambda tab, f: sorted(x[f] for x in rows(tab, UnitId=uid)) == sorted(x[f] for x in rows(tab, UnitId=HJ10))
    ok(same('TurretUnitsJson', 'TurretId') and same('WeaponAmmunitionsJson', 'AmmunitionId') and same('UnitAbilitiesJson', 'AbilityId')
       and same('SensorUnitsJson', 'SensorId'), 'turrets, rounds, abilities and sensor = the HJ-10\'s')
    ok(SA[nc]['SpecializationId'] == MEDIUM and SA[card['Id']]['SpecializationId'] == 18 and U[uid]['ModelFileName'] == U[HJ10]['ModelFileName'], 'Medium CAB card; Heavy CAB HJ-10 kept; HJ-10 body')
    out = {'unit': uid, 'card': nc, 'cards': SA[nc]['MaxAvailabilityXp0'], 'cost': U[uid]['Cost'], 'body': U[uid]['ModelFileName'],
           'loadouts': [(o['UIName'], o.get('Cost', 0)) for o in _opts(t, uid)],
           'armour': {k: AR[ZBL_ARMOR][k] for k in ('MaxHealthPoints', 'KinArmorFront', 'KinArmorSides', 'KinArmorRear', 'KinArmorTop', 'HeatArmorFront', 'HeatArmorSides')},
           'wheels': {k: MO[ZBL_WHEELS][k] for k in ('MaxCrossCountrySpeed', 'MaxSpeedRoad', 'MaxSpeedWater', 'IsAmphibious', 'TurnRate')},
           'zsd05_hj10_cost': [140, U[ZSDHJ]['Cost']]}
    rec['osama_zbl191_hj10_1129'] = out
    print('ZBL-191 HJ-10 1129', out)
