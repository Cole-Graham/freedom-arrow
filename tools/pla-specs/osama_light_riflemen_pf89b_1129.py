"""Light Riflemen 轻步兵 (1205, Medium CAB = PLA PLAGF Motorized) get the PF-89B (Osama 29 Nov 2026 00:5x PST, thread 1567745029781454889:
"Light riflemen in Medium CAB given PF-89B"). The 5 PF-89 carriers carry the PF-89B instead, 1 round each, as on Marines and AT Troopers
(osama_pf89b_1128.py: AT4CS HP copy, round 84mm Tandem 2000139, 750 mm). Men, rifles, QJB-201, QLG-10A and the 50 pts are unchanged."""
UID, TANDEM = 1205, 2000139


def apply(t, g, ok, rec):
    U, W, SM, SW, WA = (t[k] for k in ('Units', 'WeaponsJson', 'SquadMembersJson', 'SquadWeaponsJson', 'WeaponAmmunitionsJson'))
    rows = lambda tab, **kw: sorted((r for r in t[tab].values() if r and r['UnitId'] == UID and all(r.get(k) == v for k, v in kw.items())), key=lambda r: r['Id'])
    nw = rec['osama_pf89b_1128']['weapon']
    ok(U[UID]['HUDName'] == 'Light Riflemen 轻步兵' and W[nw]['HUDName'] == 'PF-89B', 'Light Riflemen 1205, PF-89B')
    (old,) = {m['SpecialWeaponId'] for m in rows('SquadMembersJson') if m.get('SpecialWeaponId') and W[m['SpecialWeaponId']]['HUDName'] == 'PF-89'}
    ok(sum(m.get('SpecialWeaponId') == old for m in rows('SquadMembersJson')) == 5, 'Light Riflemen: 5 PF-89 carriers')
    for m in rows('SquadMembersJson', SpecialWeaponId=old): g.put('SquadMembersJson', m['Id'], {'SpecialWeaponId': nw})
    for r in rows('SquadWeaponsJson', WeaponId=old): g.put('SquadWeaponsJson', r['Id'], {'WeaponId': nw})
    wa = rows('WeaponAmmunitionsJson', WeaponId=old)
    ok(len(wa) == 1, 'one PF-89 ammo row')
    g.put('WeaponAmmunitionsJson', wa[0]['Id'], {'WeaponId': nw, 'AmmunitionId': TANDEM, 'Quantity': 1})
    men = rows('SquadMembersJson'); carried = {x for m in men for x in (m['PrimaryWeaponId'], m.get('SpecialWeaponId')) if x}
    ok(old not in carried and sum(m.get('SpecialWeaponId') == nw for m in men) == 5 and len(men) == 8, 'Light Riflemen: 8 men, 5 PF-89B')
    ok({r['WeaponId'] for r in rows('SquadWeaponsJson')} == carried == {r['WeaponId'] for r in rows('WeaponAmmunitionsJson')}, 'card + ammo = carried')
    rec['osama_light_riflemen_pf89b_1129'] = {'unit': UID, 'replaced': old, 'weapon': nw, 'carriers': 5}
