"""Special Forces Support Group and the Jackals, Osama 28 Dec 2026, 21:49 PST: "I want to rework this unit, give it 8 people, all L403A1, 6x NLAW and 1 Martlet launcher with 4 rounds, Jackals can hld 8 people" (V251).
Nine men with L119A2, two GPMG, an L129A1, a Carl Gustaf and two NLAW become eight men with the L403A1 of the Rangers: six carry an NLAW each, one the Martlet launcher of the SAS team with four rounds (rounds are counted
per squad, so the weapon is the same row), one the rifle only. Men are lost in the order of the table in eurocorp_infantry_1224.py: rifle 4, NLAW 3, Martlet last.
Price 110 -> 105, measured on his 90 for the SAS Sabre Troop (below): eight elite men 55, an NLAW 5, a machine gun 5, a Martlet launcher with four rounds 20. The Rangers (90) fit the same sum.
Both Jackals: 6 -> 8 seats, and every squad of the SAS spec with eight men or less may ride in them, as before by the number of seats."""
SFSG, SPEC, COST, SEATS, JACKALS = 'EU UK SFSG', 91, (110, 105), (6, 8), ('TEST UK Jackal 2 MWMIK', 'UK Jackal 2 HMG')
GUN, NLAW, MARTLET = 'EU L403A1', 'EU NLAW', 'EU Martlet LMM'
LOAD = [(MARTLET, 1, 1), (NLAW, 4, 3), (None, 3, 4)]   # special weapon, men, death priority; four NLAW since 30 Dec 2026 01:09 ("SAS Mobility 4 NLAW"), six until then


def apply(t, g, ok, rec):
    U, W = t['Units'], t['WeaponsJson']; rows = lambda tab, **kw: sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])
    def one(tab, name): ids = [i for i, r in t[tab].items() if r and (r.get('Name') or '').strip() == name]; ok(len(ids) == 1, (name, 'one row', ids)); return ids[0]
    u, gun, wid = one('Units', SFSG), one('WeaponsJson', GUN), {n: one('WeaponsJson', n) for n in (NLAW, MARTLET)}; men = rows('SquadMembersJson', UnitId=u); ok(len(men) == 9 and U[u]['Cost'] == COST[0], (SFSG, 'as in dev.11', len(men), U[u]['Cost']))
    plan = [(wid.get(s, 0), p) for s, n, p in LOAD for _ in range(n)]; ok(len(plan) == 8, 'eight men')
    for r, (s, p) in zip(men, plan): g.put('SquadMembersJson', r['Id'], {'PrimaryWeaponId': gun, 'SpecialWeaponId': s, 'DeathPriority': p})
    for r in men[8:]: g.remove('SquadMembersJson', r['Id'])
    arm = rows('UnitArmorsJson', UnitId=u); eight = 272; ok(len(arm) == 1 and t['ArmorsJson'][eight]['Name'] == 'Armor Infantry Elite 8Men' and t['ArmorsJson'][arm[0]['ArmorId']]['Name'] == 'Armor Infantry Elite 9Men' and t['ArmorsJson'][eight]['MaxHealthPoints'] == 40, 'elite armour for nine men, 45 HP'); g.put('UnitArmorsJson', arm[0]['Id'], {'ArmorId': eight})   # the row of the base game, 5 HP a man: 40
    src = {gun: rows('WeaponAmmunitionsJson', UnitId=one('Units', 'EU UK Rangers'), WeaponId=gun), wid[NLAW]: rows('WeaponAmmunitionsJson', UnitId=u, WeaponId=wid[NLAW]), wid[MARTLET]: rows('WeaponAmmunitionsJson', UnitId=one('Units', 'EU UK SAS Fire Team'), WeaponId=wid[MARTLET])}
    ok(all(len(x) == 1 for x in src.values()), 'one round for each weapon'); new = [{k: v for k, v in {**src[w][0], 'UnitId': u, **({'Quantity': 4} if w == wid[MARTLET] else {})}.items() if k != 'Id'} for w in (gun, wid[MARTLET], wid[NLAW])]
    for tab, want in (('WeaponAmmunitionsJson', new), ('SquadWeaponsJson', [{'WeaponId': w, 'Order': n} for n, w in enumerate((gun, wid[MARTLET], wid[NLAW]))])):
        old = rows(tab, UnitId=u); ok(len(old) == 5, (tab, len(old)))
        for r, d in zip(old, want): g.put(tab, r['Id'], d)
        for r in old[3:]: g.remove(tab, r['Id'])
    g.put('Units', u, {'Cost': COST[1]}); ride = {}
    for name in JACKALS:
        j = one('Units', name); ok(U[j]['InfantrySlots'] == SEATS[0], (name, 'seats')); g.put('Units', j, {'InfantrySlots': SEATS[1]}); have = {r['SpecializationAvailabilityId'] for r in rows('TransportAvailabilitiesJson', UnitId=j)}; pat = rows('TransportAvailabilitiesJson', UnitId=j)[0]
        for c in rows('SpecializationAvailabilitiesJson', SpecializationId=SPEC):
            n = len(rows('SquadMembersJson', UnitId=c['UnitId'])) if U[c['UnitId']]['Type'] == 2 else 0
            if 0 < n <= SEATS[1] and c['Id'] not in have: g.add('TransportAvailabilitiesJson', pat, {'UnitId': j, 'SpecializationAvailabilityId': c['Id']}); ride.setdefault(U[j]['HUDName'], []).append(U[c['UnitId']]['HUDName'])
    rec['osama_sfsg_1228'] = {'unit': u, 'men': [[W[r['PrimaryWeaponId']]['HUDName'], W[r['SpecialWeaponId']]['HUDName'] if r['SpecialWeaponId'] else None, r['DeathPriority']] for r in rows('SquadMembersJson', UnitId=u)],
        'rounds': {W[r['WeaponId']]['HUDName']: r['Quantity'] for r in rows('WeaponAmmunitionsJson', UnitId=u)}, 'cost': U[u]['Cost'], 'hp': t['ArmorsJson'][eight]['MaxHealthPoints'], 'new rides of the Jackals': ride}; return rec['osama_sfsg_1228']


