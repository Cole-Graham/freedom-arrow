"""Infantry prices, ammunition and kits (Lateralus 27 Dec 2026 21:07 PST, thread Lateralus4 1580640410185764885).
- SMAW-D HIT (round 937, only US Combat Engineers): damage 6.5 -> 6.
- Prices: PRICES below.
- US Combat Engineers (449): M249E3 2 -> 1; that man (936) gets the M4A1, model and death priority of the plain rifleman 934.
- AT Troopers (1198): no sprint, smoke stays (ability 2000198, as Troopers AT); armor 8 -> 6 with the vanilla row 'Armor Infantry 8Men' (84), 40 HP as before.
- Sea Dragons (1191): PF-97 6 -> 8. It is disposable, one per carrier, so the two men without one (2015389, 2015390) get it: all 8 men carry one.
- VDV Kornet-M (352): 3 -> 6 missiles, as PTRK Kornet-M.
- "Thunder Gods: FHJ-02 ammo 6 -> 12": already so since 1.0.0-dev.3 (osama_fhj84_fhj02_1227.py: FHJ-84, 12 rockets); checked here, nothing to change."""
PRICES = {62: ('Troopers AT', 105, 110), 416: ('Rangers Javelin', 110, 100), 408: ('CAAT Javelin', 110, 100), 73: ('Rangers Stinger', 90, 85),
          63: ('Assaultmen SMAW', 65, 60), 449: ('Combat Engineers', 70, 75), 1173: ('Ambush Team 伏击组', 50, 55), 1137: ('HJ-12 Team', 90, 85),
          1193: ('Marine HJ-12 Team', 105, 100), 1198: ('AT Troopers 反坦克组', 80, 100)}
HIT_ROUND, ENGINEERS, GUNNER, RIFLEMAN, M249E3, M4A1 = 937, 449, 936, 934, 60, 50
AT_TROOPERS, SPRINT_SMOKE, SMOKE, ARMOR6 = 1198, 11, 2000198, 84
DRAGONS, PF97, NEW_CARRIERS = 1191, 2012515, (2015389, 2015390)
VDV_KORNET_M, KORNET_M, THUNDER_GODS, FHJ84 = 352, 665, 1143, 'FHJ-84'


