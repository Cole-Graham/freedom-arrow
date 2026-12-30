"""Orders of Osama, 29 Dec 2026, 02:49 to 02:58 PST (#virgil-fable), read from his Armory on 1.0.0-dev.12:
"I need you to combine the F-16 loadouts so they match the new loadout system. basically just combine the common weapons between pylons and create a loadout with all
the combinations"; "why are we stuck with this piece of shit cv90 model use the vanilla one???"; "NLMAR SOF and Mariniers (maybe call the Korps Mariniers) should be 8 man";
"Kustenein should be 7 man"; "actually L403A1 is fine, leave it as is, we just make it 500m range and keep it on the SAS mobility"; "ranger regiment gets 6 NLAW";
"Gurkhas should be 75 pts"; "drop 1 L403 from the SAS mobility troop and give them a L129A2".

Both steps run last in the 'euro' block: before the option numbers are checked, and before the batch takes the squad rate table of the disposable launchers.
early():
- F-16AM MLU and F-16C Block 52 (the two Dutch copies of the F-16V and F-16C, osama_nl_f16_1228): their three pylon slots become the one 'Weapon package' slot every
  other European plane has. A package is the base game's own pylon options put together: the same turrets on the same stations, and the price is the sum of the options'
  prices, so a load costs what it costs on the American card. Every combination would be 180 and 240 entries; the list holds eleven a card (the most one slot of the
  base game shows): three air-to-air loads, and for every strike weapon a full load on both pylon pairs with two Sidewinders, and a half load with four AMRAAM.
  The ECM and designation pod slots stay. The lines of the old slots and options in mod/option-ids.json are marked 'gone: '.
- CV9035NL: the card stood on the base game's hidden early CV-9035 (unit 443, body BALT_CR9037, not shown in the Armory). It becomes an exact copy of the CV-9035 the
  game ships (DLC2 CV-9035, 498): body, Mk.III turret, the Mk.IV turret with two Spike LR and the APS as an upgrade, the armour kit, 70 / 55 / 35 km/h, eight seats, 70 points.
  The Dutch name of its machine gun (FN MAG) comes back at the end of the batch (euro_vehicle_weapons_1229.UNITS).
squads():
- Korps Mariniers (was Mariniers) and NLMARSOF: an eighth man with the HK 416A5. Küsteneinsatzkräfte: seven men, one rifleman leaves. Armour rows of the new size
  (5 HP a man, same value). Prices stay (90, 80, 55). Every squad of the spec rides the vehicles of nlde_marines_1227.RIDES that have a seat for each man.
- L403A1: its own round, the copy of the round it fired with 250 m (500 on the card) instead of 200 (400). Damage as it was.
- SAS Mobility Troop: a man without an NLAW carries the L129A2 (as the Sabre Troop's marksman: 100 rounds). Ranger Regiment: six NLAW (rifleman, machine gunner and
  marksman carry one too). Royal Gurkha Rifles 90 -> 75 points.
air(), called by early() (Osama 03:00 to 03:03: "surely the Typhoon F2 and Harrier have SEAD loadouts?", "F-35A for SAS should get the big pavewayts the 2000lb bombs just
like the US F-35A right?", "also F-35's in other countries should be named like RAF F-35A", "UK's would be RAF F-35A"):
- RAF F-35A: 'Heavy strike (Paveway III)', one 2000 lb bomb in each bay as on the American card. The Paveway III is the British name of the GBU-24: weapon, round and
  pylon are exact copies of the mod's GBU-24 rows (themselves the base game's GBU-56). 120 = two 2000 lb guided bombs 60 + two Meteor 60 (euro_packages_1225.PRICE).
- Typhoon F2 and Harrier GR9A: SEAD loads with the ALARM, the Royal Air Force's anti-radar missile (in the mod an exact copy of the base game's HARM). A what-if: in
  service only the Tornado carried it, and that card left the spec on 28 Dec. Typhoon F2 two (100) or four (120), Harrier two (65), by the same price table.
  03:26 "just make the Harrier the SEAD plane": the Harrier GR9A gets a heavy load too, four ALARM and two Sidewinders (85). The Tornado GR4 came back a minute later
  (osama_units_out_1228.py) and has its own two ALARM loads (euro_packages_1225.py).
- Names by air force: RAF F-35A, RAF F-35B, RNLAF F-35A. The two F-35B of the Blue Dragon spec keep their names.
Nothing here has been seen in the game."""
import osama_mars_1228
FIELDS = [f'Turret{i}Id' for i in range(21)]
EMPTY, PACKAGE, SPEC = 160, 'Custom_Slot_Weapon_package', 92
SLOTS = ('Custom_Slot_Inner_pylons', 'Custom_Slot_Middle_pylons', 'Custom_Slot_Outer_pylons')
FUEL, A9, A120, A120X4, MIX = 'Custom_Option_2xFuel', '2x AIM-9 Sidewinder', '2x AIM-120 AMRAAM', '4x AIM-120 AMRAAM', '2x AIM-9, 2x AIM-120'
SDB, G54, G56, JSOW = '8x GBU-53 StormBreaker', '4x GBU-54 LJDAM 500lb', '2x GBU-56 LJDAM 2000lb', '2x AGM-154 JSOW 1000lb'
MK82, SNAKE, MK84, CBU6, CBU4, MAV2, MAV6 = '6x Mk.82 500lb', '6x Mk.82 SnakeEye', '2x Mk.84 2000lb', '6x CBU Rockeye 500lb', '4x CBU Rockeye 500lb', '2x AGM-65 Maverick', '6x AGM-65 Maverick'
CAP = [('Light CAP (AIM-120)', FUEL, A9, MIX, 90), ('CAP (AIM-120)', FUEL, A120, MIX, 100), ('Heavy CAP (AIM-120)', FUEL, A120, A120X4, 115)]
# card: (package, option of the inner pylons, of the middle pylons, of the outer pylons and wingtips, price = the three options added up)
F16 = {
    'NL F-16AM': CAP + [
        ('Multirole (AIM-120, GBU-53)', SDB, A120, A120, 100), ('Heavy strike (GBU-53)', SDB, SDB, A9, 85),
        ('Multirole (AIM-120, GBU-54)', G54, A120, A120, 120), ('Heavy strike (GBU-54)', G54, G54, A9, 125),
        ('Multirole (AIM-120, GBU-56)', G56, A120, A120, 170), ('Heavy strike (GBU-56)', G56, G56, A9, 225),
        ('Multirole (AIM-120, AGM-154)', JSOW, A120, A120, 160), ('Anti-armor (AGM-154)', JSOW, JSOW, A9, 205)],
    'NL F-16C Block 52': CAP + [
        ('Multirole (AIM-120, Mk.82)', MK82, A120, A120, 115), ('Heavy strike (Mk.82)', MK82, MK82, A9, 115), ('Heavy strike (Mk.82 Snakeye)', SNAKE, SNAKE, A9, 145),
        ('Multirole (AIM-120, Mk.84)', MK84, A120, A120, 150), ('Heavy strike (Mk.84)', MK84, MK84, A9, 185), ('Anti-armor (CBU-78)', CBU6, CBU4, A9, 165),
        ('Multirole (AIM-120, AGM-65)', FUEL, MAV2, A120X4, 130), ('Anti-armor (AGM-65)', FUEL, MAV6, A9, 145)],
}
AIR = (FUEL, A9, A120)
RENAME = {'UK F-35A Lightning': ('F-35A Lightning', 'RAF F-35A'), 'UK F-35B Lightning': ('F-35B Lightning', 'RAF F-35B'), 'NLDE F-35A Lightning II': ('F-35A Lightning II', 'RNLAF F-35A')}
GBU24, PW3_TURRET, PW3, PW3_ROUND, ALARM = 'EU PylonTurret GBU56 x1 GBU-24', 'UK PylonTurret GBU56 x1 Paveway III', 'Paveway III', 'Paveway III 2000lb', 'EU PylonTurret HARM ALARM'
# card, package, the package it is made from, the stations that change, what hangs there, picture, price: (family, rounds) of euro_packages_1225.PRICE, placed behind its source (else last)
MORE = [('UK F-35A Lightning', 'Heavy strike (Paveway III)', 'Light strike (Paveway IV)', (1, 2), 'pw3', 'GBU56', (('lgb2000', 2), ('meteor', 2)), True),
        ('UK Typhoon F2', 'Light SEAD (ALARM)', 'Light CAP (AIM-120)', (3, 4), 'alarm', 'AGM88_HARM', (('arm', 2), ('amraam', 2), ('ir', 2)), False),
        ('UK Typhoon F2', 'Heavy SEAD (ALARM)', 'Heavy CAP (AIM-120)', (1, 2, 3, 4), 'alarm', 'AGM88_HARM', (('arm', 4), ('amraam', 2), ('ir', 2)), False),
        ('UK Harrier GR9A', 'Light SEAD (ALARM)', 'Anti-armor (AGM-65 Maverick)', (1, 2), 'alarm', 'AGM88_HARM', (('arm', 2), ('ir', 2)), False),
        # Osama 03:26: "just make the Harrier the SEAD plane": a second load with four ALARM on the inner and middle pylons, Sidewinders outside
        ('UK Harrier GR9A', 'Heavy SEAD (ALARM)', 'Anti-armor (AGM-65 Maverick)', (1, 2, 3, 4), 'alarm', 'AGM88_HARM', (('arm', 4), ('ir', 2)), False)]
