"""Italy, Osama 28 Dec 2026, 21:3x-21:40 PST (threads virgil and virgil-fable, passed on by Virgil V242-V244).

- Freccia APC (his Mech board: "1x MG42/59 7.62mm (600m)"): the card is a copy of the GTK Boxer A2 (osama_models_1228.py: wheeled 8x8, eight seats). Here its station gets the MG 42/59 alone: the M2 and
  the GMW leave. The gun is the game's vehicle MG3 (the MG 42/59 is the same gun) with the 300 m every vehicle 7.62 of the mod has, not the board's 600. Price 35: the Boxer with an M2 costs 40.
- Lagunari: "I thought we gave the lugunari the folgore with AT munitions only?" The Panzerfaust 3-IT leaves, a Folgore comes in its place with the HEAT round only. The weapon is a copy, so that the
  Folgore team keeps HEAT and HE. Ten rounds (Osama 29 Dec 02:3x: "Lagunari needs 10 shots on the Folgore"; it had the Panzerfaust's four). Price unchanged.
New rows at the end of the 'euro' block, so that no number moves."""
APC, M2, MG3V, COST = 'IT Freccia APC', 18, 708, 35
LAG, TEAM, PZF, FOLGORE, HEAT, ROUNDS = 'EU IT Lagunari', 'EU IT Folgore', 'EU Panzerfaust 3-IT', 'EU Folgore', 'EU 80mm HEAT', 4
SHOTS = 10   # Osama 29 Dec 2026 02:3x, #virgil-fable: "Lagunari needs 10 shots on the Folgore" (was four, as the Panzerfaust had)


def apply(t, g, ok, rec):
    U, W, A, T = t['Units'], t['WeaponsJson'], t['AmmunitionsJson'], t['TurretsJson']
    rows = lambda tab, **kw: sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])
    def one(tab, name): ids = [i for i, r in t[tab].items() if r and r.get('Name') == name]; ok(len(ids) == 1, (name, 'one row', ids)); return ids[0]
    # the APC
    u = one('Units', APC); m, = [m for m in rows('ModificationsJson', UnitId=u) if m['UIName'] == 'Custom_Slot_Weapon_package']; base, gmw = rows('OptionsJson', ModificationId=m['Id'])
    ok((base['Order'] or 0) < gmw['Order'] and not gmw['IsDefault'] and [r['WeaponId'] for r in rows('TurretWeaponsJson', TurretId=base['Turret0Id'])] == [M2], 'the Boxer: M2 by default, GMW as the option')
    w = g.add('WeaponsJson', W[MG3V], {'Name': 'IT MG 42/59 (MMG 7.62 MG3 Vehicles)', 'HUDName': 'MG 42/59'}); pat = rows('WeaponAmmunitionsJson', WeaponId=MG3V)[0]
    ok(A[pat['AmmunitionId']]['GroundRange'] == 300 and pat['Quantity'] > 0, 'the vehicle MG3 and its round')
    nt = g.add('TurretsJson', T[base['Turret0Id']], {'Name': 'IT MainTurret Freccia APC MG 42/59'}); g.add('TurretWeaponsJson', rows('TurretWeaponsJson', TurretId=base['Turret0Id'])[0], {'TurretId': nt, 'WeaponId': w})
    for tab in ('TurretUnitsJson', 'WeaponAmmunitionsJson'):
        old = rows(tab, UnitId=u); g.put(tab, old[0]['Id'], {'TurretId': nt} if tab == 'TurretUnitsJson' else {'WeaponId': w, 'AmmunitionId': pat['AmmunitionId'], 'Quantity': pat['Quantity'], 'Order': 0})
        for r in old[1:]: g.remove(tab, r['Id'])
    g.put('OptionsJson', base['Id'], {'Name': 'IT Freccia APC MG 42/59', 'UIName': 'MG 42/59', 'Turret0Id': nt}); g.remove('OptionsJson', gmw['Id']); g.put('Units', u, {'Cost': COST})
    ok(len(rows('TurretUnitsJson', UnitId=u)) == len(rows('WeaponAmmunitionsJson', UnitId=u)) == 1 and U[u]['InfantrySlots'] == 8, 'one station, one gun, eight seats')
    # the Lagunari
    l, team, pz, fo, heat = one('Units', LAG), one('Units', TEAM), one('WeaponsJson', PZF), one('WeaponsJson', FOLGORE), one('AmmunitionsJson', HEAT)
    (man,), (wa,) = rows('SquadMembersJson', UnitId=l, SpecialWeaponId=pz), rows('WeaponAmmunitionsJson', UnitId=l, WeaponId=pz); before = [(r['AmmunitionId'], r['Quantity']) for r in rows('WeaponAmmunitionsJson', UnitId=team, WeaponId=fo)]
    ok(len(before) == 2 and before[0][0] == heat and wa['Quantity'] == ROUNDS and U[l]['Cost'] == 60, 'the team has HEAT and HE, the squad four Panzerfaust rounds')
    nf = g.add('WeaponsJson', W[fo], {'Name': 'EU Folgore HEAT only'}); g.put('SquadMembersJson', man['Id'], {'SpecialWeaponId': nf}); sw, = rows('SquadWeaponsJson', UnitId=l, WeaponId=pz); g.put('SquadWeaponsJson', sw['Id'], {'WeaponId': nf}); g.put('WeaponAmmunitionsJson', wa['Id'], {'WeaponId': nf, 'AmmunitionId': heat, 'Order': 0, 'Quantity': SHOTS})
    ok([(r['AmmunitionId'], r['Quantity']) for r in rows('WeaponAmmunitionsJson', UnitId=team, WeaponId=fo)] == before and all(W[nf][k] == W[fo][k] for k in ('HUDName', 'HUDIcon', 'ModelFileName')), 'the team is untouched; same name, picture and tube')
    rec['osama_italy_1228'] = {'apc': {'unit': u, 'weapon': w, 'turret': nt, 'cost': COST, 'range': A[pat['AmmunitionId']]['GroundRange'], 'rounds': pat['Quantity']}, 'lagunari': {'unit': l, 'weapon': nf, 'round': heat, 'rounds': SHOTS, 'cost': U[l]['Cost']}}
    return rec['osama_italy_1228']


