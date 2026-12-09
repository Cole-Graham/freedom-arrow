"""CM-34 AACV card in the Support tab (Tim Gery 5 Dec 2026, #roc). 10:4x: "Add one CM34 AACV to the Support category within the ROC
specialization." 10:5x, the spec: "Crew: 4 / Price: 100 / "Full Load" upgrade option removed / Retains the original 2x T74 machine guns /
Main armament changed to MK44-ABM / 70 rounds of AP ammunition / 140 rounds of HE ammunition / 210 rounds of MK310 PABM ammunition (uses HE
ammunition stats) / Range against helicopters: 1,400m / Target types: Infantry, vehicles, and helicopters (high priority) / Cannot be selected
as a transport vehicle in the Infantry or Recon slots".
'ROC CM-34 AACV' starts as a copy of the transport-only CM-34 (armour, mobility, sensors, abilities, Add-on Armor option, model), with its own
ROC spec row (4 cards, Tim 11:2x; first 1) and CategoryType 3 = the Support tab. Then:
- Crew 4 = InfantrySlots 4 (9 Dec: 7, see SEATS) (as the CM-21 "crew capacity" request); no squad lists it as a transport (no TransportAvailabilities row).
- Cost 100. No weapon slot: the Full Load option is gone and the AACV mounts one turret of its own.
- Turret: a copy of the CM-34 Dragoon turret (' [shared mount]', SharedMount.cs) with the two T74 rows and the MK44-ABM in place of the
  Bushmaster II. MK44-ABM = a copy of the Bushmaster II weapon row (same fire rate, aim, magazine).
- Rounds (card = Quantity x HUDMultiplier 2): vanilla 30x173mm API 140 and MK310 PABM 280 (Tim 21:2x; first 70 / 210); no HEI-T (Tim 21:3x; first 140) = a copy of the HEI-T
  (same AoE, airburst, TargetType 47 = ground, infantry, vehicle, helicopter, ship) with LowAltRange 800 (1,600 m on the card, Tim 11:1x; first 1,400 m; HEI-T 500
  = 1,000 m) and Damage 3.523 = 4/s on the card (Tim 11:2x; first 3.5/s). "High priority" on helicopters has no table field (docs/engine/target-and-ammo-selection.md: no per-type weight in the score),
  so it is not done here.
- Card order (Tim 5 Dec 18:5x: "Swap the positions of the weapons on the CM34 AACV (top and bottom)", MK44-ABM on top): the Armory card
  (UnitInfoCard.SetUnitWeaponList, RVA 0x5DAC20 in 27085931) sorts the unit's weapons by InfantryWeaponOrder (0 on vehicles) then weapon Id
  (<SetUnitWeaponList>b__137_8), then groups them by first round. The ROC T74 row is older than the MK44-ABM, so it listed first. The AACV gets
  its own T74 weapon row, added after the MK44-ABM (same stats, same rounds). The turret rows, their Order and the muzzle points do not change.
- Optics (Tim 5 Dec 18:5x: "the detection range for the CM34 AACV has been adjusted to 3,200m for both helicopters and low-altitude targets"):
  the AACV gets its own sensor row, a copy of the CM-34's with OpticsLowAltitude 1600 raw (card metres = raw x 2). Helicopter optics follow
  the low-altitude value (HeliRange.cs: a sensor not in helicopter-range.json 'sensors' keeps the low value). Ground and high-altitude optics
  stay the CM-34's; Proposal W (optics_w_1128, after roc_hook) moves the copied ground tier as it moves the CM-34's.
  Tim 18:5x also: Supply Light stays (it was not active until 21:2x: see SUPPLY below); paint = the CM-34's Dust / Mosaic sets (tools/roc/models/pipeline/stage_roc.py PAINT).
The CM-34 itself is unchanged (transport-only, no deck card). Runs inside g.scope('roc') after the CM-33 / CM-34 Armory script."""
SRC, NAME, HUD = 'ROC CM-34', 'ROC CM-34 AACV', 'CM-34 AACV'
TEMPLATE = 'ROC CM-11'   # a ROC vehicle card: its spec row is the template (spec, XP columns)
SUPPORT, SEATS, COST = 3, 7, 70   # Tim Gery 5 Dec 11:0x (#roc): "The price of the CM34 AACV has been changed to 70." (was 100)
# SEATS: Tim Gery 9 Dec 05:4x (#roc): "Adjust the maximum passenger capacity of the CM34 AACV to 7." InfantrySlots 4 -> 7 (was the crew-4 spec).
GUN, NEW_GUN, MG = 'Bushmaster II', 'MK44-ABM', 'T74'
AP, HE, PABM = '30x173mm API', '30x173mm HEI-T', '30x173mm PABM'   # Tim Gery 5 Dec 11:0x (#roc): 'MK310 PABM renamed to 30x173mm PABM'
CARD_ROUNDS = {AP: 140, PABM: 280}   # Tim Gery 5 Dec 21:2x (#roc): '140 rounds of AP ammunition / 280 rounds of PABM ammunition' (was 70 / 210);
# 21:3x: 'Cancellation of HEI-T Ammunition for the CM34 AACV' (was 140). The PABM row is still a copy of the HEI-T round; the CM-34 keeps its HEI-T.
PABM_LOW_ALT = 800.0     # raw; the card shows 2x = 1,600 m (Tim Gery 5 Dec 11:1x #roc: 'range of the 30x173mm PABM against helicopters to 1,600 m'; was 1,400)
HELI = 8                 # TargetType bit: helicopter
# Tim Gery 5 Dec 11:1x (#roc): "Increase the damage of the 30x173mm PABM without altering the autocannon's rate of fire, raising its damage per
# second to 3.5/s." Card DPS = Damage x shots/s (tools/pla-specs/lynx_spaag_dps_1124.py rof; the MK44-ABM is not a spaag-weapons.json gun, so the
# magazine reload counts, 0 s here). Only the PABM round's Damage changes; the weapon row and the HEI-T keep theirs.
PABM_DPS = 4.2
# Tim Gery's dev.28 card (5 Dec 23:1x, #roc screenshot) showed the PABM at 3.75/s with Damage 3.699, not the 4.2/s that _m.rof (1.135 shots/s,
# the FA.spm / DPM formula) gave. So the Armory card uses about 1.0138 shots/s for this gun; the native formula is not yet traced. The damage is set
# from that card reading: 4.2 / (3.75 / 3.699) = 4.143. Measured on one card, accurate to the card's 2 decimals (4.19-4.21).
CARD_SPS = 3.75 / 3.699   # Tim 11:1x 3.5/s, 11:2x 4/s, then 21:2x: 'Increase the damage per second (DPS) of the 30x173mm PABM to 4.2/s without raising the rate of fire'
CARDS = 4        # Tim Gery 5 Dec 11:2x (#roc): 'the number of cards for the CM34 AACV is adjusted to 4' (was 1)
# Tim Gery 5 Dec 19:3x (#roc): "The blast radius of the 30x173mm PABM has been changed to 10m": card metres = raw x 2
# (docs/engine/damage-falloff.md), so HealthAOERadius 2 (4 m, the HEI-T's) -> 5; StressAOERadius with it (the HEI-T has both at 2).
# Tim Gery 5 Dec 23:1x (#roc): "the blast radius of the 30x173mm PABM has been adjusted to 12m": stored 5 -> 6 (StressAOERadius with it).
# Tim Gery 9 Dec 11:1x (#roc): "Reduce the blast radius of the CM34 AACV's PABM to 8m. I would like to give the PABM a 3m proximity fuze."
# Card metres = raw x 2: blast stored 6 -> 4 (StressAOERadius with it); RadioFuseDistance 2 (4 m, copied from the HEI-T) -> 1.5, the same card scale.
# Fuse-hit damage = Damage x (1 - 1.5 / 4) = 62.5% (ShellHitSystem, docs/engine/damage-falloff.md). Read from game code; not proven in a game.
PABM_AOE = 4.0
PABM_FUSE = 1.5
LOW_OPTICS = 1600.0   # raw; card 3,200 m against helicopters and low-altitude targets (Tim Gery 5 Dec 18:5x #roc)
# Tim Gery 5 Dec 21:2x (#roc): "grant the CM34 AACV the ability to resupply infantry, similar to the CM34". The CM-34's Supply Light (ability 109)
# is not active from its UnitAbilities link: it comes from Ability3Id on its weapon-slot options (Type 3), which the AACV drops. The battle and the card
# read ActiveAbilities = default ability + the first chosen option ability per slot (memory option-ability-slots). So every AACV option gets
# Ability3Id = the CM-34's Supply Light row; slot 3 is free on those options.
SUPPLY = 'Supply Light'
LINKS = ('UnitArmorsJson', 'UnitPropulsionsJson', 'UnitAbilitiesJson', 'SensorUnitsJson')