# squad: (men before, men now, the rifle of the man who comes or goes, armour value)
MEN = {'EU NL Mariniers': (7, 8, 'HK 416A5', 8), 'EU NL MARSOF': (7, 8, 'HK 416A5', 10), 'EU DE Kuesteneinsatz': (8, 7, 'G95A1', 6)}
HUD = {'EU NL Mariniers': ('Mariniers', 'Korps Mariniers')}
COST = {}   # the Gurkhas' 75 points are in CARDS (eurocorp_infantry_1224.py) since their rework of 30 Dec 2026
L403_RANGE = (200.0, 250.0)   # stored; the card shows twice that


def _rows(t):
    return lambda tab, **kw: sorted([r for r in t[tab].values() if r and all(r.get(k) == v for k, v in kw.items())], key=lambda r: r['Id'])


def early(t, g, ok, rec):
    U, O, W = t['Units'], t['OptionsJson'], t['WeaponsJson']; rows = _rows(t)
    def unit(n): ids = [i for i, r in U.items() if r and r.get('Name') == n]; ok(len(ids) == 1, (n, 'one unit', ids)); return ids[0]
    out = {'gone': []}
    for name, packs in F16.items():
        u = unit(name); slot = {m['UIName']: m for m in rows('ModificationsJson', UnitId=u)}
        ok(all(s in slot for s in SLOTS) and PACKAGE not in slot, (name, 'three pylon slots', sorted(slot)))
        opt = {s: {o['UIName']: o for o in rows('OptionsJson', ModificationId=slot[s]['Id'])} for s in SLOTS}
        base = {o['MobilityId'] for o in opt[SLOTS[0]].values() if o['UIName'] != FUEL}; ok(len(base) == 1 and all(base), (name, 'one flight row without tanks', base)); base, = base
        old = {o[k] for s in SLOTS for o in opt[s].values() for k in FIELDS if o.get(k)}
        nm = g.add('ModificationsJson', slot[SLOTS[2]], {'UnitId': u, 'Name': f'Weapon package {name}', 'UIName': PACKAGE, 'Order': 0}); used, res = {EMPTY}, {}
        ok(len(packs) == len({p[0] for p in packs}) <= 11, (name, 'package names differ, eleven at most'))
        for n, (ui, *parts, price) in enumerate(packs):
            f = {**{k: 0 for k in FIELDS}, **{f'Turret{i}Id': EMPTY for i in range(1, 9)}}; cost, mob, picture = 0, base, 'AMRAAM_MISSILE'
            for s, x in zip(SLOTS, parts):
                ok(x in opt[s], (name, ui, 'the pylon option is there', s, x, sorted(opt[s]))); o = opt[s][x]; cost += o['Cost']
                f.update({k: o[k] for k in FIELDS if o.get(k)})
                if s == SLOTS[0]: mob = o['MobilityId']
                if x not in AIR and picture == 'AMRAAM_MISSILE': picture = o['OptionPicture']
            ok(cost == price, (name, ui, 'the price is the three options added up', cost, price))
            g.add('OptionsJson', opt[SLOTS[0]][FUEL], {**f, 'ModificationId': nm, 'Name': f'{name} {ui}', 'UIName': ui, 'Cost': cost, 'OptionPicture': picture, 'MobilityId': mob, 'IsDefault': n == 0, 'Order': n})
            used |= set(f.values()); res[ui] = cost
        for s in SLOTS:
            for o in opt[s].values(): out['gone'].append(f"{name} | {slot[s]['Name']} | {o['Name']}"); g.remove('OptionsJson', o['Id'])
            out['gone'].append(f"{name} | {slot[s]['Name']}"); g.remove('ModificationsJson', slot[s]['Id'])
        for n, m in enumerate(sorted((m for m in rows('ModificationsJson', UnitId=u) if m['Id'] != nm), key=lambda m: m['Order']), 1): g.put('ModificationsJson', m['Id'], {'Order': n})
        for r in rows('TurretUnitsJson', UnitId=u):   # a pylon no package hangs leaves the card
            if r['TurretId'] in old - used: g.remove('TurretUnitsJson', r['Id'])
        mounted = {x['WeaponId'] for r in rows('TurretUnitsJson', UnitId=u) for x in rows('TurretWeaponsJson', TurretId=r['TurretId'])}
        for r in rows('WeaponAmmunitionsJson', UnitId=u):
            if r['WeaponId'] not in mounted: g.remove('WeaponAmmunitionsJson', r['Id'])
        ok(mounted == {r['WeaponId'] for r in rows('WeaponAmmunitionsJson', UnitId=u)}, (name, 'every weapon has its rounds'))
        out[U[u]['HUDName']] = {'unit': u, 'packages': res, 'weapons': sorted(W[w]['HUDName'].strip() for w in mounted)}
    cv = osama_mars_1228.clone(t, g, ok, 'DLC2 CV-9035', 'NL CV9035NL', 'CV9035NL', SPEC, into='NL CV9035NL'); u = cv['unit']
    ok(U[u]['ModelFileName'] == 'DLC2_CV9035' and U[u]['InfantrySlots'] == 8 and U[u]['ContentMembership'] == -1 and U[u]['CountryId'] == 5 and U[u]['DisplayInArmory'], ('CV9035NL on the shipped CV-9035', U[u]['ModelFileName']))
    out['CV9035NL'] = cv; out['air'] = air(t, g, ok); rec['osama_nl_orders_1229'] = out
    return {k: v for k, v in out.items() if k != 'gone'}


