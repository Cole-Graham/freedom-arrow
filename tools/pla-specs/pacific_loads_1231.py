"""Loads for Korea Marines and the Japanese special forces spec, dev builds only. Osama 31 Dec 2026 22:36: "its ok if we go a bit fantasy with loadouts"; list Virgil V815. A unit may carry what its real counterpart does not, when the weapon
hangs on its model; every weapon is an exact copy of ONE existing row, only the name is new. Each load joins the choices the unit has, none goes.
Prices: that of the row, or where the row is a whole package, of the same number of missiles with the same numbers:
- Meteor: a pair of AMRAAM + 25. Two Italian Typhoon packages differ by four Meteor for four AMRAAM only, 160 and 110 points.
- Taurus, three JASSM: the F-15EX's JASSM, 130 for two and 155 for three (Storm Shadow, which gives the Taurus its row, has JASSM's numbers). SLAM-ER 90 a pair (F/A-18F); ASM-3 too: the Kh-31A row has SLAM-ER's damage, penetration and reach.
- TAipers on the Cobra: the Longbow Hellfire, 110 for eight. IRIS-T for Sidewinder, AAM-4 and AAM-5: the same price, the same numbers. JSM in the F-35B's bays 50 each, as in the F-35A's. Stinger on the Longbow's wing tips 50 (AH-64E)."""
import collections
import pacific_toys_1231 as TOYS
# new name: (mount it copies, weapon name, round name); None = the mount as it is
MOUNTS = {
    'meteor': (3100004, None, None), 'meteor2': ('UK PylonTurret AMRAAM x2 Alt Meteor', None, None), 'iris': (3300010, None, None), 'iris_tip': (3100022, None, None),
    'taurus': (3100010, 'Taurus KEPD 350', 'Taurus KEPD 350'), 'slam': (869, None, None), 'asm3': (2016828, 'ASM-3', 'ASM-3'), 'taipers': (92, 'TAipers', 'TAipers'), 'jsm': (911, None, None), 'stinger': (486, None, None), 'jassm': (TOYS.JASSM, None, None),
}
OUT, MID, IN, FUEL = 'Custom_Slot_Outer_pylons', 'Custom_Slot_Middle_pylons', 'Custom_Slot_Inner_pylons', 'Custom_Slot_Fuel'
# unit, slot, the choice of that slot it is made from, shown name, price, {weapon point: mount}
LOADS = [
    ('KF-21 Block 1', OUT, '4x AIM-9 Sidewinder', '4x IRIS-T', 40, {5: 'iris', 6: 'iris', 7: 'iris_tip', 8: 'iris_tip'}), ('KF-21 Block 1', OUT, '4x AIM-9 Sidewinder', '2x IRIS-T, 2x Meteor', 70, {5: 'meteor', 6: 'meteor', 7: 'iris_tip', 8: 'iris_tip'}),
    ('KF-21 Block 1', MID, '2x AIM-120 AMRAAM', '2x Meteor', 60, {3: 'meteor', 4: 'meteor'}), ('KF-21 Block 1', IN, '2x GBU-56 LJDAM 2000lb', '2x Taurus KEPD 350', 130, {1: 'taurus', 2: 'taurus'}),
    ('KR F-15K', 'Custom_Slot_Wing_pylons', '2x GBU-56 LJDAM 2000lb', '2x Taurus KEPD 350', 130, {5: 'taurus', 6: 'taurus'}), ('KR F-15K', 'Custom_Slot_Wing_pylons', '2x GBU-56 LJDAM 2000lb', '2x AGM-84 SLAM-ER', 90, {5: 'slam', 6: 'slam'}),
    ('KR AH-1S', OUT, 'Custom_Option_8xTOW2', '8x TAipers', 110, {3: 'taipers', 4: 'taipers'}),
    ('F-35B (JASDF)', 'Custom_Slot_Portside_bay', '1x GBU-55 LJDAM 1000lb', 'Custom_Option_1xJSM', 50, {0: 'jsm'}), ('F-35B (JASDF)', 'Custom_Slot_Starboard_bay', '1x GBU-55 LJDAM 1000lb', 'Custom_Option_1xJSM', 50, {1: 'jsm'}),
    ('JP F-15J', FUEL, '2x AGM-158 JASSM', '3x AGM-158 JASSM', 155, {9: 'jassm', 10: 'jassm', 11: 'jassm'}),
    ('F-2A', MID, '2x AGM-65 Maverick', '2x ASM-3', 90, {3: 'asm3', 4: 'asm3'}), ('F-2A', IN, '2x Mk.84 2000lb', '2x ASM-3', 90, {1: 'asm3', 2: 'asm3'}),
]
LATER = [('KR KF-21EX', 'Custom_Slot_Portside_bay', '2x AIM-120 AMRAAM', '2x Meteor', 60, {1: 'meteor2'}), ('KR KF-21EX', 'Custom_Slot_Starboard_bay', '2x AIM-120 AMRAAM', '2x Meteor', 60, {2: 'meteor2'})]   # with the KF-21EX's model
RENAME = {'JP F-15J': {'AMRAAM': 'AAM-4', 'Sidewinder': 'AAM-5'}}   # Japan's own missiles in place of the American names, in every choice of the card
WORDS = (('AIM-120 AMRAAM', 'AAM-4'), ('AIM-120', 'AAM-4'), ('AIM-9 Sidewinder', 'AAM-5'), ('AIM-9', 'AAM-5'))


