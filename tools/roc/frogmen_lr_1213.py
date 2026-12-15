"""Marine Frogmen -> "Marine Frogmen LR", 100 points, 3 T91K1 / 2 REPR-20 / 2 M107 + 1 Carl Gustaf M4 (7 men; 3rd T91K1 18:2x), Fire Support upgrade removed (Tim Gery
13 Dec 2026 18:2x UTC #roc). The new base squad is the old Fire Support loadout (frogmen_fire_support_1205.py): one plain T91K1 man takes the
M107 (gun, soldier model and DeathPriority from the squad's M107 man; ammunition rows are per carrier, so he has the same 40 rounds). The
"Squad loadout" slot and its two options go; the hidden Fire Support unit (5073, pinned by FAModels rules) stays, unused, so no ID moves.
Runs after every other ROC squad row, before death_order_1213.py."""
CARD, HUD, COST = 'ROC Marine Frogmen', 'Marine Frogmen LR', 100


def apply(t, g, ok, rec):
    U, W, SM, M, O = t['Units'], t['WeaponsJson'], t['SquadMembersJson'], t['ModificationsJson'], t['OptionsJson']
    rows = lambda tab, **kw: sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])
    hud = lambda w: W[w]['HUDName'].strip() if w else None
    uid = rec['roc']['cards'][CARD]['unit']
    kit = lambda: sorted((hud(m['PrimaryWeaponId']), hud(m['SpecialWeaponId']) or '') for m in rows('SquadMembersJson', UnitId=uid))
    ok(kit() == sorted([('T91K1', 'Carl Gustaf M4'), ('T91K1', ''), ('T91K1', ''), ('REPR-20', ''), ('REPR-20', ''), ('M107', '')]), (CARD, 'squad before', kit()))
    m107 = next(m for m in rows('SquadMembersJson', UnitId=uid) if hud(m['PrimaryWeaponId']) == 'M107')
    # Tim Gery 13 Dec 18:2x UTC: "A new member equipped with a T91K1 has been added to the Marine Frogmen LR" (7 men). So no T91K1 man becomes
    # the M107 man: a second M107 man is added instead (copy of the squad's M107 member: model, DeathPriority; ammo rows are per carrier).
    nm = dict(m107); nm.pop('Id')
    g.add('SquadMembersJson', nm)
    # Seven members require 35 HP. The unused Fire Support variant still owns the six-man row.
    link, = rows('UnitArmorsJson', UnitId=uid)
    base = t['ArmorsJson'][link['ArmorId']]
    ok(base['MaxHealthPoints'] == 30, (CARD, 'six-member health', base))
    armor = g.add('ArmorsJson', base, {'Name': 'Armor Infantry Shock 7Men ROC Marine Frogmen LR', 'MaxHealthPoints': 35})
    g.put('UnitArmorsJson', link['Id'], {'ArmorId': armor})
    ok(t['ArmorsJson'][link['ArmorId']]['MaxHealthPoints'] == 5 * len(kit()), (CARD, 'squad health'))
    slots = rows('ModificationsJson', UnitId=uid, Type=7)
    ok(len(slots) == 1 and [o['UIName'] for o in rows('OptionsJson', ModificationId=slots[0]['Id'])][1:] == ['Fire Support'], (CARD, 'one Fire Support slot', slots))
    for o in rows('OptionsJson', ModificationId=slots[0]['Id']): g.remove('OptionsJson', o['Id'])
    g.remove('ModificationsJson', slots[0]['Id'])
    was = (U[uid]['HUDName'], U[uid]['Cost'])
    ok(not U[uid].get('OriginalCost'), (CARD, 'OriginalCost 0'))
    g.put('Units', uid, {'HUDName': HUD, 'Cost': COST})
    qty = {hud(r['WeaponId']): r['Quantity'] for r in rows('WeaponAmmunitionsJson', UnitId=uid)}
    ok(kit() == sorted([('T91K1', 'Carl Gustaf M4'), ('T91K1', ''), ('T91K1', ''), ('REPR-20', ''), ('REPR-20', ''), ('M107', ''), ('M107', '')])
       and not rows('ModificationsJson', UnitId=uid, Type=7) and not any(o and o.get('ReplaceUnitId') == 5073 for o in O.values())
       and U[uid]['HUDName'] == HUD and U[uid]['Cost'] == COST and set(qty) == {'T91K1', 'REPR-20', 'M107', 'Carl Gustaf M4'},
       (CARD, 'readback: LR squad, no Fire Support slot', kit(), qty))
    sas = {r['Id'] for r in rows('SpecializationAvailabilitiesJson', UnitId=uid)}
    rides = sorted((U[r['UnitId']]['HUDName'].strip(), U[r['UnitId']]['InfantrySlots']) for r in t['TransportAvailabilitiesJson'].values() if r and r['SpecializationAvailabilityId'] in sas)
    ok(rides and all(n >= 7 for _, n in rides), (CARD, 'every transport seats 7', rides))
    out = {'unit': uid, 'transports': rides, 'name': f'{was[0]} -> {HUD}', 'cost': f'{was[1]} -> {COST}', 'squad': kit(), 'rounds_per_carrier': qty}
    rec['roc_frogmen_lr_1213'] = out
    return out
