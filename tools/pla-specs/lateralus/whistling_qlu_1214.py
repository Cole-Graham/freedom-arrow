"""Lateralus, 14 Dec 2026, thread 1577770382537134193. Squad-specific QN-202 count and shared QLU-11 penetration."""

ARROWS, QN, QLU, ROUND = 1184, 2014236, 2004002, 2004003
PEN = ('PenetrationAtMinRange', 'PenetrationAtGroundRange')


def apply(t, g, ok, rec):
    weapons = t['WeaponsJson']
    ok(t['Units'][ARROWS]['HUDName'].startswith('Whistling Arrows') and weapons[QN]['HUDName'] == 'QN-202',
       'Whistling Arrows and QN-202 identities')
    rows = [r for r in g.rows('WeaponAmmunitionsJson', ARROWS) if r['WeaponId'] == QN]
    carriers = [m for m in g.rows('SquadMembersJson', ARROWS) if QN in (m.get('PrimaryWeaponId'), m.get('SpecialWeaponId'))]
    ok(len(carriers) == 1 and len(rows) == 1 and rows[0]['Quantity'] == 18, ('Whistling Arrows QN-202 before', len(carriers), rows))

    # The round is shared. Stop if a different weapon starts using it or the QLU-11 gets another round.
    links = {(r['WeaponId'], r['AmmunitionId']) for r in t['WeaponAmmunitionsJson'].values()
             if r and (r.get('WeaponId') == QLU or r.get('AmmunitionId') == ROUND)}
    ok(weapons[QLU]['HUDName'] == 'QLU-11' and links == {(QLU, ROUND)}, ('QLU-11 round links', links))
    ammo = t['AmmunitionsJson'][ROUND]
    ok(all(ammo[k] == 50 for k in PEN), ('QLU-11 penetration before', [ammo[k] for k in PEN]))

    g.put('WeaponAmmunitionsJson', rows[0]['Id'], {'Quantity': 10})
    g.put('AmmunitionsJson', ROUND, {k: 35.0 for k in PEN})
    ok(rows[0]['Quantity'] == 10 and all(ammo[k] == 35 for k in PEN), 'Whistling Arrows 10 missiles, QLU-11 35 mm')
    rec['whistling_qlu_1214'] = {'qn202_row': rows[0]['Id'], 'missiles': [18, 10], 'qlu11_round': ROUND, 'penetration_mm': [50, 35]}
    return rec['whistling_qlu_1214']