"""Osama 28 Dec 2026, 21:51 to 21:52 (V252). "Rename it to like some other SAS team (real life, something meant to go back of the lines and disrupt enemies)": the group is shown as SAS Mobility Troop, the vehicle-borne troop of a
Sabre Squadron; its number and internal name stay. "Gurkha's swap NLAW for Carl Gustav": two NLAW leave, one Carl Gustaf M4 with six rounds (as every squad that has it). "pathfinders 4x NLAW": one on each man, the marksman too; three since 30 Dec 2026 01:04 ("pathfinders 3x NLAW"): the marksman has none, the price stays.
21:52 to 21:53 (V253): "Gurkha gets 3x L7A2 GPMG", "Parachute Regiment, 3x FN Evolys, not 1, NLAW replaced with Carl Gustav 6 rounds", "FN evolys is a top tier mg by the way".
21:54 (V254): "SAS Sabre troop need 4 NLAW, replace 2 L119A2 with 2 more RM338", "SAS Sabre troop should be 90 pts": his price.
Prices: an NLAW is 5 points, a machine gun in place of a rifle 5, a Carl Gustaf 15. Gurkhas 75 -> 90, Pathfinders 65 -> 80, Paras 70 -> 85."""
TROOP, TEXT = 'SAS Mobility Troop', 'The vehicle-borne troop of an SAS Sabre Squadron: long patrols and raids behind enemy lines.\\nEight men with L403A1, four NLAW and a Martlet launcher.'
GURKHAS, PATHFINDERS = ('EU UK Gurkhas', 75, 90), ('EU UK Pathfinders', 65, 80)
SABRE = ('EU UK SAS Sabre', 120, 90)
PARAS, EVOLYS = ('EU UK Paras', 70, 85), (360, 368)   # damage a shot 2.4 -> 3.1, 300 m