def apply(t, g, ok, rec, dev):
    if not dev: return 'dev builds only'
    U, W, A, T, O = (t[k] for k in ('Units', 'WeaponsJson', 'AmmunitionsJson', 'TurretsJson', 'OptionsJson')); rows = lambda tab, **kw: sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])
    def unit(n): (i,) = [i for i, u in U.items() if u and (u.get('Name') or '').strip() == n]; return i
    def by(x): return x if isinstance(x, int) else min(i for i, r in T.items() if r and (r.get('Name') or '').strip() == x and rows('TurretWeaponsJson', TurretId=i))
    slots = lambda u: sorted(rows('ModificationsJson', UnitId=u), key=lambda m: (m['Order'] or 0, m['Id'])); opts = lambda u: [o for m in slots(u) for o in rows('OptionsJson', ModificationId=m['Id'])]; points = [f'Turret{i}Id' for i in range(21)]; names = lambda s: ('Id', 'Name', 'HUDName')
    made, twin, done, names_of = {}, {}, [], {}
    def mount(key):
        """(mount, weapon, round, quantity a mount) of MOUNTS"""
        if key in made: return made[key]
        src, hud, round_ = key if isinstance(key, tuple) else MOUNTS[key]; src = by(src); tw = rows('TurretWeaponsJson', TurretId=src); ok(len(tw) == 1 and not T[src]['IsDefault'], (key, 'one weapon on the mount', tw)); w = tw[0]['WeaponId']; wa = collections.Counter((r['AmmunitionId'], r['Quantity']) for r in rows('WeaponAmmunitionsJson', WeaponId=w)); a, q = wa.most_common(1)[0][0]; ok(len({x for x, _ in wa}) == 1, (key, 'one round', wa))
        if hud:
            if (w, hud) not in twin:
                twin[w, hud] = g.add('WeaponsJson', W[w], {'Name': f'PU {hud} {w}', 'HUDName': hud}), g.add('AmmunitionsJson', A[a], {'Name': f'PU {round_} {w}', 'HUDName': round_})
                nw, na = twin[w, hud]; ok(all(W[nw][k] == v for k, v in W[w].items() if k not in names(0)) and all(A[na][k] == v for k, v in A[a].items() if k not in names(0)), (key, 'every number of its parent'))
            w, a = twin[w, hud]; n = g.add('TurretsJson', T[src], {'Name': f"PU {T[src]['Name'].strip()} {hud}"}); g.add('TurretWeaponsJson', tw[0], {'TurretId': n, 'WeaponId': w}); src = n
        made[key] = src, w, a, q; return made[key]
    def link(u, key):
        m, w, a, q = mount(key)
        if not rows('TurretUnitsJson', UnitId=u, TurretId=m): g.add('TurretUnitsJson', rows('TurretUnitsJson', UnitId=u)[0], {'UnitId': u, 'TurretId': m})
        if not rows('WeaponAmmunitionsJson', UnitId=u, WeaponId=w): g.add('WeaponAmmunitionsJson', rows('WeaponAmmunitionsJson', UnitId=u)[0], {'UnitId': u, 'WeaponId': w, 'AmmunitionId': a, 'Quantity': q, 'Order': 0})
        return m
    for name, slot, like, shown, cost, where in LOADS + (LATER if any(u and u.get('Name') == 'KR KF-21EX' for u in U.values()) else []):
        u = unit(name); s = slot; ms = [m for m in slots(u) if m['UIName'] == s and any(o['UIName'] == like for o in rows('OptionsJson', ModificationId=m['Id']))]; ok(len(ms) == 1, (name, s, like, 'one slot has this choice', [(m['UIName'], [o['UIName'] for o in rows('OptionsJson', ModificationId=m['Id'])]) for m in slots(u)]))
        mine = rows('OptionsJson', ModificationId=ms[0]['Id']); src = [o for o in mine if o['UIName'] == like]
        ok(len(src) == 1 and not any(o['UIName'] == shown for o in mine), (name, s, like, [o['UIName'] for o in mine])); used = {k for o in mine for k in points if o.get(k)}; ok({f'Turret{p}Id' for p in where} <= used, (name, shown, 'weapon points this slot uses', used))
        g.add('OptionsJson', src[0], {'Name': f'PU {name} {shown}', 'UIName': shown, 'Cost': cost, 'IsDefault': False, 'Order': max(o['Order'] or 0 for o in mine) + 1, **{f'Turret{p}Id': link(u, k) for p, k in where.items()}}); done.append(f"{U[u]['HUDName']}: {shown} {cost}")
    for name, swap in RENAME.items():
        u = unit(name); to = {m: (m, swap[h], swap[h]) for m in {r['TurretId'] for r in rows('TurretUnitsJson', UnitId=u)} for x in rows('TurretWeaponsJson', TurretId=m) if (h := W[x['WeaponId']]['HUDName'].strip()) in swap}
        for o in opts(u):
            f = {k: link(u, to[o[k]]) for k in points if o.get(k) in to}
            if not f: continue
            ui = o['UIName']
            for a, b in WORDS: ui = ui.replace(a, b)
            g.put('OptionsJson', o['Id'], {**f, 'UIName': ui}); names_of[o['UIName']] = ui
        for m in to:
            for r in rows('TurretUnitsJson', UnitId=u, TurretId=m): g.remove('TurretUnitsJson', r['Id'])
        on = {x['WeaponId'] for r in rows('TurretUnitsJson', UnitId=u) for x in rows('TurretWeaponsJson', TurretId=r['TurretId'])}
        for r in rows('WeaponAmmunitionsJson', UnitId=u):
            if r['WeaponId'] not in on: g.remove('WeaponAmmunitionsJson', r['Id'])
        ok(not any(x in o['UIName'] for o in opts(u) for x in ('AIM-9', 'AIM-120')) and on == {r['WeaponId'] for r in rows('WeaponAmmunitionsJson', UnitId=u)}, (name, 'no American missile name left, every weapon has its rounds'))
    # Stinger on the Longbow's wing tips: a slot of its own, as the AH-64E has it
    u, e = unit('JP AH-64D'), unit('AH-64E Guardian'); (tips,) = [m for m in slots(e) if m['UIName'] == 'Custom_Slot_Wingtips']; ok(not any(o.get('Turret5Id') or o.get('Turret6Id') for o in opts(u)), 'wing tips free'); n = g.add('ModificationsJson', tips, {'UnitId': u, 'Name': 'PU WingtipPylons AH64DJP', 'Order': max(m['Order'] or 0 for m in slots(u)) + 1}); two = [o for o in rows('OptionsJson', ModificationId=tips['Id']) if o['UIName'] in ('Custom_Option_Empty', 'Custom_Option_4xStingerAA')]
    ok(sorted(o['UIName'] for o in two) == ['Custom_Option_4xStingerAA', 'Custom_Option_Empty'] and {two[k].get(f'Turret{i}Id') for k in (0, 1) for i in (5, 6)} >= {486}, ('AH-64E wing tips', [o['UIName'] for o in two]))
    for o in two:
        g.add('OptionsJson', o, {'ModificationId': n, 'IsDefault': o['UIName'] == 'Custom_Option_Empty'})
        for m in {o[k] for k in points if o.get(k)} - {486}:
            if not rows('TurretUnitsJson', UnitId=u, TurretId=m): g.add('TurretUnitsJson', rows('TurretUnitsJson', UnitId=u)[0], {'UnitId': u, 'TurretId': m})
    link(u, 'stinger'); done.append('AH-64DJP: 4x Stinger on the wing tips 50')
    rec['pacific_loads_1231'] = {'loads': done, 'named': names_of}; return rec['pacific_loads_1231']