def apply(t, g, ok, rec):
    U, TA, T, W, A = t['Units'], t['TransportAvailabilitiesJson'], t['TurretsJson'], t['WeaponsJson'], t['AmmunitionsJson']

    def rows(tab, **kw):
        return sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])

    uid_ = {u['Name']: i for i, u in U.items() if u and u.get('Name') in (SRC, NAME, TEMPLATE)}
    src = uid_[SRC]
    links = lambda u: sorted(r['SpecializationAvailabilityId'] for r in TA.values() if r and r['UnitId'] == u)
    src_links = links(src)
    ok(NAME not in uid_ and not rows('SpecializationAvailabilitiesJson', UnitId=src) and src_links and U[src]['CategoryType'] == 2
       and not U[src]['IsUnitModification'] and not U[src]['OriginalCost'], ('CM-34 transport-only before the AACV copy, name free', U[src]['CategoryType']))
    (tsa,) = rows('SpecializationAvailabilitiesJson', UnitId=uid_[TEMPLATE])

    # the CM-34's default turret: Bushmaster II + two T74
    top = [r for r in rows('TurretUnitsJson', UnitId=src) if T[r['TurretId']].get('ParentTurretId') is None and T[r['TurretId']]['IsDefault']]
    ok(len(top) == 1 and len(rows('TurretUnitsJson', UnitId=src)) == 2, ('CM-34: one default turret plus the Full Load turret', [r['TurretId'] for r in top]))
    base = top[0]['TurretId']; tw = rows('TurretWeaponsJson', TurretId=base)
    hud = lambda w: W[w]['HUDName'].strip()
    ok(sorted(hud(r['WeaponId']) for r in tw) == sorted([GUN, MG, MG]) and T[base]['Name'].endswith(' [shared mount]'), ('CM-34 turret guns', [hud(r['WeaponId']) for r in tw]))
    old_w = next(r['WeaponId'] for r in tw if hud(r['WeaponId']) == GUN)
    mg_w = next(r['WeaponId'] for r in tw if hud(r['WeaponId']) == MG)

    d = dict(U[src]); d.pop('Id'); d.update({'Name': NAME, 'HUDName': HUD, 'CategoryType': SUPPORT, 'InfantrySlots': SEATS, 'Cost': COST})
    uid = g.add('Units', d)
    for tab in LINKS:
        for r in rows(tab, UnitId=src): g.add(tab, r, {'UnitId': uid})
    (su,) = rows('SensorUnitsJson', UnitId=uid)
    sen = g.add('SensorsJson', t['SensorsJson'][su['SensorId']], {'Name': 'ROC CM-34 AACV Optics', 'OpticsLowAltitude': LOW_OPTICS})
    g.put('SensorUnitsJson', su['Id'], {'SensorId': sen})
    # options: everything but the weapon slot (Full Load removed; the AACV has one fixed turret)
    AB = t['AbilitiesJson']
    sup = {o.get('Ability3Id') for m in rows('ModificationsJson', UnitId=src, Type=3) for o in rows('OptionsJson', ModificationId=m['Id'])}
    ok(len(sup) == 1 and AB[next(iter(sup))]['Name'] == SUPPLY and AB[next(iter(sup))]['IsResupplyAbility'], ('CM-34 Supply Light on its weapon options', sup))
    (sup,) = sup
    for m in rows('ModificationsJson', UnitId=src):
        if m['Type'] == 3: continue
        nm = g.add('ModificationsJson', m, {'UnitId': uid})
        for o in rows('OptionsJson', ModificationId=m['Id']):
            ok(not o.get('Ability3Id'), ('AACV option slot 3 free', o['Id']))
            g.add('OptionsJson', o, {'ModificationId': nm, 'Ability3Id': sup})

    new_w = g.add('WeaponsJson', W[old_w], {'Name': 'ROC ' + NEW_GUN, 'HUDName': NEW_GUN})
    new_mg = g.add('WeaponsJson', W[mg_w], {'Name': W[mg_w]['Name'] + ' (AACV)'})   # Id after the MK44-ABM: the card lists the MK44-ABM first
    swap = {old_w: new_w, mg_w: new_mg}
    new_t = g.add('TurretsJson', T[base], {'Name': T[base]['Name'].replace(' [shared mount]', ' ' + NEW_GUN + ' [shared mount]')})
    # Tim Gery 5 Dec 23:1x (#roc screenshot): the T74 still listed above the MK44-ABM in dev.28, so the card does not sort by weapon Id. In dev.28
    # both the turret's weapon rows and the unit's ammunition rows had the T74 first; both now start with the MK44-ABM. The Dragoon
    # turret's 2 weapon points are on one transform (SharedMount.cs), so the muzzle does not move.
    for r in sorted(tw, key=lambda r: r['WeaponId'] != old_w): g.add('TurretWeaponsJson', r, {'TurretId': new_t, 'WeaponId': swap[r['WeaponId']]})
    g.add('TurretUnitsJson', top[0], {'UnitId': uid, 'TurretId': new_t})

    std = {hud_: r for r in rows('WeaponAmmunitionsJson', UnitId=src, WeaponId=old_w) for hud_ in [A[r['AmmunitionId']]['HUDName'].strip()]}
    ok(set(std) == {AP, HE}, ('CM-34 Bushmaster II rounds', sorted(std)))
    he = A[std[HE]['AmmunitionId']]
    import importlib.util, os
    _sp = importlib.util.spec_from_file_location('lynx_dps', os.path.join(os.path.dirname(os.path.abspath(__file__)), '../pla-specs/lynx_spaag_dps_1124.py'))
    _m = importlib.util.module_from_spec(_sp); _sp.loader.exec_module(_m)
    sps = _m.rof(W[old_w], True)
    pabm = g.add('AmmunitionsJson', he, {'Name': 'ROC Round 30 PABM', 'HUDName': PABM, 'LowAltRange': PABM_LOW_ALT, 'Damage': round(PABM_DPS / CARD_SPS, 3),
                                         'HealthAOERadius': PABM_AOE, 'StressAOERadius': PABM_AOE, 'RadioFuseDistance': PABM_FUSE})
    for hud_, aid, tmpl in ((AP, std[AP]['AmmunitionId'], std[AP]), (PABM, pabm, std[HE])):
        m_ = A[aid].get('HUDMultiplier') or 1
        ok(CARD_ROUNDS[hud_] % m_ == 0, (hud_, 'card rounds divisible by HUDMultiplier', m_))
        g.add('WeaponAmmunitionsJson', tmpl, {'UnitId': uid, 'WeaponId': new_w, 'AmmunitionId': aid, 'Quantity': CARD_ROUNDS[hud_] // m_})
    for r in rows('WeaponAmmunitionsJson', UnitId=src, WeaponId=mg_w): g.add('WeaponAmmunitionsJson', r, {'UnitId': uid, 'WeaponId': new_mg})
    g.add('SpecializationAvailabilitiesJson', tsa, {'UnitId': uid, 'MaxAvailabilityXp0': CARDS})

    # read back
    card_r = {A[r['AmmunitionId']]['HUDName'].strip(): r['Quantity'] * (A[r['AmmunitionId']].get('HUDMultiplier') or 1)
              for r in rows('WeaponAmmunitionsJson', UnitId=uid, WeaponId=new_w)}
    tu = rows('TurretUnitsJson', UnitId=uid)
    guns = sorted(hud(r['WeaponId']) for r in rows('TurretWeaponsJson', TurretId=new_t))
    opts = [(o['UIName'], o['Cost']) for m in rows('ModificationsJson', UnitId=uid) for o in rows('OptionsJson', ModificationId=m['Id'])]
    opt_sup = [o.get('Ability3Id') for m in rows('ModificationsJson', UnitId=uid) for o in rows('OptionsJson', ModificationId=m['Id'])]
    pa = A[pabm]
    # weapon order of the turret rows (MK44-ABM first), one line per weapon
    first = lambda seq: list(dict.fromkeys(hud(w) for w in seq))
    card_order = first(r['WeaponId'] for x in tu for r in rows('TurretWeaponsJson', TurretId=x['TurretId']))
    ok(first(r['WeaponId'] for r in rows('WeaponAmmunitionsJson', UnitId=uid)) == [NEW_GUN, MG], ('AACV ammunition rows: MK44-ABM first', uid))
    mg_same = all(W[new_mg][k] == W[mg_w][k] for k in W[mg_w] if k not in ('Id', 'Name'))
    same = lambda tab, u: sorted(tuple(sorted((k, str(v)) for k, v in r.items() if k not in ('Id', 'UnitId'))) for r in rows(tab, UnitId=u))
    (sa,) = rows('SpecializationAvailabilitiesJson', UnitId=uid)
    S_ = t['SensorsJson']; (su_src,) = rows('SensorUnitsJson', UnitId=src); (su_new,) = rows('SensorUnitsJson', UnitId=uid)
    s_old, s_new = S_[su_src['SensorId']], S_[su_new['SensorId']]
    ok(all(same(tab, uid) == same(tab, src) for tab in LINKS if tab != 'SensorUnitsJson')
       and su_new['SensorId'] == sen != su_src['SensorId'] and s_new['OpticsLowAltitude'] == LOW_OPTICS
       and all(s_new[k] == s_old[k] for k in s_old if k not in ('Id', 'Name', 'OpticsLowAltitude'))
       and (U[uid]['Cost'], U[uid]['InfantrySlots'], U[uid]['CategoryType'], U[uid]['OriginalCost']) == (COST, SEATS, SUPPORT, 0)
       and [r['TurretId'] for r in tu] == [new_t] and guns == sorted([NEW_GUN, MG, MG]) and card_r == CARD_ROUNDS
       and card_order == [NEW_GUN, MG] and mg_same and not rows('WeaponAmmunitionsJson', UnitId=uid, WeaponId=mg_w)
       and [(r['AmmunitionId'], r['Quantity']) for r in rows('WeaponAmmunitionsJson', UnitId=uid, WeaponId=new_mg)]
           == [(r['AmmunitionId'], r['Quantity']) for r in rows('WeaponAmmunitionsJson', UnitId=src, WeaponId=mg_w)] != []
       and opt_sup and set(opt_sup) == {sup} and all(not o.get('Ability3Id') or o['Ability3Id'] == sup for m in rows('ModificationsJson', UnitId=uid) for o in rows('OptionsJson', ModificationId=m['Id']))
       and not any(label == 'Full Load' for label, _ in opts) and not rows('ModificationsJson', UnitId=uid, Type=3)
       and pa['LowAltRange'] == PABM_LOW_ALT and pa['TargetType'] & HELI and pa['TargetType'] == he['TargetType']
       and pa['HealthAOERadius'] == pa['StressAOERadius'] == PABM_AOE and he['HealthAOERadius'] == 2.0 and pa['RadioFuseDistance'] == PABM_FUSE and he['RadioFuseDistance'] == 2.0
       and all(pa[k] == he[k] for k in he if k not in ('Id', 'Name', 'HUDName', 'LowAltRange', 'Damage', 'HealthAOERadius', 'StressAOERadius', 'RadioFuseDistance'))
       and abs(pa['Damage'] * CARD_SPS - PABM_DPS) < 0.01 and pa['Damage'] == 4.143 and W[new_w]['TimeBetweenShotsInBurst'] == W[old_w]['TimeBetweenShotsInBurst']
       and sa['SpecializationId'] == tsa['SpecializationId'] and sa['MaxAvailabilityXp0'] == CARDS
       and not links(uid) and links(src) == src_links and not rows('SpecializationAvailabilitiesJson', UnitId=src),
       ('CM-34 AACV per Tim 5 Dec spec; CM-34 unchanged and transport-only', uid, card_r, guns, card_order, opts))
    rec['roc_cm34_aacv_1205'] = {'unit': uid, 'copy_of': src, 'hud': HUD, 'cost': COST, 'cards': CARDS, 'category': SUPPORT, 'seats': SEATS,
                                 'turret': new_t, 'weapon': new_w, 't74': new_mg, 'guns': guns, 'card_order': card_order, 'rounds': card_r, 'pabm': pabm,
                                 'heli_range_card_m': {AP: 0, PABM: PABM_LOW_ALT * 2},
                                 'ground_range_card_m': he['GroundRange'] * 2,
                                 'sensor': sen, 'optics_raw': {k: s_new[k] for k in ('OpticsGround', 'OpticsLowAltitude', 'OpticsHighAltitude')}, 'shots_per_s': round(sps, 4),
                                 'damage': {HE: he['Damage'], PABM: pa['Damage']}, 'blast_radius_card_m': {HE: he['HealthAOERadius'] * 2, PABM: pa['HealthAOERadius'] * 2}, 'dps_card': {PABM: round(pa['Damage'] * CARD_SPS, 2)}, 'options': opts,
                                 'abilities': [t['AbilitiesJson'][r['AbilityId']].get('Name') for r in rows('UnitAbilitiesJson', UnitId=uid)],
                                 'option_ability3': [AB[a]['Name'] for a in opt_sup]}
    print('ROC CM-34 AACV', rec['roc_cm34_aacv_1205'])
