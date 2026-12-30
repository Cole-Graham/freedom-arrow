"""SF Section (5045), the squad's standard kit (Osama 30 Dec 2026 03:35 "SF Section get and extra REPR and lose one assault rifle", 03:38 "SF Section replace Apilas with Carl Gustav HEDP 6 rounds", "same as the
euro one"; Virgil V455). Seven men: three T91 CQC, one REPR-20, three T75 SFAW; no APILAS; one Carl Gustaf M4 on a T91 CQC man with six rounds of the Gurkhas' FFV 502 HEDP (osama_gurkha_1230.py), the very same round.
70 points, 3 cards, armour 10, rides, optics and the Long Range kit (5076) stay. Runs after the Gurkhas, whose round it uses. Bodies, gun rows and rounds a man: the Marine Frogmen's (5037), as tools/roc/sf_section_lr_1210.py.
Casualties by the rule of tools/roc/death_order_1213.py: the two riflemen without an extra weapon first, the others after them."""
UNIT, DONOR, LR, HEDP, ROUNDS = 'ROC SF Section', 'ROC Marine Frogmen', 'ROC SF Section LR', 'EU FFV 502 HEDP', 6
RIFLE, MARKSMAN, GUN, LAUNCHER, GONE = 'T91 CQC', 'REPR-20', 'T75 SFAW', 'Carl Gustaf M4', 'APILAS'


def apply(t, g, ok, rec, dev):
    if not dev: return {}   # a release build has no Taiwanese units
    U, W, A = t['Units'], t['WeaponsJson'], t['AmmunitionsJson']; rows = lambda tab, **kw: sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])
    def unit(n): ids = [i for i, r in U.items() if r and r.get('Name') == n]; ok(len(ids) == 1, (n, 'one unit', ids)); return ids[0]
    hud = lambda w: W[w]['HUDName'].strip() if w else None; u, d, lr = unit(UNIT), unit(DONOR), unit(LR)
    kit = lambda x: [(hud(m['PrimaryWeaponId']), hud(m['SpecialWeaponId']), m['DeathPriority']) for m in rows('SquadMembersJson', UnitId=x)]; carried = lambda x: {hud(r['WeaponId']): (A[r['AmmunitionId']]['Name'], r['Quantity']) for r in rows('WeaponAmmunitionsJson', UnitId=x)}
    men = rows('SquadMembersJson', UnitId=u); before, long_range = dict(U[u]), (kit(lr), carried(lr)); was = carried(u)
    ok([(p, s) for p, s, _ in kit(u)] == [(RIFLE, GONE)] * 4 + [(GUN, GONE)] + [(GUN, None)] * 2, (UNIT, 'before', kit(u)))
    man = lambda name, slot: [m for m in rows('SquadMembersJson', UnitId=d) if hud(m[slot]) == name][0]
    repr20, cg = man(MARKSMAN, 'PrimaryWeaponId'), man(LAUNCHER, 'SpecialWeaponId'); (hedp,) = [i for i, a in A.items() if a and a['Name'] == HEDP]
    for i, m in enumerate(men):
        f = {'SpecialWeaponId': 0, 'DeathPriority': 3 if i in (1, 2) else 2}
        if i == 0: f.update({'SpecialWeaponId': cg['SpecialWeaponId'], 'ModelFileName': cg['ModelFileName']})
        if i == 3: f.update({'PrimaryWeaponId': repr20['PrimaryWeaponId'], 'ModelFileName': repr20['ModelFileName']})
        g.put('SquadMembersJson', m['Id'], f)
    sw = {hud(r['WeaponId']): r for r in rows('SquadWeaponsJson', UnitId=u)}; wa = {hud(r['WeaponId']): r for r in rows('WeaponAmmunitionsJson', UnitId=u)}
    g.put('SquadWeaponsJson', sw[GONE]['Id'], {'WeaponId': cg['SpecialWeaponId'], 'Order': 3}); g.put('SquadWeaponsJson', sw[GUN]['Id'], {'Order': 1}); g.add('SquadWeaponsJson', sw[RIFLE], {'WeaponId': repr20['PrimaryWeaponId'], 'Order': 2})
    g.put('WeaponAmmunitionsJson', wa[GONE]['Id'], {'WeaponId': cg['SpecialWeaponId'], 'AmmunitionId': hedp, 'Quantity': ROUNDS})
    for r in rows('WeaponAmmunitionsJson', UnitId=d, WeaponId=repr20['PrimaryWeaponId']): g.add('WeaponAmmunitionsJson', r, {'UnitId': u})
    now = carried(u)
    ok([(p, s) for p, s, _ in kit(u)] == [(RIFLE, LAUNCHER), (RIFLE, None), (RIFLE, None), (MARKSMAN, None)] + [(GUN, None)] * 3 and [x for _, _, x in kit(u)] == [2, 3, 3, 2, 2, 2, 2] and set(now) == {RIFLE, MARKSMAN, GUN, LAUNCHER}
       and now[LAUNCHER] == (HEDP, ROUNDS) and now[RIFLE] == was[RIFLE] and now[GUN] == was[GUN] and now[MARKSMAN] == carried(d)[MARKSMAN] and [hud(r['WeaponId']) for r in sorted(rows('SquadWeaponsJson', UnitId=u), key=lambda r: r['Order'])] == [RIFLE, GUN, MARKSMAN, LAUNCHER], (UNIT, 'after', kit(u), now))
    ok(U[u] == before and U[u]['Cost'] == 70 and (kit(lr), carried(lr)) == long_range and [r['MaxAvailabilityXp0'] for r in rows('SpecializationAvailabilitiesJson', UnitId=u)] == [3] and t['ArmorsJson'][rows('UnitArmorsJson', UnitId=u)[0]['ArmorId']]['ArmorValue'] == 10, (UNIT, '70 points, 3 cards, armour 10; the Long Range kit untouched'))
    h = A[hedp]; rec['osama_sf_section_1230'] = {'unit': u, 'men': [f'{p} + {s}' if s else p for p, s, _ in kit(u)], 'rounds a man': now, 'HEDP': {'round': hedp, 'range_m': h['GroundRange'] * 2, 'penetration': h['PenetrationAtMinRange'], 'damage': h['Damage'], 'icon': h['HUDIcon']}}
    return rec['osama_sf_section_1230']
