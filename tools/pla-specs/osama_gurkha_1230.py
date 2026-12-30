"""Royal Gurkha Rifles, Osama 30 Dec 2026 01:18 PST (thread 1573418243715113213): "Gurkha rework the whole unit, remove the CG and GPMG, give them 3 L128A1 (M1014 stat clone), get 1 more UGL, they keep the CG but it shoots
the FFV502 500m range 200 heat pen 8.5 damage 6 ammo", 01:19 "Gurkha is 9 man". The squad itself is in eurocorp_infantry_1224.py: three shotguns for the three L7A2, two grenade launchers, one Carl Gustaf, one rifleman more.
This changes the Carl Gustaf's round for the Gurkhas alone: every other squad with the launcher keeps the tandem round. The FFV 502 is the base game's 84 mm HEDP rocket (SMAW-D), which has his three numbers: 500 m, 200 mm, 8.5 damage."""
UNIT, LAUNCHER, HEDP, QTY = 'EU UK Gurkhas', 'Carl Gustaf M4', 128, 6
WANT = {'GroundRange': 250.0, 'PenetrationAtMinRange': 200.0, 'PenetrationAtGroundRange': 200.0, 'Damage': 8.5}   # raw range, metres = twice


def apply(t, g, ok, rec):
    U, W, A = t['Units'], t['WeaponsJson'], t['AmmunitionsJson']; u, = [i for i, r in U.items() if r and r.get('Name') == UNIT]
    rows = lambda tab, **kw: [r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())]
    ok(A[HEDP]['HUDName'] == '84mm HEDP' and all(A[HEDP][k] == v for k, v in WANT.items()), ('84 mm HEDP row', {k: A[HEDP][k] for k in WANT}))
    r, = [x for x in rows('WeaponAmmunitionsJson', UnitId=u) if W[x['WeaponId']]['HUDName'] == LAUNCHER]; others = len(rows('WeaponAmmunitionsJson', WeaponId=r['WeaponId'], AmmunitionId=r['AmmunitionId'])) - 1
    new = g.add('AmmunitionsJson', A[HEDP], {'Name': 'EU FFV 502 HEDP', 'HUDName': 'FFV 502 HEDP'}); old = r['AmmunitionId']; g.put('WeaponAmmunitionsJson', r['Id'], {'AmmunitionId': new, 'Quantity': QTY})
    ok(len(rows('WeaponAmmunitionsJson', WeaponId=r['WeaponId'], AmmunitionId=old)) == others and {x['UnitId'] for x in rows('WeaponAmmunitionsJson', AmmunitionId=new)} == {u}, 'the other Carl Gustaf squads keep their round')
    men = sorted((W[m['PrimaryWeaponId']]['HUDName'], W[m['SpecialWeaponId']]['HUDName'] if m['SpecialWeaponId'] else '') for m in rows('SquadMembersJson', UnitId=u))
    ok(men == sorted([('L85A3', 'L123A3 UGL')] * 2 + [('L85A3', LAUNCHER)] + [('L85A3', '')] * 3 + [('L128A1', '')] * 3), ('nine Gurkhas', men))
    ok({k: v for k, v in W[[m for m in rows('SquadMembersJson', UnitId=u) if W[m['PrimaryWeaponId']]['HUDName'] == 'L128A1'][0]['PrimaryWeaponId']].items() if k not in ('Id', 'Name', 'HUDName', 'HUDIcon')} == {k: v for k, v in W[45].items() if k not in ('Id', 'Name', 'HUDName', 'HUDIcon')}, 'L128A1: every number of the M1014')
    rec['osama_gurkha_1230'] = {'unit': u, 'men': men, 'cg_round': new, 'range_m': A[new]['GroundRange'] * 2, 'pen': A[new]['PenetrationAtMinRange'], 'damage': A[new]['Damage'], 'rounds': QTY, 'cost': U[u]['Cost'], 'squads with the tandem round': others}; return rec['osama_gurkha_1230']