def uk(t, g, ok, rec):
    U, W = t['Units'], t['WeaponsJson']; rows = lambda tab, **kw: sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])
    def one(tab, name): ids = [i for i, r in t[tab].items() if r and (r.get('Name') or '').strip() == name]; ok(len(ids) == 1, (name, 'one row', ids)); return ids[0]
    u = one('Units', SFSG); ok(not any(r and r.get('HUDName') == TROOP for r in U.values()), 'name free'); g.put('Units', u, {'HUDName': TROOP, 'Description': TEXT}); nlaw = one('WeaponsJson', NLAW)
    a = one('Units', GURKHAS[0]); mars = one('Units', 'EU NL MARSOF'); cg = [r for r in rows('WeaponAmmunitionsJson', UnitId=mars) if W[r['WeaponId']]['HUDName'] == 'Carl Gustaf M4'][0]; ok(cg['Quantity'] == 6 and W[cg['WeaponId']]['Type'] == 62, 'the Carl Gustaf M4: reusable, six rounds')
    m = rows('SquadMembersJson', UnitId=a, SpecialWeaponId=nlaw); ok(len(m) == 2 and U[a]['Cost'] == GURKHAS[1], 'two NLAW on the Gurkhas'); g.put('SquadMembersJson', m[0]['Id'], {'SpecialWeaponId': cg['WeaponId'], 'DeathPriority': 1}); g.put('SquadMembersJson', m[1]['Id'], {'SpecialWeaponId': 0, 'DeathPriority': 4})
    g.put('SquadWeaponsJson', rows('SquadWeaponsJson', UnitId=a, WeaponId=nlaw)[0]['Id'], {'WeaponId': cg['WeaponId']}); g.put('WeaponAmmunitionsJson', rows('WeaponAmmunitionsJson', UnitId=a, WeaponId=nlaw)[0]['Id'], {'WeaponId': cg['WeaponId'], 'AmmunitionId': cg['AmmunitionId'], 'Quantity': 6}); g.put('Units', a, {'Cost': GURKHAS[2]})
    plain = [r for r in rows('SquadMembersJson', UnitId=a) if not r['SpecialWeaponId'] and W[r['PrimaryWeaponId']]['Name'] == 'EU L85A3']; l7 = one('WeaponsJson', 'EU L7A2 GPMG'); ok(len(plain) == 5, ('riflemen of the Gurkhas', len(plain)))
    for r in plain[-2:]: g.put('SquadMembersJson', r['Id'], {'PrimaryWeaponId': l7, 'DeathPriority': 2})
    q = one('Units', PARAS[0]); men = rows('SquadMembersJson', UnitId=q); ev = one('WeaponsJson', 'EU FN Evolys'); dmr = [r for r in men if W[r['PrimaryWeaponId']]['HUDName'] == 'L129A1']; m = [r for r in men if r['SpecialWeaponId'] == nlaw]; ok(len(men) == 8 and len(dmr) == len(m) == 2 and U[q]['Cost'] == PARAS[1], 'the Paras as in dev.11')
    g.put('SquadMembersJson', m[0]['Id'], {'SpecialWeaponId': cg['WeaponId'], 'DeathPriority': 1})
    for r in (m[1], dmr[0]): g.put('SquadMembersJson', r['Id'], {'PrimaryWeaponId': ev, 'SpecialWeaponId': 0, 'DeathPriority': 2})
    g.put('SquadWeaponsJson', rows('SquadWeaponsJson', UnitId=q, WeaponId=nlaw)[0]['Id'], {'WeaponId': cg['WeaponId']}); g.put('WeaponAmmunitionsJson', rows('WeaponAmmunitionsJson', UnitId=q, WeaponId=nlaw)[0]['Id'], {'WeaponId': cg['WeaponId'], 'AmmunitionId': cg['AmmunitionId'], 'Quantity': 6}); g.put('Units', q, {'Cost': PARAS[2]})
    A = t['AmmunitionsJson']; ok([A[i]['Name'] for i in EVOLYS] == ['InfBullet 5.56x45 Autorifle T2', 'InfBullet 5.56x45 Autorifle T3'], 'the rows of the 5.56 mm squad machine guns'); fn = rows('WeaponAmmunitionsJson', WeaponId=ev); ok({r['AmmunitionId'] for r in fn} == {EVOLYS[0]}, 'the Evolys fires T2')
    for r in fn: g.put('WeaponAmmunitionsJson', r['Id'], {'AmmunitionId': EVOLYS[1]})
    b = one('Units', SABRE[0]); men = rows('SquadMembersJson', UnitId=b); rm = one('WeaponsJson', 'EU RM338'); rifle = [r for r in men if W[r['PrimaryWeaponId']]['HUDName'] == 'L119A2']; free = [r for r in rifle if not r['SpecialWeaponId']]; ok(len(men) == 8 and len(rifle) == 6 and len(free) == 4 and U[b]['Cost'] == SABRE[1], 'the Sabre Troop as in dev.11')
    for r in free[:2]: g.put('SquadMembersJson', r['Id'], {'SpecialWeaponId': nlaw, 'DeathPriority': 3})
    for r in free[2:]: g.put('SquadMembersJson', r['Id'], {'PrimaryWeaponId': rm, 'DeathPriority': 2})
    g.put('Units', b, {'Cost': SABRE[2]})
    p = one('Units', PATHFINDERS[0]); men = rows('SquadMembersJson', UnitId=p); ok(len(men) == 4 and U[p]['Cost'] == PATHFINDERS[1], 'four Pathfinders')
    for r in men:
        if not r['SpecialWeaponId'] and W[r['PrimaryWeaponId']]['HUDName'] == 'L119A2': g.put('SquadMembersJson', r['Id'], {'SpecialWeaponId': nlaw, 'DeathPriority': min(3, r['DeathPriority'])})
    ok(sum(r['SpecialWeaponId'] == nlaw for r in rows('SquadMembersJson', UnitId=p)) == 3, 'three NLAW on the Pathfinders')
    g.put('Units', p, {'Cost': PATHFINDERS[2]}); show = lambda i: {'unit': i, 'cost': U[i]['Cost'], 'men': [[W[r['PrimaryWeaponId']]['HUDName'], W[r['SpecialWeaponId']]['HUDName'] if r['SpecialWeaponId'] else None, r['DeathPriority']] for r in rows('SquadMembersJson', UnitId=i)]}
    rec['osama_uk_infantry_1228'] = {'troop': [u, U[u]['HUDName']], 'gurkhas': show(a), 'pathfinders': show(p), 'paras': show(q), 'sabre': show(b), 'evolys': [U[r['UnitId']]['HUDName'] for r in fn]}; return rec['osama_uk_infantry_1228']