def air(t, g, ok):
    from euro_packages_1225 import PRICE
    U, T, W, A = t['Units'], t['TurretsJson'], t['WeaponsJson'], t['AmmunitionsJson']; rows = _rows(t)
    def one(tab, name): ids = [i for i, r in t[tab].items() if r and (r.get('Name') or '').strip() == name]; ok(len(ids) == 1, (name, 'one row in', tab, ids)); return ids[0]
    src = one('TurretsJson', GBU24); link, = rows('TurretWeaponsJson', TurretId=src); w0 = link['WeaponId']; wa0 = rows('WeaponAmmunitionsJson', WeaponId=w0); ok(wa0 and W[w0]['MagazineSize'] == 1, ('GBU-24', 'a carrier to copy the round line from'))
    a0 = wa0[0]['AmmunitionId']; na = g.add('AmmunitionsJson', A[a0], {'Name': f"UK Paveway III ({A[a0]['Name'].strip()})", 'HUDName': PW3_ROUND})
    nw = g.add('WeaponsJson', W[w0], {'Name': f"UK Paveway III x1 ({W[w0]['Name'].strip()})", 'HUDName': PW3}); nt = g.add('TurretsJson', T[src], {'Name': PW3_TURRET}); g.add('TurretWeaponsJson', link, {'TurretId': nt, 'WeaponId': nw})
    alarm = one('TurretsJson', ALARM); la, = rows('TurretWeaponsJson', TurretId=alarm); wal = la['WeaponId']; waa = rows('WeaponAmmunitionsJson', WeaponId=wal); ok(waa and W[wal]['HUDName'] == 'ALARM', ('ALARM', 'a carrier to copy the round line from'))
    store = {'pw3': (nt, nw, {**wa0[0], 'AmmunitionId': na}), 'alarm': (alarm, wal, waa[0])}; out = {'packages': {}, 'names': {}}
    for name, ui, base, stations, key, picture, price, behind in MORE:
        u = one('Units', name); m, = [m for m in rows('ModificationsJson', UnitId=u) if m['UIName'] == PACKAGE]; opts = rows('OptionsJson', ModificationId=m['Id'])
        b = [o for o in opts if o['UIName'] == base]; ok(len(b) == 1 and ui not in [o['UIName'] for o in opts], (name, ui, 'made from', base)); b, = b; tid, w, wa = store[key]
        ok(all(q in PRICE[f] for f, q in price), (name, ui, 'prices', price)); cost = sum(PRICE[f][q] for f, q in price)
        order = (b['Order'] or 0) + 1 if behind else max(o['Order'] or 0 for o in opts) + 1
        for o in opts:
            if (o['Order'] or 0) >= order: g.put('OptionsJson', o['Id'], {'Order': o['Order'] + 1})
        g.add('OptionsJson', b, {**{f'Turret{i}Id': tid for i in stations}, 'ModificationId': m['Id'], 'Name': f'EU {name} {ui}', 'UIName': ui, 'Cost': cost, 'OptionPicture': picture, 'IsDefault': False, 'Order': order})
        if not rows('TurretUnitsJson', UnitId=u, TurretId=tid): g.add('TurretUnitsJson', rows('TurretUnitsJson', UnitId=u)[-1], {'UnitId': u, 'TurretId': tid})
        if not rows('WeaponAmmunitionsJson', UnitId=u, WeaponId=w): g.add('WeaponAmmunitionsJson', wa, {'UnitId': u, 'WeaponId': w})
        out['packages'][f'{name}: {ui}'] = cost
    for name, (was, now) in RENAME.items():
        u = one('Units', name); ok(U[u]['HUDName'] == was, (name, 'name before', U[u]['HUDName'])); g.put('Units', u, {'HUDName': now}); out['names'][was] = now
    return out


