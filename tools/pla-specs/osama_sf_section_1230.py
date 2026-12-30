"""SF Section (5045), the squad's standard kit (Osama 30 Dec 2026 03:35: "SF Section get and extra REPR and lose one assault rifle"; Virgil V455, V459). Seven men: three T91 CQC, one REPR-20, three T75 SFAW, five APILAS
with one round each: the REPR-20 man carries the APILAS of the T91 CQC man he replaces. The Carl Gustaf he asked for at 03:38 went again at 03:42 ("lets give them back their APILAS"), so did a flashbang ("ok no flashbangs").
70 points, 3 cards, armour 10, rides, optics and the Long Range kit (5076) stay. Body, gun and rounds of the new man: the Marine Frogmen's (5037), as tools/roc/sf_section_lr_1210.py. Death order as before: he is not one of the
first two (tools/roc/death_order_1213.py)."""
UNIT, DONOR, LR = 'ROC SF Section', 'ROC Marine Frogmen', 'ROC SF Section LR'
RIFLE, MARKSMAN, GUN, TUBE = 'T91 CQC', 'REPR-20', 'T75 SFAW', 'APILAS'


def apply(t, g, ok, rec, dev):
    if not dev: return {}   # a release build has no Taiwanese units
    U, W, A = t['Units'], t['WeaponsJson'], t['AmmunitionsJson']; rows = lambda tab, **kw: sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])
    def unit(n): ids = [i for i, r in U.items() if r and r.get('Name') == n]; ok(len(ids) == 1, (n, 'one unit', ids)); return ids[0]
    hud = lambda w: W[w]['HUDName'].strip() if w else None; u, d, lr = unit(UNIT), unit(DONOR), unit(LR)
    kit = lambda x: [(hud(m['PrimaryWeaponId']), hud(m['SpecialWeaponId']), m['DeathPriority']) for m in rows('SquadMembersJson', UnitId=x)]; carried = lambda x: {hud(r['WeaponId']): (A[r['AmmunitionId']]['Name'], r['Quantity']) for r in rows('WeaponAmmunitionsJson', UnitId=x)}
    before, long_range, was = dict(U[u]), (kit(lr), carried(lr)), carried(u); men = rows('SquadMembersJson', UnitId=u)
    ok(kit(u) == [(RIFLE, TUBE, 3)] * 2 + [(RIFLE, TUBE, 2)] * 2 + [(GUN, TUBE, 2)] + [(GUN, None, 2)] * 2, (UNIT, 'before', kit(u)))
    repr20 = [m for m in rows('SquadMembersJson', UnitId=d) if hud(m['PrimaryWeaponId']) == MARKSMAN][0]; w = repr20['PrimaryWeaponId']
    g.put('SquadMembersJson', men[3]['Id'], {'PrimaryWeaponId': w, 'ModelFileName': repr20['ModelFileName']})
    order = {hud(r['WeaponId']): r for r in rows('SquadWeaponsJson', UnitId=u)}; g.add('SquadWeaponsJson', order[RIFLE], {'WeaponId': w, 'Order': 2}); g.put('SquadWeaponsJson', order[TUBE]['Id'], {'Order': 3})
    for r in rows('WeaponAmmunitionsJson', UnitId=d, WeaponId=w): g.add('WeaponAmmunitionsJson', r, {'UnitId': u})
    now = carried(u)
    ok(kit(u) == [(RIFLE, TUBE, 3)] * 2 + [(RIFLE, TUBE, 2), (MARKSMAN, TUBE, 2), (GUN, TUBE, 2)] + [(GUN, None, 2)] * 2 and now == {**was, MARKSMAN: carried(d)[MARKSMAN]} and now[TUBE][1] == 1
       and [hud(r['WeaponId']) for r in sorted(rows('SquadWeaponsJson', UnitId=u), key=lambda r: r['Order'])] == [RIFLE, GUN, MARKSMAN, TUBE], ('SF Section T91 CQC x3, REPR-20 x1, T75 SFAW x3, APILAS x5', kit(u), now))
    ok(U[u] == before and U[u]['Cost'] == 70 and (kit(lr), carried(lr)) == long_range and [r['MaxAvailabilityXp0'] for r in rows('SpecializationAvailabilitiesJson', UnitId=u)] == [3] and t['ArmorsJson'][rows('UnitArmorsJson', UnitId=u)[0]['ArmorId']]['ArmorValue'] == 10, (UNIT, '70 points, 3 cards, armour 10; the Long Range kit untouched'))
    rec['osama_sf_section_1230'] = {'unit': u, 'men': [f'{p} + {s}' if s else p for p, s, _ in kit(u)], 'rounds a man': now}
    return rec['osama_sf_section_1230']
