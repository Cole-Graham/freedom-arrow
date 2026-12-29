"""ALADIN-Trupp with a strike drone, Osama 28 Dec 2026, 22:09 PST: "ALADIN Trupp need their suicide drone" (V262).
The launcher and its round are exact copies of the EU Hero-30 (a copy of the CH-901): only the name and the picture are their own. Shown as HX-2 (Virgil's pick): Helsing's drone, ordered for the Bundeswehr in February 2026
and delivered in December 2026 to the brigade in Lithuania, the brigade of this spec.
Four rounds: the Acquisitori, an elite team of the same kind, have six. The drone flies to a spot (Fire Position) and follows a friendly laser, so the team gets the ability of the Acquisitori: its own smoke and sprint plus a laser
designator (1,800 m). The round goes on the laser list of nlos.json, as the Hero-30's. Price 60 -> 75."""
import json
import nlos_cruise_1124
UNIT, SOURCE, COST, ROUNDS, ICON = 'EU DE ALADIN-Trupp', 'EU IT Acquisitori', (60, 75), 4, 'FA_PLA_WP_EU_HX2'


def apply(t, g, ok, rec):
    U, W, A = t['Units'], t['WeaponsJson'], t['AmmunitionsJson']; rows = lambda tab, **kw: sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])
    def one(tab, name): ids = [i for i, r in t[tab].items() if r and (r.get('Name') or '').strip() == name]; ok(len(ids) == 1, (name, 'one row', ids)); return ids[0]
    u, s, h, r0 = one('Units', UNIT), one('Units', SOURCE), one('WeaponsJson', 'EU Hero-30'), one('AmmunitionsJson', 'EU Hero-30'); men = rows('SquadMembersJson', UnitId=u); (ab,), (sab,) = rows('UnitAbilitiesJson', UnitId=u), rows('UnitAbilitiesJson', UnitId=s)
    ok(len(men) == 3 and not any(m['SpecialWeaponId'] for m in men) and U[u]['Cost'] == COST[0], 'the ALADIN-Trupp as in dev.11'); a, b = (t['AbilitiesJson'][x['AbilityId']] for x in (ab, sab))
    ok({k for k in a if a[k] != b[k]} <= {'Id', 'Name', 'IsLaserDesignator', 'LaserMaxRange'} and b['IsLaserDesignator'], 'the same ability plus a laser')
    w, r = g.add('WeaponsJson', W[h], {'Name': 'EU HX-2', 'HUDName': 'HX-2', 'HUDIcon': ICON}), g.add('AmmunitionsJson', A[r0], {'Name': 'EU HX-2', 'HUDName': 'HX-2'})
    ok(all(W[w][k] == v for k, v in W[h].items() if k not in ('Id', 'Name', 'HUDName', 'HUDIcon')) and all(A[r][k] == v for k, v in A[r0].items() if k not in ('Id', 'Name', 'HUDName')), 'exact copies')
    g.put('SquadMembersJson', men[0]['Id'], {'SpecialWeaponId': w, 'DeathPriority': 1}); g.put('UnitAbilitiesJson', ab['Id'], {'AbilityId': sab['AbilityId']}); g.put('Units', u, {'Cost': COST[1]})
    for x in rows('SquadWeaponsJson', UnitId=u):
        if x['Order'] >= 1: g.put('SquadWeaponsJson', x['Id'], {'Order': x['Order'] + 1})
    g.add('SquadWeaponsJson', rows('SquadWeaponsJson', UnitId=s, WeaponId=h)[0], {'UnitId': u, 'WeaponId': w, 'Order': 1}); g.add('WeaponAmmunitionsJson', rows('WeaponAmmunitionsJson', UnitId=s, WeaponId=h)[0], {'UnitId': u, 'WeaponId': w, 'AmmunitionId': r, 'Quantity': ROUNDS})
    n = json.loads(nlos_cruise_1124.NLOS.read_text()); ok(r0 in n['laser_hold'], 'the Hero-30 is on the laser list')
    if r not in n['laser_hold']: n['laser_hold'] = sorted([*n['laser_hold'], r]); nlos_cruise_1124.NLOS.write_text(json.dumps(n, indent=2, ensure_ascii=False) + '\n')
    rec['osama_hx2_1228'] = {'unit': u, 'weapon': w, 'round': r, 'rounds': ROUNDS, 'cost': U[u]['Cost'], 'laser_hold': n['laser_hold']}; return rec['osama_hx2_1228']