def apply(t, g, ok, rec):
    U, W, A, SM, WA, AB, AR, O, M = (t[k] for k in ('Units', 'WeaponsJson', 'AmmunitionsJson', 'SquadMembersJson', 'WeaponAmmunitionsJson', 'AbilitiesJson',
                                                      'ArmorsJson', 'OptionsJson', 'ModificationsJson'))
    rows = lambda tab, **kw: sorted((r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())), key=lambda r: r['Id'])
    guns = lambda uid, w: sum(w in (m['PrimaryWeaponId'], m.get('SpecialWeaponId')) for m in rows('SquadMembersJson', UnitId=uid))
    # prices; none of these cards has a loadout option that moves its price
    for uid, (name, old, new) in PRICES.items():
        u = U[uid];ok(u['HUDName'].strip() == name and u['Cost'] == old and not u.get('OriginalCost'), (name, 'price before', u['HUDName'], u['Cost']))
        slots = {m['Id'] for m in rows('ModificationsJson', UnitId=uid)}
        ok(all(not o['Cost'] and o.get('ReplaceUnitId') in (None, 0, uid) for o in O.values() if o and o.get('ModificationId') in slots), (name, 'options'))
        g.put('Units', uid, {'Cost': new})
    # SMAW-D HIT
    ok(A[HIT_ROUND]['Damage'] == 6.5 and {(r['UnitId'], W[r['WeaponId']]['HUDName']) for r in rows('WeaponAmmunitionsJson', AmmunitionId=HIT_ROUND)} == {(ENGINEERS, 'SMAW-D HIT')}, 'SMAW-D HIT before')
    g.put('AmmunitionsJson', HIT_ROUND, {'Damage': 6.0})
    # US Combat Engineers
    man, like = SM[GUNNER], SM[RIFLEMAN]
    ok(man['UnitId'] == like['UnitId'] == ENGINEERS and man['PrimaryWeaponId'] == M249E3 and like['PrimaryWeaponId'] == M4A1 and not man.get('SpecialWeaponId')
       and not like.get('SpecialWeaponId') and guns(ENGINEERS, M249E3) == 2, 'Combat Engineers before')
    g.put('SquadMembersJson', GUNNER, {k: like[k] for k in ('PrimaryWeaponId', 'ModelFileName', 'DeathPriority')})
    ok(guns(ENGINEERS, M249E3) == 1 and guns(ENGINEERS, M4A1) == 5 and len(rows('SquadMembersJson', UnitId=ENGINEERS)) == 9, 'Combat Engineers: 1 M249E3, 9 men')
    # AT Troopers
    ab, ar = rows('UnitAbilitiesJson', UnitId=AT_TROOPERS), rows('UnitArmorsJson', UnitId=AT_TROOPERS)
    same = {k for k in set(AB[SPRINT_SMOKE]) | set(AB[SMOKE]) if AB[SPRINT_SMOKE].get(k) != AB[SMOKE].get(k)} - {'Id'}
    ok([r['AbilityId'] for r in ab] == [SPRINT_SMOKE] and same == {'IsInfantrySprint'}, ('AT Troopers abilities', ab, same))
    ok(len(ar) == 1 and (AR[ar[0]['ArmorId']]['ArmorValue'], AR[ar[0]['ArmorId']]['MaxHealthPoints']) == (8, 40) and (AR[ARMOR6]['ArmorValue'], AR[ARMOR6]['MaxHealthPoints']) == (6, 40), 'AT Troopers armor')
    g.put('UnitAbilitiesJson', ab[0]['Id'], {'AbilityId': SMOKE});g.put('UnitArmorsJson', ar[0]['Id'], {'ArmorId': ARMOR6})
    # Sea Dragons
    pf = rows('WeaponAmmunitionsJson', UnitId=DRAGONS, WeaponId=PF97)
    ok(guns(DRAGONS, PF97) == 6 and len(pf) == 1 and pf[0]['Quantity'] == 1 and all(SM[i]['UnitId'] == DRAGONS and not SM[i].get('SpecialWeaponId') for i in NEW_CARRIERS), 'Sea Dragons before')
    for i in NEW_CARRIERS: g.put('SquadMembersJson', i, {'SpecialWeaponId': PF97})
    ok(guns(DRAGONS, PF97) == len(rows('SquadMembersJson', UnitId=DRAGONS)) == 8, 'Sea Dragons: 8 men, 8 PF-97')
    # VDV Kornet-M
    km = rows('WeaponAmmunitionsJson', UnitId=VDV_KORNET_M, WeaponId=KORNET_M)
    ok(U[VDV_KORNET_M]['HUDName'].strip() == 'VDV Kornet-M' and guns(VDV_KORNET_M, KORNET_M) == 1 and [r['Quantity'] for r in km] == [3], 'VDV Kornet-M before')
    g.put('WeaponAmmunitionsJson', km[0]['Id'], {'Quantity': 6})
    ok([r['Quantity'] for r in rows('WeaponAmmunitionsJson', UnitId=THUNDER_GODS) if W[r['WeaponId']]['HUDName'] == FHJ84] == [12], 'Thunder Gods: 12 rockets')
    rec['infantry_batch_1227'] = {'prices': {n: [a, b] for n, a, b in PRICES.values()}, 'SMAW-D HIT damage': [6.5, 6.0], 'Combat Engineers M249E3': [2, 1],
                                  'AT Troopers': 'no sprint, armor 8 -> 6', 'Sea Dragons PF-97': [6, 8], 'VDV Kornet-M missiles': [3, 6]}
    return rec['infantry_batch_1227']
