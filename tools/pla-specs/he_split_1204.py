"""HE / HEAT split (Lateralus + Osama 2-3 Dec 2026, thread 1567745029781454889; Osama 4 Dec 07:3x "this he/heat split is good to go now ...
queue it for dev"). Data half; the runtime half is mod/source/conquest/HeSplit.cs (reads UserData/FreedomArrow/he-split.json).
Rule: on a real hit, an in-scope HE round uses the target's KE armour of the face it hits instead of the HEAT armour, capped at 250, with the
same HEAT-style formula (damage x P^2 / (P^2 + A^2)). Units whose KE and HEAT armour are equal (most IFVs, all infantry: ArmorValue) do not change.
In scope (used rounds, ArmorTargeted HEAT, with damage and a blast):
- artillery: TrajectoryType 20 howitzer, 30 mortar, 40 MLRS; penetration unchanged;
- bombs: TrajectoryType 400 and 410 (Snakeye, FAB-ShL); HE penetration 30 for every bomb, guided ones included (Osama 4 Dec 07:0x
  "30mm pen for bombs is fine ... the lgbs are usually laser guided onto the tanks");
- cruise missiles, land attack and anti-ship (Osama 4 Dec 07:2x "standardize to 150mm pen"): penetration 150 (CRUISE below).
Out: cluster, smoke, WP, incendiary/napalm and thermobaric rounds, top-attack (cluster) rounds, ballistic missiles, the hypersonic group
(ARRW, MAKO, YJ-21, Kinzhal), the 400-penetration low-damage group (Kh-59MK, KD-63, AKF-98A, Kh-555, Wan Chien), nuclear rounds, SY-400.
Every in-scope round: OverpressureRadius 0 (no forced roof; the roof is hit only when it comes down steeper than 30 degrees, BombRoof.cs).
SEP v3 option A: KE top 60 -> 80 on its six armour rows 2000402-2000407 (shared with Abrams X and the other users listed in the receipt)."""
import json
CRUISE = {35: 'Tomahawk', 219: '9M728', 302: 'JASSM', 303: 'AGM-86D', 334: 'Kh-32', 337: 'Kh-101', 339: 'Kh-55SM', 460: 'Kh-35U', 478: 'AGM-84',
          502: 'JSM', 2011649: 'YJ-18', 2016665: 'YJ-15', 2016831: 'Kh-31A', 2016866: 'YJ-83K', 2016938: 'CJ-10K', 2016948: 'YJ-12', 2019099: 'CJ-10',
          2900018: 'HF-IIE'}
BOMB_PEN, CRUISE_PEN, CAP = 30.0, 150.0, 250
OUT_WORDS = ('cluster', 'smoke', 'dpicm', 'illum', 'napalm', 'incend', 'thermobaric', 'mine', 'flare', 'cbu', 'rbk', ' wp', 'catfae', 'odab')
SEP_ROWS = range(2000402, 2000408)


def apply(t, g, ok, rec):
    A, WA, AR, UA, U, O, M = (t[k] for k in ('AmmunitionsJson', 'WeaponAmmunitionsJson', 'ArmorsJson', 'UnitArmorsJson', 'Units', 'OptionsJson', 'ModificationsJson'))
    used = {x['AmmunitionId'] for x in WA.values() if x}
    scope, groups = {}, {'artillery': 0, 'bombs': 0, 'cruise': 0}
    for i, a in sorted(A.items()):
        if not a or i not in used or a.get('ArmorTargeted') != 2:
            continue
        tt = a.get('TrajectoryType')
        name = (str(a.get('Name')) + ' ' + str(a.get('HUDName'))).lower()
        if i in CRUISE:
            ok(tt == 200 and CRUISE[i].lower() in name and a['Damage'] >= 60 and not a.get('TopArmorAttack'), ('cruise round', i, a.get('HUDName')))
            g.put('AmmunitionsJson', i, {'PenetrationAtMinRange': CRUISE_PEN, 'PenetrationAtGroundRange': CRUISE_PEN, 'OverpressureRadius': 0.0})
            scope[i] = ('cruise', a['HUDName']); groups['cruise'] += 1
            continue
        if tt not in (20, 30, 40, 400, 410) or any(w in name for w in OUT_WORDS) or (a.get('TopArmorAttack') and a.get('IsTopArmorArmorAttack')):
            continue
        if not a.get('Damage') or not a.get('HealthAOERadius'):
            continue
        fields = {'OverpressureRadius': 0.0}
        if tt in (400, 410):
            fields.update(PenetrationAtMinRange=BOMB_PEN, PenetrationAtGroundRange=BOMB_PEN)
            groups['bombs'] += 1; kind = 'bomb'
        else:
            groups['artillery'] += 1; kind = 'artillery'
        g.put('AmmunitionsJson', i, fields)
        scope[i] = (kind, a['HUDName'])
    # ROC rows (29xxxxx) exist only when ROC is loaded (dev builds); RC/release builds leave them out (0.9.11-rc.1, 6 Dec).
    miss = sorted(i for i in set(CRUISE) - set(scope) if not (i >= 2900000 and i not in A))
    ok(not miss, ('every listed cruise round in use', miss))
    ok(groups['artillery'] >= 60 and groups['bombs'] >= 30, ('HE split scope sizes', groups))
    ok(all(A[i]['OverpressureRadius'] == 0 for i in scope) and all(A[i]['PenetrationAtGroundRange'] == BOMB_PEN for i, (k, _) in scope.items() if k == 'bomb'), 'HE split data applied')
    # SEP v3 KE top 60 -> 80 (option A)
    for r in SEP_ROWS:
        ok(AR[r]['Name'].startswith('Armor M1A2C') and AR[r]['KinArmorTop'] == 60, ('SEP v3 armour row', r, AR[r]['Name'], AR[r]['KinArmorTop']))
        g.put('ArmorsJson', r, {'KinArmorTop': 80})
    users = sorted({U[x['UnitId']]['HUDName'] for x in UA.values() if x and x['ArmorId'] in SEP_ROWS and x['UnitId'] in U}
                   | {U[M[o['ModificationId']]['UnitId']]['HUDName'] for o in O.values() if o and o.get('ArmorId') in SEP_ROWS and o.get('ModificationId') in M and M[o['ModificationId']]['UnitId'] in U})
    out = {'cap': CAP, 'rounds': {str(i): k for i, (k, _) in sorted(scope.items())}}
    rec['he_split_1204'] = {'groups': groups, 'total': len(scope), 'bomb_pen': BOMB_PEN, 'cruise_pen': CRUISE_PEN, 'cap': CAP, 'sep_top_80_rows_used_by': users,
                            'names': {k: sorted({n for kk, n in scope.values() if kk == k}) for k in ('artillery', 'bomb', 'cruise')}}
    print('HE SPLIT', groups, len(scope), 'SEP top 80 on', users)
    return json.dumps(out, indent=0) + '\n'