"""Dutch squads, Osama 28 Dec 2026, 21:46 and 21:47 (V248, V249): "can y ou replace the Spike SR with the Enforcer missiles on the Verkenners and NLMARSOF", "remove spikes from Marineiers".
NLMARSOF 80 points: Osama 29 Dec 2026 02:41 ("NLMARSOF should be 80 pts").
Prices: a Spike SR and an Enforcer with four missiles are worth the same 5 points here, so the first two keep theirs; the Mariniers lose two Spike SR,
one of the two men takes a Minimi Para, and the FN MAG gunner too (22:17: "actually it gets 2 more but remove the FN MAG", V270): 95 -> 90 (two Spike SR -10, a machine gun for a rifle +5)."""
SPIKE, ENFORCER, Q = 'ATGM SpikeSR Disposable', 'EU Enforcer', 4
DUTCH = {'EU NL Verkenners': (65, 65, 1, True), 'EU NL MARSOF': (120, 80, 1, True), 'EU NL Mariniers': (95, 90, 2, False)}   # Name: (price before, now, men with a Spike SR, Enforcer in its place)


def dutch(t, g, ok, rec):
    U, W = t['Units'], t['WeaponsJson']; rows = lambda tab, **kw: sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id']); out = {}
    def one(tab, name): ids = [i for i, r in t[tab].items() if r and (r.get('Name') or '').strip() == name]; ok(len(ids) == 1, (name, 'one row', ids)); return ids[0]
    s, e = one('WeaponsJson', SPIKE), one('WeaponsJson', ENFORCER); pat, = rows('WeaponAmmunitionsJson', UnitId=one('Units', 'EU DE Kampfschwimmer'), WeaponId=e); ok(pat['Quantity'] == Q, 'the Enforcer of the Kampfschwimmer: one tube, four missiles')
    last = min(r['DeathPriority'] for r in rows('SquadMembersJson', SpecialWeaponId=e))
    for name, (was, now, men, swap) in DUTCH.items():
        u = one('Units', name); m = rows('SquadMembersJson', UnitId=u, SpecialWeaponId=s); (wa,), (sw,) = rows('WeaponAmmunitionsJson', UnitId=u, WeaponId=s), rows('SquadWeaponsJson', UnitId=u, WeaponId=s); ok(len(m) == men and U[u]['Cost'] == was, (name, 'as in dev.11', len(m), U[u]['Cost']))
        for r in m: g.put('SquadMembersJson', r['Id'], {'SpecialWeaponId': e, 'DeathPriority': last} if swap else {'SpecialWeaponId': 0, 'DeathPriority': 4})   # the Enforcer's man as in the Kampfschwimmer; a man without a special weapon is a rifleman
        if swap: g.put('WeaponAmmunitionsJson', wa['Id'], {'WeaponId': e, 'AmmunitionId': pat['AmmunitionId'], 'Quantity': Q}); g.put('SquadWeaponsJson', sw['Id'], {'WeaponId': e})
        else:
            g.remove('WeaponAmmunitionsJson', wa['Id']); g.remove('SquadWeaponsJson', sw['Id'])
        if name == 'EU NL Mariniers':
            all_ = rows('SquadMembersJson', UnitId=u); (mini,), (mag,) = ({r['PrimaryWeaponId'] for r in all_ if W[r['PrimaryWeaponId']]['HUDName'] == x} for x in ('Minimi Para', 'FN MAG')); gun, = [r for r in all_ if r['PrimaryWeaponId'] == mag]
            for r in (m[0], gun): g.put('SquadMembersJson', r['Id'], {'PrimaryWeaponId': mini, 'DeathPriority': 2})
            for tab in ('WeaponAmmunitionsJson', 'SquadWeaponsJson'):
                for r in rows(tab, UnitId=u, WeaponId=mag): g.remove(tab, r['Id'])
            ok(sum(r['PrimaryWeaponId'] == mini for r in rows('SquadMembersJson', UnitId=u)) == 3 and len(rows('SquadMembersJson', UnitId=u)) == 7, 'the Mariniers: seven men, three Minimi Para')
        for n, r in enumerate(sorted(rows('SquadWeaponsJson', UnitId=u), key=lambda r: r['Order'])):
            if r['Order'] != n: g.put('SquadWeaponsJson', r['Id'], {'Order': n})
        if was != now: g.put('Units', u, {'Cost': now})
        out[name] = {'unit': u, 'cost': now, 'men': [[W[r['PrimaryWeaponId']]['HUDName'], W[r['SpecialWeaponId']]['HUDName'] if r['SpecialWeaponId'] else None, r['DeathPriority']] for r in rows('SquadMembersJson', UnitId=u)]}
    rec['osama_dutch_1228'] = out; return out


def martlet(t, g, ok, rec):
    """Osama 28 Dec 2026, 21:49: "MARTLETS DONT SHOOT INFANTRY". TargetType bits: 1 ground position, 2 infantry, 4 vehicle, 8 helicopter, 16 plane, 32 ship. The foot missile loses 1 and 2 (47 -> 44); the Wildcat's (60) never had them."""
    A = t['AmmunitionsJson']; m = {i: r for i, r in A.items() if r and r.get('HUDName') == 'Martlet'}; foot, = [i for i, r in m.items() if r['Name'] == 'EU Martlet']; ok(len(m) == 2 and A[foot]['TargetType'] == 47, ('the two Martlets', {i: r['TargetType'] for i, r in m.items()}))
    g.put('AmmunitionsJson', foot, {'TargetType': 44}); ok(not any(A[i]['TargetType'] & 3 for i in m), 'no Martlet picks infantry or a ground position'); rec['osama_martlet_1228'] = {i: A[i]['TargetType'] for i in m}; return rec['osama_martlet_1228']