def squads(t, g, ok, rec):
    U, W, A, AR = t['Units'], t['WeaponsJson'], t['AmmunitionsJson'], t['ArmorsJson']; rows = _rows(t)
    def unit(n): ids = [i for i, r in U.items() if r and r.get('Name') == n]; ok(len(ids) == 1, (n, 'one unit', ids)); return ids[0]
    def gun(hud): ids = [i for i, r in W.items() if r and (r.get('HUDName') or '').strip() == hud and i in carried]; ok(len(ids) == 1, (hud, 'one weapon row carried by a squad', ids)); return ids[0]
    carried = {x for r in t['SquadMembersJson'].values() if r for x in (r['PrimaryWeaponId'], r['SpecialWeaponId']) if x}
    out = {}
    # squad sizes
    for name, (was, now, hud, tier) in MEN.items():
        u = unit(name); men = rows('SquadMembersJson', UnitId=u); w = gun(hud); plain = [m for m in men if m['PrimaryWeaponId'] == w and not m['SpecialWeaponId']]
        ok(len(men) == was and plain, (name, 'men before, and a man with the rifle alone', len(men)))
        if now > was: g.add('SquadMembersJson', plain[-1], {'UnitId': u})
        else: g.remove('SquadMembersJson', plain[-1]['Id'])
        ua, = rows('UnitArmorsJson', UnitId=u); ok(AR[ua['ArmorId']]['ArmorValue'] == tier and AR[ua['ArmorId']]['MaxHealthPoints'] == was * 5, (name, 'armour row before', AR[ua['ArmorId']]['Name']))
        new = sorted(i for i, a in AR.items() if a and str(a.get('Name')).startswith('Armor Infantry') and a['ArmorValue'] == tier and a['MaxHealthPoints'] == now * 5); ok(new, (name, 'armour row', now, tier))
        g.put('UnitArmorsJson', ua['Id'], {'ArmorId': new[0]})
        if name in HUD: ok(U[u]['HUDName'] == HUD[name][0], (name, 'name before')); g.put('Units', u, {'HUDName': HUD[name][1]})
        out[U[u]['HUDName']] = {'unit': u, 'men': len(rows('SquadMembersJson', UnitId=u)), 'hp': AR[new[0]]['MaxHealthPoints'], 'armour': tier, 'cost': U[u]['Cost']}
    # rides of the marine spec, by seats (nlde_marines_1227.RIDES)
    import nlde_marines_1227
    ride = rows('TransportAvailabilitiesJson')[0]; moved = {}
    for c in rows('SpecializationAvailabilitiesJson', SpecializationId=SPEC):
        if U[c['UnitId']]['Type'] != 2: continue
        men = len(rows('SquadMembersJson', UnitId=c['UnitId'])); have = {r['UnitId']: r for r in rows('TransportAvailabilitiesJson', SpecializationAvailabilityId=c['Id'])}
        for r in have.values():
            if U[r['UnitId']]['InfantrySlots'] < men: g.remove('TransportAvailabilitiesJson', r['Id']); moved.setdefault(U[c['UnitId']]['HUDName'], []).append('- ' + U[r['UnitId']]['HUDName'])
        for n in nlde_marines_1227.RIDES:
            v = unit(n)
            if U[v]['InfantrySlots'] >= men and v not in have: g.add('TransportAvailabilitiesJson', ride, {'SpecializationAvailabilityId': c['Id'], 'UnitId': v}); moved.setdefault(U[c['UnitId']]['HUDName'], []).append('+ ' + U[v]['HUDName'])
        ok(any(U[r['UnitId']]['Type'] == 4 for r in rows('TransportAvailabilitiesJson', SpecializationAvailabilityId=c['Id'])), (U[c['UnitId']]['Name'], 'a vehicle to ride'))
    out['rides'] = moved
    # L403A1: 500 m on the card
    l403 = gun('L403A1'); wa = rows('WeaponAmmunitionsJson', WeaponId=l403); src = {r['AmmunitionId'] for r in wa}; ok(len(src) == 1, ('L403A1', 'one round', src)); src, = src
    ok(A[src]['GroundRange'] == L403_RANGE[0], ('L403A1 range before', A[src]['GroundRange']))
    own = g.add('AmmunitionsJson', A[src], {'Name': f"EU L403A1 5.56x45 ({A[src]['Name'].strip()}, 500 m)", 'GroundRange': L403_RANGE[1]})
    for r in wa: g.put('WeaponAmmunitionsJson', r['Id'], {'AmmunitionId': own})
    out['L403A1'] = {'round': own, 'copy_of': src, 'range_card': [2 * x for x in L403_RANGE], 'damage': A[own]['Damage'], 'squads': sorted(U[r['UnitId']]['HUDName'] for r in wa)}
    # SAS Mobility Troop: a marksman with the L129A2
    u = unit('EU UK SFSG'); nlaw, l129 = gun('NLAW'), gun('L129A2'); men = rows('SquadMembersJson', UnitId=u); plain = [m for m in men if m['PrimaryWeaponId'] == l403 and not m['SpecialWeaponId']]
    ok(len(men) == 8 and len(plain) == 3 and all(m['PrimaryWeaponId'] == l403 for m in men), ('SAS Mobility Troop', 'eight L403A1, three men without a launcher'))
    g.put('SquadMembersJson', plain[0]['Id'], {'PrimaryWeaponId': l129, 'DeathPriority': 2})
    donor = unit('EU UK SAS Sabre'); da, = rows('WeaponAmmunitionsJson', UnitId=donor, WeaponId=l129); sw = sorted(rows('SquadWeaponsJson', UnitId=u), key=lambda r: r['Order'])
    g.add('WeaponAmmunitionsJson', da, {'UnitId': u}); g.add('SquadWeaponsJson', sw[-1], {'UnitId': u, 'WeaponId': l129, 'Order': sw[-1]['Order'] + 1})
    out['SAS Mobility Troop'] = {'unit': u, 'men': [[W[m['PrimaryWeaponId']]['HUDName'], W[m['SpecialWeaponId']]['HUDName'] if m['SpecialWeaponId'] else None] for m in rows('SquadMembersJson', UnitId=u)]}
    # Ranger Regiment: six NLAW
    u = unit('EU UK Rangers'); men = rows('SquadMembersJson', UnitId=u); free = [m for m in men if not m['SpecialWeaponId']]
    ok(len(men) == 8 and sum(m['SpecialWeaponId'] == nlaw for m in men) == 3 and len(free) == 5, ('Ranger Regiment', 'three NLAW, five men with free hands'))
    for m in free[2:]: g.put('SquadMembersJson', m['Id'], {'SpecialWeaponId': nlaw})
    ok(sum(m['SpecialWeaponId'] == nlaw for m in rows('SquadMembersJson', UnitId=u)) == 6 and rows('WeaponAmmunitionsJson', UnitId=u, WeaponId=nlaw)[0]['Quantity'] == 1, ('Ranger Regiment', 'six NLAW, one round each'))
    out['Ranger Regiment'] = {'unit': u, 'nlaw': 6, 'cost': U[u]['Cost']}
    for name, (was, now) in COST.items():
        u = unit(name); ok(U[u]['Cost'] == was, (name, 'price before', U[u]['Cost'])); g.put('Units', u, {'Cost': now}); out[U[u]['HUDName']] = {'unit': u, 'cost': [was, now]}
    rec['osama_nl_orders_1229'].update(out)
    return out
